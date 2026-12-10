using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using ClassicAssist.Controls.DraggableTreeView;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression test for the "macros / hotkeys / autoloot lists are always empty" bug.
    ///     <see cref="DraggableTreeView" /> derives from <see cref="TreeView" />. Avalonia resolves a control's
    ///     theme via <c>StyleKeyOverride</c>, which defaults to the concrete type, so the subclass looked up a
    ///     control theme for <c>DraggableTreeView</c> (which doesn't exist) instead of inheriting the FluentTheme
    ///     <see cref="TreeView" /> theme. The control ended up with no template and rendered nothing.
    /// </summary>
    [TestClass]
    public class DraggableTreeViewThemeTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task DraggableTreeViewHasTreeViewControlTheme()
        {
            await SESSION.Dispatch( () =>
            {
                Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
                Application.Current.Styles.Add( theme );

                try
                {
                    DraggableTreeView tree = new DraggableTreeView
                    {
                        ItemsSource = new ObservableCollection<string> { "Macro" }
                    };

                    Window window = new Window { Width = 400, Height = 300, Content = tree };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    Assert.IsNotNull( tree.Template,
                        "DraggableTreeView has no control theme - does it override StyleKeyOverride to TreeView?" );

                    window.Close();
                }
                finally
                {
                    Application.Current.Styles.Remove( theme );
                }
            }, CancellationToken.None );
        }
    }
}
