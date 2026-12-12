using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassicAssist.Data.Hotkeys;
using ClassicAssist.Data.Hotkeys.Commands;
using ClassicAssist.UI.ViewModels;
using ClassicAssist.UI.Views;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     The hotkeys list is a <see cref="TreeView" /> (as it was in WPF before the grouped ListView experiment).
    ///     These tests exercise the two-way selection and expansion bindings plus native scrolling, and guard against
    ///     the previous mouse-wheel handler regressing (it re-raised the wheel event back to itself and stack overflowed).
    /// </summary>
    [TestClass]
    public class HotkeysTabTreeViewTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        private static HotkeyCommand BuildCategory( string name, bool expanded, int childCount )
        {
            HotkeyCommand category = new HotkeyCommand { Name = name, IsCategory = true, IsExpanded = expanded };
            ObservableCollection<HotkeyEntry> children = new ObservableCollection<HotkeyEntry>();

            for ( int i = 0; i < childCount; i++ )
            {
                children.Add( new HotkeyCommand { Name = $"Item {i}" } );
            }

            category.Children = children;

            return category;
        }

        private static TreeViewItem Find( TreeView tree, object item )
        {
            return tree.GetVisualDescendants().OfType<TreeViewItem>()
                .FirstOrDefault( tvi => ReferenceEquals( tvi.DataContext, item ) );
        }

        private static Task RunWithControl( Func<ObservableCollection<HotkeyCommand>> setup,
            Action<HotkeysTabViewModel, Window> body )
        {
            return SESSION.Dispatch( () =>
            {
                Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
                Application.Current.Styles.Add( theme );

                ObservableCollection<HotkeyCommand> previous = HotkeyManager.GetInstance().Items;

                try
                {
                    // The ViewModel snapshots HotkeyManager.Items when it is created, so the data must be in place first.
                    HotkeyManager.GetInstance().Items = setup();

                    HotkeysTabViewModel viewModel = new HotkeysTabViewModel { FilterText = string.Empty };

                    HotkeysTabControl control = new HotkeysTabControl { DataContext = viewModel };

                    Window window = new Window { Width = 500, Height = 300, Content = control };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    body( viewModel, window );

                    window.Close();
                }
                finally
                {
                    HotkeyManager.GetInstance().Items = previous;
                    Application.Current.Styles.Remove( theme );
                }
            }, CancellationToken.None );
        }

        [TestMethod]
        public async Task CategoriesExpandAndSelectionIsTwoWay()
        {
            await RunWithControl( () => new ObservableCollection<HotkeyCommand> { BuildCategory( "Commands", true, 3 ) },
                ( viewModel, window ) =>
            {
                HotkeyCommand category = viewModel.FilterItems[0];

                HotkeysTabControl control = (HotkeysTabControl) window.Content;
                TreeView tree = control.GetVisualDescendants().OfType<TreeView>().First();

                TreeViewItem categoryContainer = Find( tree, category );
                Assert.IsNotNull( categoryContainer, "Category was not rendered" );
                Assert.IsTrue( categoryContainer.IsExpanded, "Category did not reflect the ViewModel IsExpanded value" );

                HotkeyEntry first = category.Children[0];
                HotkeyEntry second = category.Children[1];

                TreeViewItem firstContainer = Find( tree, first );
                Assert.IsNotNull( firstContainer, "Child was not rendered" );

                // View -> ViewModel
                firstContainer.IsSelected = true;
                Dispatcher.UIThread.RunJobs();
                Assert.AreSame( first, viewModel.SelectedItem, "Selecting a tree item did not update the ViewModel" );

                // ViewModel -> View
                viewModel.SelectedItem = second;
                Dispatcher.UIThread.RunJobs();
                TreeViewItem secondContainer = Find( tree, second );
                Assert.IsTrue( secondContainer.IsSelected, "ViewModel selection did not select the tree item" );
                Assert.IsFalse( firstContainer.IsSelected, "Previous item stayed selected" );

                int selectedCount = tree.GetVisualDescendants().OfType<TreeViewItem>().Count( tvi => tvi.IsSelected );
                Assert.AreEqual( 1, selectedCount, "More than one tree item is selected" );
            } );
        }

        [TestMethod]
        public async Task MouseWheelScrollsTheList()
        {
            await RunWithControl( () => new ObservableCollection<HotkeyCommand> { BuildCategory( "Commands", true, 60 ) },
                ( viewModel, window ) =>
            {
                HotkeysTabControl control = (HotkeysTabControl) window.Content;
                TreeView tree = control.GetVisualDescendants().OfType<TreeView>().First();
                ScrollViewer scrollViewer = tree.GetVisualDescendants().OfType<ScrollViewer>().First();

                Assert.IsTrue( scrollViewer.Extent.Height > scrollViewer.Viewport.Height,
                    "Test setup is wrong - the list is not scrollable" );

                double before = scrollViewer.Offset.Y;

                Point point = tree.TranslatePoint( new Point( 40, 40 ), window ) ?? new Point( 40, 40 );
                window.MouseWheel( point, new Vector( 0, -3 ) );
                Dispatcher.UIThread.RunJobs();

                Assert.AreNotEqual( before, scrollViewer.Offset.Y,
                    "Mouse wheel over the list did not scroll it" );
            } );
        }
    }
}
