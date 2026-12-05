using System.Diagnostics;

namespace ClassicAssist.PluginProxy;

/// <summary>
/// Runs inside ClassicUO (wasm). Forwards packets, hotkeys, mouse, the player position, connection state and the frame tick to the
/// ClassicAssist engine process over a loopback WebSocket, and applies what the engine sends back (packets to send, steps to walk).
/// Packets and hotkeys wait a few milliseconds for the engine's answer and pass when it does not come in time.
///
/// <c>Setup</c> only registers: the SDK runs it on the build machine to learn the mod's exports. State lives in instance fields.
/// </summary>
public sealed class ProxyMod : Mod
{
    // How long a packet / hotkey may wait for the engine before it passes untouched.
    const double ReplyTimeoutMs = 25;
    // Retry a lost connection at most this often.
    const double ReconnectMs = 1000;

    readonly FrameBatch _batch = new();
    uint _socket;
    bool _hello;
    // The engine answered our Hello: only then do packets wait for replies.
    bool _ready;
    long _lastAttempt = long.MinValue;
    uint _sequence;

    // The reply a Request is waiting for.
    uint _waitingFor;
    bool _replied;
    byte[] _reply = [];

    public override void Setup(ModBuilder m)
    {
        m.AddSystem((Res<GameContext> context) => OnContext(context.Value)).RunOnChange().Label("proxy.context");
        m.AddSystem((Res<GameState> state) => OnState(state.Value.Current)).RunOnChange().Label("proxy.state");

        m.AddPacketObserver(PacketDirection.Incoming, [], packet => OnPacket(packet));
        m.AddPacketObserver(PacketDirection.Outgoing, [], packet => OnPacket(packet));

        m.AddSystem((Res<KeyboardInput> keyboard, Res<MouseInput> mouse, Commands commands) => OnInput(keyboard.Value, mouse.Value, commands))
            .InStage(Stage.PreUpdate).Label("proxy.input");

        m.AddSystem((Query<Data<WorldPosition>, Filter<With<Player>, Changed<WorldPosition>>> players) =>
        {
            if (players.TrySingle(out var row))
            {
                Send(MessageType.PlayerPosition, w =>
                {
                    w.Write((int)row.Item1.X);
                    w.Write((int)row.Item1.Y);
                    w.Write((int)row.Item1.Z);
                });
            }
        }).Label("proxy.player-position");

        // Last: everything the other systems queued this frame goes out in one message.
        m.AddSystem(Tick).InStage(Stage.PostUpdate).Label("proxy.tick");
    }

    // ── host -> engine ──────────────────────────────────────────────────────────

    void OnContext(GameContext context)
    {
        if (context.ClientVersion != 0)
        {
            var version = context.ClientVersion;
            Send(MessageType.ClientVersion, w => w.Write(version));
        }
    }

    void OnState(GameStateKind state)
    {
        var connected = state is GameStateKind.CharacterSelection or GameStateKind.CharacterCreation or GameStateKind.GameScreen;
        Send(MessageType.Connection, w => w.Write((byte)(connected ? 1 : 0)));
    }

    Verdict OnPacket(Packet packet)
    {
        if (!Ready())
        {
            return Verdict.Pass;
        }

        var seq = ++_sequence;
        var data = packet.Data.ToArray();
        var direction = (byte)packet.Direction;

        var reply = Request(seq, MessageType.Packet, w =>
        {
            w.Write(seq);
            w.Write(direction);
            w.Write(data);
        });

        if (reply is not { Length: >= 5 })
        {
            return Verdict.Pass;
        }

        switch ((VerdictKind)reply[4])
        {
            case VerdictKind.Block:
                return Verdict.Block;
            case VerdictKind.Replace:
                return Verdict.Replace(reply[5..]);
            default:
                return Verdict.Pass;
        }
    }

    void OnInput(KeyboardInput keyboard, MouseInput mouse, Commands commands)
    {
        var pressedOnce = keyboard.PressedOnce ?? [];

        if (pressedOnce.Length > 0)
        {
            var modifiers = Modifiers(keyboard.Pressed ?? []);

            foreach (var key in pressedOnce)
            {
                if (key is >= (int)KeyCode.LeftShift and <= (int)KeyCode.RightAlt)
                {
                    continue;
                }

                var seq = ++_sequence;
                var reply = Ready()
                    ? Request(seq, MessageType.Hotkey, w =>
                    {
                        w.Write(seq);
                        w.Write(key);
                        w.Write((byte)modifiers);
                    })
                    : null;

                if (reply is { Length: >= 5 } && reply[4] != 0)
                {
                    commands.Send(new ModInputConsume { Key = (uint)key });
                }
            }
        }

        var button = mouse.MiddlePressed ? 1 : mouse.X1Pressed ? 2 : mouse.X2Pressed ? 3 : 0;
        var wheel = Math.Sign(mouse.Wheel);

        if (button != 0 || wheel != 0)
        {
            Send(MessageType.Mouse, w =>
            {
                w.Write(button);
                w.Write(wheel);
            });
        }
    }

    static ModifierFlags Modifiers(int[] pressed)
    {
        var flags = ModifierFlags.None;

        foreach (var key in pressed)
        {
            flags |= (KeyCode)key switch
            {
                KeyCode.LeftShift => ModifierFlags.LeftShift,
                KeyCode.RightShift => ModifierFlags.RightShift,
                KeyCode.LeftControl => ModifierFlags.LeftControl,
                KeyCode.RightControl => ModifierFlags.RightControl,
                KeyCode.LeftAlt => ModifierFlags.LeftAlt,
                KeyCode.RightAlt => ModifierFlags.RightAlt,
                _ => ModifierFlags.None,
            };
        }

        return flags;
    }

    void Tick()
    {
        if (!Connected())
        {
            return;
        }

        Send(MessageType.Tick, []);
        Flush();
        Drain();
    }

    // ── connection ──────────────────────────────────────────────────────────────

    /// <summary>True when the engine is connected. Opens (or reopens) the connection when it is not.</summary>
    bool Connected()
    {
        if (_socket != 0)
        {
            return true;
        }

        var now = Stopwatch.GetTimestamp();

        if (_lastAttempt != long.MinValue && Stopwatch.GetElapsedTime(_lastAttempt, now).TotalMilliseconds < ReconnectMs)
        {
            return false;
        }

        _lastAttempt = now;

        string url;

        try
        {
            // The mod's own folder is its filesystem; the launcher writes the engine's address there.
            url = File.ReadAllText(Protocol.ENDPOINT_FILENAME).Trim();
        }
        catch (Exception)
        {
            return false;
        }

        if (url.Length == 0)
        {
            return false;
        }

        _socket = Net.WsOpen(url);
        _hello = false;
        _ready = false;

        Host.Log($"ClassicAssist.PluginProxy: connecting to {url}");

        return true;
    }

    bool Ready() => Connected() && _ready;

    void Close()
    {
        _ready = false;
        if (_socket != 0)
        {
            Net.WsClose(_socket);
        }

        _socket = 0;
        _batch.TakeAll();
    }

    // ── framing ─────────────────────────────────────────────────────────────────

    void Send(MessageType type, byte[] payload)
    {
        if (!Connected())
        {
            return;
        }

        QueueHello();
        _batch.Add(type, payload);
    }

    void Send(MessageType type, Action<BinaryWriter> write)
    {
        if (!Connected())
        {
            return;
        }

        QueueHello();
        _batch.Add(type, write);
    }

    void QueueHello()
    {
        if (_hello)
        {
            return;
        }

        _hello = true;
        _batch.Add(MessageType.Hello, w => w.Write(Protocol.VERSION));
    }

    void Flush()
    {
        if (_socket == 0 || _batch.Length == 0)
        {
            return;
        }

        if (!Net.WsSend(_socket, _batch.TakeAll()))
        {
            Close();
        }
    }

    /// <summary>
    /// Sends everything queued plus this frame, then waits for the engine's reply with the same sequence number.
    /// Returns the reply payload, or null when it did not come in time (the packet / key then passes).
    /// </summary>
    byte[]? Request(uint seq, MessageType type, Action<BinaryWriter> write)
    {
        Send(type, write);
        Flush();

        if (_socket == 0)
        {
            return null;
        }

        _waitingFor = seq;
        _replied = false;

        var start = Stopwatch.GetTimestamp();

        while (!_replied && _socket != 0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds < ReplyTimeoutMs)
        {
            Drain();
        }

        _waitingFor = 0;

        return _replied ? _reply : null;
    }

    /// <summary>Reads what the engine sent and applies it: replies are kept for <see cref="Request"/>, the rest runs now.</summary>
    void Drain()
    {
        if (_socket == 0)
        {
            return;
        }

        var data = Net.WsRecv(_socket);

        if (data == null)
        {
            Close();
            return;
        }

        var position = 0;

        while (Protocol.TryRead(data, ref position, out var type, out var payload))
        {
            switch (type)
            {
                case MessageType.PacketVerdict:
                case MessageType.HotkeyReply:
                    if (payload.Length >= 4 && BitConverter.ToUInt32(payload, 0) == _waitingFor)
                    {
                        _reply = payload;
                        _replied = true;
                    }

                    break;
                case MessageType.Hello:
                    _ready = true;
                    break;
                case MessageType.SendToServer:
                    Packets.SendToServer(payload);
                    break;
                case MessageType.SendToClient:
                    Packets.SendToClient(payload);
                    break;
                case MessageType.Walk when payload.Length >= 2:
                    Actions.Walk((Actions.Direction)payload[0], payload[1] != 0);
                    break;
            }
        }
    }
}
