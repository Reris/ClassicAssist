#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ClassicAssist.PluginProxy
{
    /// <summary>
    ///     The host's outbound WebSocket import (<c>cuo:modding/net@0.2.0</c>). The SDK declares it but keeps it internal, so the
    ///     mod binds to the same wasm import itself. Binary messages only, everything non-blocking: <see cref="WsOpen" /> connects in the
    ///     background, a failed or closed connection shows up as <see cref="WsRecv" /> returning null.
    /// </summary>
    internal static unsafe class Net
    {
        public static uint WsOpen( string url )
        {
            byte[] utf8 = Encoding.UTF8.GetBytes( url );

            fixed ( byte* pointer = utf8 )
            {
                return unchecked( (uint) WasmImportWsOpen( (nint) pointer, utf8.Length ) );
            }
        }

        public static bool WsSend( uint socket, byte[] data )
        {
            fixed ( byte* pointer = data )
            {
                return WasmImportWsSend( unchecked( (int) socket ), (nint) pointer, data.Length ) != 0;
            }
        }

        /// <summary>Messages received since the last call, concatenated (empty = nothing yet); null once the connection is closed.</summary>
        public static byte[]? WsRecv( uint socket )
        {
            uint* result = stackalloc uint[4];

            WasmImportWsRecv( unchecked( (int) socket ), (nint) result );

            // option<list<u8>>: tag at 0, pointer at 4, length at 8.
            if ( ( (byte*) result )[0] == 0 )
            {
                return null;
            }

            byte* data = (byte*) result[1];
            int length = (int) result[2];
            byte[] array = new byte[length];

            if ( length > 0 )
            {
                new ReadOnlySpan<byte>( data, length ).CopyTo( array );
                NativeMemory.Free( data );
            }

            return array;
        }

        public static void WsClose( uint socket )
        {
            WasmImportWsClose( unchecked( (int) socket ) );
        }

        [DllImport( "cuo:modding/net@0.2.0", EntryPoint = "ws-open" ), WasmImportLinkage]
        private static extern int WasmImportWsOpen( nint url, int length );

        [DllImport( "cuo:modding/net@0.2.0", EntryPoint = "ws-send" ), WasmImportLinkage]
        private static extern int WasmImportWsSend( int socket, nint data, int length );

        [DllImport( "cuo:modding/net@0.2.0", EntryPoint = "ws-recv" ), WasmImportLinkage]
        private static extern void WasmImportWsRecv( int socket, nint result );

        [DllImport( "cuo:modding/net@0.2.0", EntryPoint = "ws-close" ), WasmImportLinkage]
        private static extern void WasmImportWsClose( int socket );
    }
}
