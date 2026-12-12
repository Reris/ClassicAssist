using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassicAssist.UI.ViewModels.Autoloot;
using ClassicAssist.UI.Views.Autoloot;
using ClassicAssist.UO.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests.Autoloot
{
    /// <summary>
    ///     The window is always given its view model by the caller (there is no longer a redundant view model built
    ///     from XAML), so the bindings must resolve against the external <c>DataContext</c>.
    /// </summary>
    [TestClass]
    public class ClilocSelectionWindowTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task BindsToExternalDataContext()
        {
            await SESSION.Dispatch( () =>
            {
                Cliloc.Initialize( () => new Dictionary<int, string> { { 1, "Hello" }, { 2, "World" } } );

                ClilocSelectionViewModel vm = new ClilocSelectionViewModel();
                ClilocSelectionWindow window = new ClilocSelectionWindow { DataContext = vm };
                window.Show();
                Dispatcher.UIThread.RunJobs();

                DataGrid grid = window.GetVisualDescendants().OfType<DataGrid>().First();
                TextBox search = window.GetVisualDescendants().OfType<TextBox>().First();
                Button ok = window.GetVisualDescendants().OfType<Button>()
                    .First( button => Equals( button.Content, ClassicAssist.Shared.Resources.Strings.OK ) );

                Assert.AreSame( vm.FilteredClilocs, grid.ItemsSource );

                search.Text = "Hello";
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual( 1, vm.FilteredClilocs.Count );

                Assert.IsFalse( ok.IsEffectivelyEnabled, "OK should be disabled until a cliloc is selected" );

                grid.SelectedItem = vm.FilteredClilocs.First();
                Dispatcher.UIThread.RunJobs();

                Assert.IsTrue( ok.IsEffectivelyEnabled, "OK should be enabled once a cliloc is selected" );

                window.Close();
            }, CancellationToken.None );
        }
    }
}
