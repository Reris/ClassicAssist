using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ClassicAssist.PluginProxy
{
    /// <summary>
    ///     Loopback WebSocket server the ClassicAssist.PluginProxy mod connects to. One connection at a time, binary messages
    ///     only, carrying the frames of <see cref="Protocol" />. Written against the bare socket so the engine needs no web server.
    /// </summary>
    internal sealed class ProxyServer : IDisposable
    {
        private const string WEBSOCKET_GUID = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        private readonly TcpListener _listener;
        private readonly object _sendLock = new object();
        private volatile NetworkStream _stream;

        public ProxyServer( int port )
        {
            _listener = new TcpListener( IPAddress.Loopback, port );
        }

        public int Port => ( (IPEndPoint) _listener.LocalEndpoint ).Port;

        public void Dispose()
        {
            try
            {
                _listener.Stop();
            }
            catch ( SocketException )
            {
                // Already stopped.
            }

            _stream?.Dispose();
        }

        /// <summary>A frame arrived. Runs on the connection's reader thread, in order.</summary>
        public event Action<MessageType, byte[]> FrameReceived;

        /// <summary>The connection that had completed the handshake closed.</summary>
        public event Action Disconnected;

        public void Start()
        {
            _listener.Start();

            new Thread( AcceptLoop ) { IsBackground = true, Name = "ClassicAssist Proxy" }.Start();
        }

        public void Send( MessageType type, byte[] payload )
        {
            FrameBatch batch = new FrameBatch();
            batch.Add( type, payload );

            Send( batch.TakeAll() );
        }

        /// <summary>Sends already framed bytes as one message. Dropped while nothing is connected.</summary>
        public void Send( byte[] frames )
        {
            NetworkStream stream = _stream;

            if ( stream == null )
            {
                return;
            }

            lock ( _sendLock )
            {
                try
                {
                    WriteMessage( stream, 0x2, frames );
                }
                catch ( Exception e ) when ( e is IOException || e is ObjectDisposedException || e is SocketException )
                {
                    // The reader notices the closed connection.
                }
            }
        }

        private void AcceptLoop()
        {
            while ( true )
            {
                TcpClient client;

                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch ( Exception e ) when ( e is SocketException || e is ObjectDisposedException || e is InvalidOperationException )
                {
                    return;
                }

                client.NoDelay = true;

                using ( client )
                using ( NetworkStream stream = client.GetStream() )
                {
                    bool connected = false;

                    try
                    {
                        if ( !Handshake( stream ) )
                        {
                            continue;
                        }

                        _stream = stream;
                        connected = true;

                        ReadLoop( stream );
                    }
                    catch ( Exception e ) when ( e is IOException || e is ObjectDisposedException || e is SocketException )
                    {
                        // Connection lost.
                    }
                    finally
                    {
                        _stream = null;
                    }

                    if ( connected )
                    {
                        Disconnected?.Invoke();
                    }
                }
            }
        }

        private static bool Handshake( NetworkStream stream )
        {
            StringBuilder request = new StringBuilder();
            byte[] one = new byte[1];

            while ( !request.ToString().EndsWith( "\r\n\r\n", StringComparison.Ordinal ) )
            {
                if ( request.Length > 8192 || stream.Read( one, 0, 1 ) != 1 )
                {
                    return false;
                }

                request.Append( (char) one[0] );
            }

            string key = null;

            foreach ( string line in request.ToString().Split( new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries ) )
            {
                if ( line.StartsWith( "Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase ) )
                {
                    key = line.Substring( line.IndexOf( ':' ) + 1 ).Trim();
                }
            }

            if ( string.IsNullOrEmpty( key ) )
            {
                return false;
            }

            string accept;

            using ( SHA1 sha1 = SHA1.Create() )
            {
                accept = Convert.ToBase64String( sha1.ComputeHash( Encoding.ASCII.GetBytes( key + WEBSOCKET_GUID ) ) );
            }

            byte[] response = Encoding.ASCII.GetBytes( "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " +
                                                       accept + "\r\n\r\n" );

            stream.Write( response, 0, response.Length );

            return true;
        }

        private void ReadLoop( NetworkStream stream )
        {
            MemoryStream message = new MemoryStream();

            while ( true )
            {
                byte[] header = new byte[2];

                if ( !ReadExact( stream, header, 2 ) )
                {
                    return;
                }

                bool fin = ( header[0] & 0x80 ) != 0;
                int opcode = header[0] & 0x0F;
                bool masked = ( header[1] & 0x80 ) != 0;
                long length = header[1] & 0x7F;

                if ( length == 126 )
                {
                    byte[] extended = new byte[2];

                    if ( !ReadExact( stream, extended, 2 ) )
                    {
                        return;
                    }

                    length = ( extended[0] << 8 ) | extended[1];
                }
                else if ( length == 127 )
                {
                    byte[] extended = new byte[8];

                    if ( !ReadExact( stream, extended, 8 ) )
                    {
                        return;
                    }

                    length = 0;

                    foreach ( byte b in extended )
                    {
                        length = ( length << 8 ) | b;
                    }
                }

                byte[] mask = new byte[4];

                if ( masked && !ReadExact( stream, mask, 4 ) )
                {
                    return;
                }

                if ( length > 64 * 1024 * 1024 )
                {
                    return;
                }

                byte[] payload = new byte[length];

                if ( !ReadExact( stream, payload, (int) length ) )
                {
                    return;
                }

                if ( masked )
                {
                    for ( int i = 0; i < payload.Length; i++ )
                    {
                        payload[i] ^= mask[i & 3];
                    }
                }

                switch ( opcode )
                {
                    case 0x8: // close
                        lock ( _sendLock )
                        {
                            WriteMessage( stream, 0x8, Array.Empty<byte>() );
                        }

                        return;
                    case 0x9: // ping
                        lock ( _sendLock )
                        {
                            WriteMessage( stream, 0xA, payload );
                        }

                        break;
                    case 0x0: // continuation
                    case 0x2: // binary
                        message.Write( payload, 0, payload.Length );

                        if ( fin )
                        {
                            Dispatch( message.ToArray() );
                            message.SetLength( 0 );
                        }

                        break;
                }
            }
        }

        private void Dispatch( byte[] data )
        {
            int position = 0;

            while ( Protocol.TryRead( data, ref position, out MessageType type, out byte[] payload ) )
            {
                FrameReceived?.Invoke( type, payload );
            }
        }

        private static bool ReadExact( Stream stream, byte[] buffer, int count )
        {
            int read = 0;

            while ( read < count )
            {
                int n = stream.Read( buffer, read, count - read );

                if ( n <= 0 )
                {
                    return false;
                }

                read += n;
            }

            return true;
        }

        private static void WriteMessage( Stream stream, int opcode, byte[] payload )
        {
            byte[] header;

            if ( payload.Length < 126 )
            {
                header = new[] { (byte) ( 0x80 | opcode ), (byte) payload.Length };
            }
            else if ( payload.Length <= ushort.MaxValue )
            {
                header = new[] { (byte) ( 0x80 | opcode ), (byte) 126, (byte) ( payload.Length >> 8 ), (byte) payload.Length };
            }
            else
            {
                header = new byte[10];
                header[0] = (byte) ( 0x80 | opcode );
                header[1] = 127;

                for ( int i = 0; i < 8; i++ )
                {
                    header[9 - i] = (byte) ( (long) payload.Length >> ( 8 * i ) );
                }
            }

            stream.Write( header, 0, header.Length );
            stream.Write( payload, 0, payload.Length );
            stream.Flush();
        }
    }
}
