using System;
using System.Threading;
using Assistant;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    [TestClass]
    [TestCategory( "Engine" )]
    public class EngineDispatcherResilienceTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async System.Threading.Tasks.Task TryInvokeOnUIThreadRunsTheAction()
        {
            Dispatcher previous = Engine.Dispatcher;

            await SESSION.Dispatch( () =>
            {
                try
                {
                    Engine.Dispatcher = Dispatcher.UIThread;

                    bool ran = false;

                    bool result = Engine.TryInvokeOnUIThread( () => ran = true, TimeSpan.FromSeconds( 1 ) );

                    Assert.IsTrue( result, "The action should run when the dispatcher is pumping." );
                    Assert.IsTrue( ran );
                }
                finally
                {
                    Engine.Dispatcher = previous;
                }
            }, CancellationToken.None );
        }

        [TestMethod]
        public void TryInvokeOnUIThreadGivesUpWithoutADispatcher()
        {
            Dispatcher previous = Engine.Dispatcher;

            try
            {
                Engine.Dispatcher = null;

                bool ran = false;

                bool result = Engine.TryInvokeOnUIThread( () => ran = true, TimeSpan.FromMilliseconds( 50 ) );

                Assert.IsFalse( result, "With no dispatcher the caller must not block." );
                Assert.IsFalse( ran );
            }
            finally
            {
                Engine.Dispatcher = previous;
            }
        }
    }
}
