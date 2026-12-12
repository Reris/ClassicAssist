using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassicAssist.Shared.Resources;
using ClassicAssist.Shared.UI;
using ClassicAssist.Shared.UI.Compat;
using ClassicAssist.UI.ViewModels.Autoloot;
using ClassicAssist.UI.Views.Autoloot;
using ClassicAssist.UO.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     <see cref="WindowDialogExtensions.ShowDialogAsync" /> shows a dialog and callers read its result after
    ///     awaiting. The plugin hosts Avalonia without a classic desktop lifetime, so the helper used to return an
    ///     already-completed task - the caller resumed before the dialog was even used and the chosen value was
    ///     never applied.
    /// </summary>
    [TestClass]
    public class ShowDialogAsyncTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task DoesNotCompleteUntilWindowCloses()
        {
            await SESSION.Dispatch( async () =>
            {
                Window window = new Window();
                Task completion = window.ShowDialogAsync();

                Assert.IsFalse( completion.IsCompleted, "ShowDialogAsync completed before the window was closed" );

                window.Close();
                await completion;

                return true;
            }, CancellationToken.None );
        }

        [TestMethod]
        public async Task ClilocSelectionOkAppliesSelectionAfterClose()
        {
            await SESSION.Dispatch( async () =>
            {
                Cliloc.Initialize( () => new Dictionary<int, string> { { 500000, "Some cliloc text" } } );

                ClilocSelectionViewModel vm = new ClilocSelectionViewModel();
                ClilocSelectionWindow window = new ClilocSelectionWindow { DataContext = vm };

                Task dialog = window.ShowDialogAsync();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.IsFalse( dialog.IsCompleted );

                vm.SelectedCliloc = vm.FilteredClilocs.First();
                Dispatcher.UIThread.RunJobs();

                Button ok = window.GetVisualDescendants().OfType<Button>()
                    .First( button => Equals( button.Content, Strings.OK ) );

                Assert.IsTrue( ok.IsEffectivelyEnabled );

                // Simulate the real click: the CloseOnClickBehaviour closes the window from the Click event, which is
                // raised before the command that sets the dialog result runs.
                typeof( Button ).GetMethod( "OnClick", BindingFlags.NonPublic | BindingFlags.Instance )
                    .Invoke( ok, null );

                await dialog;

                Assert.IsTrue( Dispatcher.UIThread.CheckAccess(), "The continuation must resume on the UI thread" );
                Assert.AreEqual( DialogResult.OK, vm.DialogResult, "OK did not record the dialog result" );
                Assert.IsNotNull( vm.SelectedCliloc, "The selection was lost when the window closed" );
                Assert.AreEqual( 500000, vm.SelectedCliloc.Key );

                return true;
            }, CancellationToken.None );
        }
    }
}
