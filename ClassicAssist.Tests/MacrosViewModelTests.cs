using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using ClassicAssist.Data.Hotkeys;
using ClassicAssist.Data.Hotkeys.Commands;
using ClassicAssist.Data.Macros;
using ClassicAssist.UI.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    [TestClass]
    public class MacrosViewModelTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        private static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds( 30 );

        [TestInitialize]
        public void ResetSharedHotkeyManager()
        {
            HotkeyManager.GetInstance().Items = new ObservableCollection<HotkeyCommand>();
        }

        [TestMethod]
        public async Task NewCommandWillAddItem()
        {
            await RunOnUIThread( () =>
            {
                MacrosTabViewModel model = new MacrosTabViewModel();

                model.NewMacroCommand.Execute( null );

                Assert.AreEqual( 1, model.Items.Count );

                model.Items.Clear();
            } );
        }

        [TestMethod]
        public async Task RemoveCommandWillRemoveItem()
        {
            await RunOnUIThread( () =>
            {
                MacrosTabViewModel model = new MacrosTabViewModel();

                model.NewMacroCommand.Execute( null );

                MacroEntry item = model.Items.FirstOrDefault();

                model.RemoveMacroCommand.Execute( item );

                Assert.AreEqual( 0, model.Items.Count );
            } );
        }

        private static async Task RunOnUIThread( Action action )
        {
            Task dispatch = SESSION.Dispatch( action, CancellationToken.None );

            Task completed = await Task.WhenAny( dispatch, Task.Delay( TIMEOUT ) );

            if ( completed != dispatch )
            {
                Assert.Fail( $"Test did not complete within {TIMEOUT.TotalSeconds:0} seconds." );
            }

            await dispatch;
        }
    }
}
