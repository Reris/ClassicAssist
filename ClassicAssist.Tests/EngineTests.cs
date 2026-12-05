using System;
using System.IO;
using System.Reflection;
using System.Threading;
using Assistant;
using ClassicAssist.Data;
using ClassicAssist.Data.Friends;
using ClassicAssist.UO.Data;
using ClassicAssist.UO.Network;
using ClassicAssist.UO.Network.PacketFilter;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    [TestClass]
    [TestCategory( "Engine" )]
    public class EngineTests
    {
        private const string CLIENT_PATH = @"C:\Users\johns\Desktop\KvG Client 2.0";

        [TestInitialize]
        public void Initialize()
        {
            Engine.StartupPath = Path.GetDirectoryName( Assembly.GetExecutingAssembly().Location );
        }

        [TestMethod]
        public void WillGetPacketLength()
        {
            Engine.Initialize();

            // Fixed length
            Assert.AreEqual( 37, Engine.GetPacketLength( 0x1B ) );

            // Variable length: the length is in bytes 1..2
            Assert.AreEqual( -1, Engine.GetPacketLength( 0x1C ) );

            // No handler of ours knows this packet, so there is no length to report
            Assert.AreEqual( 0, Engine.GetPacketLength( 0x00 ) );
        }

        [TestMethod]
        public void WillInitializePlugin()
        {
            InitializePlugin();

            Assert.AreEqual( CLIENT_PATH, Engine.ClientPath );
        }

        /// <summary>
        ///     The mod SDK supplies the client version and the UO data directory, so the engine's
        ///     startup is driven directly here instead of through the legacy plugin header.
        /// </summary>
        private static void InitializePlugin()
        {
            Engine.ClientPath = CLIENT_PATH;
            Engine.InitializeDataFiles();
        }

        [TestMethod]
        public void WillSendPacket()
        {
            Engine.Initialize();
            InitializePlugin();

            using ( AutoResetEvent are = new AutoResetEvent( false ) )
            {
                void OnPacketSentEvent( byte[] data, int len )
                {
                    Engine.PacketSentEvent -= OnPacketSentEvent;

                    int serial = ( data[1] << 24 ) | ( data[2] << 16 ) | ( data[3] << 8 ) | data[4];

                    if ( (uint) serial != 0xaabbccdd )
                    {
                        Assert.Fail();
                    }

                    // ReSharper disable once AccessToDisposedClosure
                    are.Set();
                }

                Engine.PacketSentEvent += OnPacketSentEvent;

                byte[] packet = { 0x06, 0xAA, 0xBB, 0xCC, 0xDD };
                int length = packet.Length;

                Engine.OnPacketSend( ref packet, ref length );

                bool result = are.WaitOne( 5000 );

                Assert.IsTrue( result );
            }
        }

        [TestMethod]
        public void WillFilterSendPacket()
        {
            Engine.Initialize();
            InitializePlugin();

            byte[] packet = { 0x06, 0xAA, 0xBB, 0xCC, 0xDD };
            int length = packet.Length;

            try
            {
                Engine.AddSendPreFilter( new PacketFilterInfo( 0x06 ) );

                using ( AutoResetEvent are = new AutoResetEvent( false ) )
                {
                    void OnSentPacketFilteredEvent( byte[] data, int len )
                    {
                        Engine.SentPacketFilteredEvent -= OnSentPacketFilteredEvent;

                        int serial = ( data[1] << 24 ) | ( data[2] << 16 ) | ( data[3] << 8 ) | data[4];

                        if ( (uint) serial != 0xaabbccdd )
                        {
                            Assert.Fail();
                        }

                        // ReSharper disable once AccessToDisposedClosure
                        are.Set();
                    }

                    Engine.SentPacketFilteredEvent += OnSentPacketFilteredEvent;

                    Engine.OnPacketSend( ref packet, ref length );

                    bool result = are.WaitOne( 5000 );

                    Assert.IsTrue( result );
                }
            }
            finally
            {
                Engine.ClearSendPreFilter();
            }
        }

        [TestMethod]
        public void WillFilterReceivedPacket()
        {
            Engine.Initialize();
            InitializePlugin();

            byte[] packet = { 0x2F, 0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88 };
            int length = packet.Length;

            try
            {
                Engine.AddReceiveFilter( new PacketFilterInfo( 0x2F ) );

                using ( AutoResetEvent are = new AutoResetEvent( false ) )
                {
                    void OnSentPacketFilteredEvent( byte[] data, int len )
                    {
                        Engine.ReceivedPacketFilteredEvent -= OnSentPacketFilteredEvent;

                        int attacker = ( data[2] << 24 ) | ( data[3] << 16 ) | ( data[4] << 8 ) | data[5];
                        int defender = ( data[6] << 24 ) | ( data[7] << 16 ) | ( data[8] << 8 ) | data[9];

                        if ( (uint) attacker != 0x11223344 || defender != 0x55667788 )
                        {
                            Assert.Fail();
                        }

                        // ReSharper disable once AccessToDisposedClosure
                        are.Set();
                    }

                    Engine.ReceivedPacketFilteredEvent += OnSentPacketFilteredEvent;

                    Engine.OnPacketReceive( ref packet, ref length );

                    bool result = are.WaitOne( 5000 );

                    Assert.IsTrue( result );
                }
            }
            finally
            {
                Engine.ClearReceiveFilter();
            }
        }

        [TestMethod]
        public void WillReceivePacket()
        {
            Engine.Initialize();
            InitializePlugin();

            byte[] packet = { 0x2F, 0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88 };
            int length = packet.Length;

            AutoResetEvent are = new AutoResetEvent( false );

            void OnPacketReceivedEvent( byte[] data, int len )
            {
                Engine.PacketReceivedEvent -= OnPacketReceivedEvent;

                int attacker = ( data[2] << 24 ) | ( data[3] << 16 ) | ( data[4] << 8 ) | data[5];
                int defender = ( data[6] << 24 ) | ( data[7] << 16 ) | ( data[8] << 8 ) | data[9];

                if ( (uint) attacker != 0x11223344 || defender != 0x55667788 )
                {
                    Assert.Fail();
                }

                are.Set();
            }

            Engine.PacketReceivedEvent += OnPacketReceivedEvent;

            Engine.OnPacketReceive( ref packet, ref length );

            bool result = are.WaitOne( 5000 );

            Assert.IsTrue( result );
        }

        [TestMethod]
        public void OnConnectedWillSetEngineConnected()
        {
            InitializePlugin();

            Engine.OnConnected();

            Assert.IsTrue( Engine.Connected );
        }

        [TestMethod]
        public void OnDisconnectedWillSetEngineDisconnected()
        {
            InitializePlugin();

            Engine.OnDisconnected();

            Assert.IsFalse( Engine.Connected );
        }

        [TestMethod]
        public void OnDisconnectedWillInvokeDisconnectedEvent()
        {
            InitializePlugin();

            using ( AutoResetEvent are = new AutoResetEvent( false ) )
            {
                void OnDisconnectedEvent()
                {
                    // ReSharper disable once AccessToDisposedClosure
                    are.Set();
                }

                Engine.DisconnectedEvent += OnDisconnectedEvent;

                Engine.OnDisconnected();

                bool result = are.WaitOne( 5000 );

                Assert.IsTrue( result );

                Engine.DisconnectedEvent -= OnDisconnectedEvent;

                are.Dispose();
            }
        }

        [TestMethod]
        public void OnConnectedWillInvokeDisconnectedEvent()
        {
            InitializePlugin();

            using ( AutoResetEvent are = new AutoResetEvent( false ) )
            {
                void OnConnectedEvent()
                {
                    // ReSharper disable once AccessToDisposedClosure
                    are.Set();
                }

                Engine.ConnectedEvent += OnConnectedEvent;

                Engine.OnConnected();

                bool result = are.WaitOne( 5000 );

                Assert.IsTrue( result );

                Engine.ConnectedEvent -= OnConnectedEvent;

                are.Dispose();
            }
        }

        [TestMethod]
        public void WillAutoAcceptPartyInvite()
        {
            Options.CurrentOptions.AutoAcceptPartyInvite = true;
            Options.CurrentOptions.AutoAcceptPartyOnlyFromFriends = false;

            AutoResetEvent are = new AutoResetEvent( false );

            void OnPacketSentEvent( byte[] data, int length )
            {
                if ( data[0] == 0xBF && data[5] == 0x08 )
                {
                    are.Set();
                }
            }

            Engine.InternalPacketSentEvent += OnPacketSentEvent;

            IncomingPacketHandlers.Initialize();

            PacketHandler handler = IncomingPacketHandlers.GetHandler( 0xBF );

            byte[] packet = { 0xBF, 0x00, 0x0A, 0x00, 0x06, 0x07, 0x00, 0xaa, 0xbb, 0xcc };

            handler.OnReceive( new PacketReader( packet, packet.Length, false ) );

            bool result = are.WaitOne( 5000 );

            Assert.IsTrue( result );

            Engine.InternalPacketSentEvent -= OnPacketSentEvent;
        }

        [TestMethod]
        public void WontAutoAcceptPartyInviteNonFriend()
        {
            Options.CurrentOptions.AutoAcceptPartyInvite = true;
            Options.CurrentOptions.AutoAcceptPartyOnlyFromFriends = true;

            void OnPacketSentEvent( byte[] data, int length )
            {
                if ( data[0] == 0xBF && data[5] == 0x08 )
                {
                    Assert.Fail();
                }
            }

            Engine.InternalPacketSentEvent += OnPacketSentEvent;

            IncomingPacketHandlers.Initialize();

            PacketHandler handler = IncomingPacketHandlers.GetHandler( 0xBF );

            byte[] packet = { 0xBF, 0x00, 0x0A, 0x00, 0x06, 0x07, 0x00, 0xaa, 0xbb, 0xcc };

            handler.OnReceive( new PacketReader( packet, packet.Length, false ) );

            Engine.InternalPacketSentEvent -= OnPacketSentEvent;
        }

        [TestMethod]
        public void WillAutoAcceptPartyInviteIfFriend()
        {
            Options.CurrentOptions.AutoAcceptPartyInvite = true;
            Options.CurrentOptions.AutoAcceptPartyOnlyFromFriends = true;

            AutoResetEvent are = new AutoResetEvent( false );

            FriendEntry fe = new FriendEntry { Name = "Test", Serial = 0xaabbcc };

            Options.CurrentOptions.Friends.Add( fe );

            void OnPacketSentEvent( byte[] data, int length )
            {
                if ( data[0] == 0xBF && data[5] == 0x08 )
                {
                    are.Set();
                }
            }

            Engine.InternalPacketSentEvent += OnPacketSentEvent;

            IncomingPacketHandlers.Initialize();

            PacketHandler handler = IncomingPacketHandlers.GetHandler( 0xBF );

            byte[] packet = { 0xBF, 0x00, 0x0A, 0x00, 0x06, 0x07, 0x00, 0xaa, 0xbb, 0xcc };

            handler.OnReceive( new PacketReader( packet, packet.Length, false ) );

            bool result = are.WaitOne( 5000 );

            Assert.IsTrue( result );

            Options.CurrentOptions.Friends.Remove( fe );
            Engine.InternalPacketSentEvent -= OnPacketSentEvent;
        }

        [TestCleanup]
        public void TestCleanup()
        {
            Engine.Connected = false;
        }
    }
}