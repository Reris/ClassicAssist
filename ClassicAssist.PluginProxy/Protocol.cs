// Wire protocol between the ClassicAssist.PluginProxy wasm mod and the ClassicAssist engine process.
// This file is compiled into BOTH projects (the engine links it), so it only uses the BCL.
//
// One WebSocket binary message carries one or more frames: [u8 type][u32 payload length][payload], little-endian.
#nullable disable
using System.Collections.Generic;
using System.IO;

namespace ClassicAssist.PluginProxy
{
    public enum MessageType : byte
    {
        // mod -> engine
        /// <summary>u32 protocol version</summary>
        Hello = 1,

        /// <summary>u32 packed client version (major, minor, build, revision)</summary>
        ClientVersion = 2,

        /// <summary>u8 connected (1 = in character selection / game)</summary>
        Connection = 3,

        /// <summary>u32 seq, u8 direction (0 incoming, 1 outgoing), raw packet bytes. The mod waits for a PacketVerdict.</summary>
        Packet = 4,

        /// <summary>u32 seq, i32 Win32 virtual key, u8 modifier flags (<see cref="ModifierFlags"/>). The mod waits for a HotkeyReply.</summary>
        Hotkey = 5,

        /// <summary>i32 button (0 none, 1 middle, 2 x1, 3 x2), i32 wheel (-1, 0, 1)</summary>
        Mouse = 6,

        /// <summary>i32 x, i32 y, i32 z</summary>
        PlayerPosition = 7,

        /// <summary>Once per frame, no payload</summary>
        Tick = 8,

        // engine -> mod
        /// <summary>u32 seq, u8 kind (0 pass, 1 block, 2 replace), replacement bytes</summary>
        PacketVerdict = 20,

        /// <summary>u32 seq, u8 consume</summary>
        HotkeyReply = 21,

        /// <summary>raw packet bytes</summary>
        SendToServer = 22,

        /// <summary>raw packet bytes</summary>
        SendToClient = 23,

        /// <summary>u8 direction (North = 0 ... Northwest = 7), u8 run</summary>
        Walk = 24
    }

    public enum VerdictKind : byte
    {
        Pass = 0,
        Block = 1,
        Replace = 2
    }

    [System.Flags]
    public enum ModifierFlags : byte
    {
        None = 0,
        LeftShift = 1,
        RightShift = 2,
        LeftControl = 4,
        RightControl = 8,
        LeftAlt = 16,
        RightAlt = 32
    }

    public static class Protocol
    {
        public const uint VERSION = 1;

        /// <summary>Name of the file in the mod's folder holding the engine's ws:// url.</summary>
        public const string ENDPOINT_FILENAME = "proxy.url";

        public static bool TryRead( byte[] data, ref int position, out MessageType type, out byte[] payload )
        {
            type = 0;
            payload = null;

            if ( position + 5 > data.Length )
            {
                return false;
            }

            type = (MessageType) data[position];
            int length = data[position + 1] | ( data[position + 2] << 8 ) | ( data[position + 3] << 16 ) | ( data[position + 4] << 24 );

            if ( length < 0 || position + 5 + length > data.Length )
            {
                return false;
            }

            payload = new byte[length];
            System.Buffer.BlockCopy( data, position + 5, payload, 0, length );
            position += 5 + length;

            return true;
        }
    }

    /// <summary>Frames waiting to be sent as one message.</summary>
    public sealed class FrameBatch
    {
        private readonly MemoryStream _stream = new MemoryStream();

        public int Length => (int) _stream.Length;

        public void Add( MessageType type, byte[] payload )
        {
            payload ??= System.Array.Empty<byte>();

            _stream.WriteByte( (byte) type );
            _stream.Write( new[] { (byte) payload.Length, (byte) ( payload.Length >> 8 ), (byte) ( payload.Length >> 16 ), (byte) ( payload.Length >> 24 ) }, 0, 4 );
            _stream.Write( payload, 0, payload.Length );
        }

        public void Add( MessageType type, System.Action<BinaryWriter> write )
        {
            using MemoryStream payload = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter( payload );

            write( writer );
            writer.Flush();

            Add( type, payload.ToArray() );
        }

        public byte[] TakeAll()
        {
            byte[] bytes = _stream.ToArray();

            _stream.SetLength( 0 );

            return bytes;
        }
    }
}
