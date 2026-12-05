using System;
using Avalonia.Input;
using ClassicAssist.PluginProxy;
using static ClassicAssist.Misc.SDLKeys;

// ReSharper disable once CheckNamespace
namespace Assistant
{
    /// <summary>
    ///     The engine's side of ClassicAssist.PluginProxy: the mod runs inside ClassicUO and sends what the client does over a
    ///     loopback WebSocket, the engine runs it through the same handlers as before and answers.
    /// </summary>
    public static partial class Engine
    {
        private static ProxyServer _proxy;

        /// <summary>Port the PluginProxy mod connects to. 0 = no proxy (tests, standalone).</summary>
        public static int ProxyPort { get; set; }

        private static void StartProxy()
        {
            if ( ProxyPort <= 0 || _proxy != null )
            {
                return;
            }

            _proxy = new ProxyServer( ProxyPort );
            _proxy.FrameReceived += ( type, payload ) => Safe( $"Proxy.{type}", () => OnProxyFrame( type, payload ) );
            _proxy.Disconnected += () => Safe( nameof( OnClientClosing ), () =>
            {
                Console.WriteLine( "[Proxy] mod disconnected" );

                if ( Connected )
                {
                    OnDisconnected();
                }

                // The client is gone, so is the engine.
                OnClientClosing();
            } );

            _sendToServer = ( data, length ) => _proxy.Send( MessageType.SendToServer, Slice( data, length ) );
            _sendToClient = ( data, length ) => _proxy.Send( MessageType.SendToClient, Slice( data, length ) );
            _requestMove = ( direction, run ) =>
            {
                _proxy.Send( MessageType.Walk, new[] { (byte) direction, (byte) ( run ? 1 : 0 ) } );

                return true;
            };

            _proxy.Start();
            Console.WriteLine( $"[Proxy] listening on 127.0.0.1:{ProxyPort}" );
        }

        private static byte[] Slice( byte[] data, int length )
        {
            byte[] copy = new byte[length];
            Buffer.BlockCopy( data, 0, copy, 0, length );

            return copy;
        }

        private static void OnProxyFrame( MessageType type, byte[] payload )
        {
            if ( type != MessageType.Packet && type != MessageType.Tick && type != MessageType.PlayerPosition )
            {
                Console.WriteLine( $"[Proxy] {type}{( payload.Length > 0 && payload.Length <= 8 ? " " + BitConverter.ToString( payload ) : string.Empty )}" );
            }

            switch ( type )
            {
                case MessageType.Hello:
                    _proxy.Send( MessageType.Hello, BitConverter.GetBytes( Protocol.VERSION ) );
                    break;
                case MessageType.ClientVersion:
                {
                    uint version = BitConverter.ToUInt32( payload, 0 );

                    if ( version != 0 )
                    {
                        ClientVersion = new Version( (byte) ( version >> 24 ), (byte) ( version >> 16 ), (byte) ( version >> 8 ), (byte) version );
                    }

                    break;
                }
                case MessageType.Connection:
                {
                    bool connected = payload[0] != 0;

                    if ( connected && !Connected )
                    {
                        OnConnected();
                    }
                    else if ( !connected && Connected )
                    {
                        OnDisconnected();
                    }

                    break;
                }
                case MessageType.Packet:
                    OnProxyPacket( payload );
                    break;
                case MessageType.Hotkey:
                    OnProxyHotkey( payload );
                    break;
                case MessageType.Mouse:
                {
                    int button = BitConverter.ToInt32( payload, 0 );
                    int wheel = BitConverter.ToInt32( payload, 4 );

                    OnMouse( button == 1 ? SDL_BUTTON_MIDDLE : button == 2 ? SDL_BUTTON_X1 : button == 3 ? SDL_BUTTON_X2 : 0, wheel );
                    break;
                }
                case MessageType.PlayerPosition:
                    OnPlayerPositionChanged( BitConverter.ToInt32( payload, 0 ), BitConverter.ToInt32( payload, 4 ), BitConverter.ToInt32( payload, 8 ) );
                    break;
                case MessageType.Tick:
                    OnTick();
                    break;
            }
        }

        private static void OnProxyPacket( byte[] payload )
        {
            uint seq = BitConverter.ToUInt32( payload, 0 );
            bool incoming = payload[4] == 0;

            byte[] original = payload.AsSpan( 5 ).ToArray();
            byte[] data = (byte[]) original.Clone();
            int length = data.Length;

            bool pass = true;

            try
            {
                pass = incoming ? OnPacketReceive( ref data, ref length ) : OnPacketSend( ref data, ref length );
            }
            catch ( Exception e )
            {
                ReportCallbackException( incoming ? nameof( OnPacketReceive ) : nameof( OnPacketSend ), e );
            }

            byte[] reply;

            if ( !pass )
            {
                reply = new byte[5];
                reply[4] = (byte) VerdictKind.Block;
            }
            else if ( data.AsSpan( 0, length ).SequenceEqual( original ) )
            {
                reply = new byte[5];
                reply[4] = (byte) VerdictKind.Pass;
            }
            else
            {
                // A filter rewrote the packet in place or swapped the buffer.
                reply = new byte[5 + length];
                reply[4] = (byte) VerdictKind.Replace;
                Buffer.BlockCopy( data, 0, reply, 5, length );
            }

            Buffer.BlockCopy( BitConverter.GetBytes( seq ), 0, reply, 0, 4 );

            _proxy.Send( MessageType.PacketVerdict, reply );
        }

        private static void OnProxyHotkey( byte[] payload )
        {
            uint seq = BitConverter.ToUInt32( payload, 0 );
            int keyCode = BitConverter.ToInt32( payload, 4 );
            ModifierFlags flags = (ModifierFlags) payload[8];

            bool pass = true;

            try
            {
                // Returns true when the key should reach the client as well.
                pass = OnHotkeyPressed( keyCode, ToModKey( flags ), VirtualKeyToKey( keyCode ) );
            }
            catch ( Exception e )
            {
                ReportCallbackException( nameof( OnHotkeyPressed ), e );
            }

            byte[] reply = new byte[5];
            Buffer.BlockCopy( BitConverter.GetBytes( seq ), 0, reply, 0, 4 );
            reply[4] = (byte) ( pass ? 0 : 1 );

            _proxy.Send( MessageType.HotkeyReply, reply );
        }

        private static ModKey ToModKey( ModifierFlags flags )
        {
            ModKey modKey = ModKey.None;

            if ( flags.HasFlag( ModifierFlags.LeftShift ) )
            {
                modKey |= ModKey.LeftShift;
            }

            if ( flags.HasFlag( ModifierFlags.RightShift ) )
            {
                modKey |= ModKey.RightShift;
            }

            if ( flags.HasFlag( ModifierFlags.LeftControl ) )
            {
                modKey |= ModKey.LeftCtrl;
            }

            if ( flags.HasFlag( ModifierFlags.RightControl ) )
            {
                modKey |= ModKey.RightCtrl;
            }

            if ( flags.HasFlag( ModifierFlags.LeftAlt ) )
            {
                modKey |= ModKey.LeftAlt;
            }

            if ( flags.HasFlag( ModifierFlags.RightAlt ) )
            {
                modKey |= ModKey.RightAlt;
            }

            return modKey;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Key> _virtualKeyMap = new System.Collections.Concurrent.ConcurrentDictionary<int, Key>();

        /// <summary>
        ///     The mod reports Win32 virtual-key codes, the hotkey manager works on Avalonia keys. Both name their keys alike (A, F5, Enter, Left...).
        /// </summary>
        private static Key VirtualKeyToKey( int keyCode )
        {
            return _virtualKeyMap.GetOrAdd( keyCode, code => Enum.TryParse( ( (CuoModSdk.KeyCode) code ).ToString(), out Key key ) ? key : Key.None );
        }
    }
}
