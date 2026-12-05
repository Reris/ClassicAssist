using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using ClassicAssist.PluginProxy;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    [TestClass]
    public class ProxyServerTests
    {
        [TestMethod]
        public async Task FramesRoundTripOverWebSocket()
        {
            using ProxyServer server = new ProxyServer( 0 );
            using CancellationTokenSource cts = new CancellationTokenSource( TimeSpan.FromSeconds( 10 ) );

            // Echo what the mod sends back as a verdict: the engine's answer path.
            server.FrameReceived += ( type, payload ) =>
            {
                if ( type == MessageType.Packet )
                {
                    server.Send( MessageType.PacketVerdict, new byte[] { payload[0], payload[1], payload[2], payload[3], (byte) VerdictKind.Block } );
                }
            };

            server.Start();

            using ClientWebSocket client = new ClientWebSocket();
            await client.ConnectAsync( new Uri( $"ws://127.0.0.1:{server.Port}/" ), cts.Token );

            FrameBatch batch = new FrameBatch();
            batch.Add( MessageType.Hello, w => w.Write( Protocol.VERSION ) );
            batch.Add( MessageType.Packet, w =>
            {
                w.Write( 7u );
                w.Write( (byte) 0 );
                w.Write( new byte[] { 0x1C, 0x00, 0x08 } );
            } );

            await client.SendAsync( batch.TakeAll(), WebSocketMessageType.Binary, true, cts.Token );

            byte[] buffer = new byte[256];
            WebSocketReceiveResult result = await client.ReceiveAsync( buffer, cts.Token );

            byte[] received = new byte[result.Count];
            Array.Copy( buffer, received, result.Count );

            int position = 0;

            Assert.IsTrue( Protocol.TryRead( received, ref position, out MessageType type, out byte[] payload ) );
            Assert.AreEqual( MessageType.PacketVerdict, type );
            Assert.AreEqual( 7u, BitConverter.ToUInt32( payload, 0 ) );
            Assert.AreEqual( (byte) VerdictKind.Block, payload[4] );
        }
    }
}
