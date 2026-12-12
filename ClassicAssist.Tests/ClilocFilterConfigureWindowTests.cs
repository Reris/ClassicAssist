using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassicAssist.Controls;
using ClassicAssist.Data.Filters;
using ClassicAssist.UI.ViewModels.Filters;
using ClassicAssist.UI.Views.Filters;
using ClassicAssist.UO.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression tests for the Avalonia port of the Cliloc filter configure window. The window includes
    ///     <c>UI/Views/Debug/Styles.axaml</c> (which overrides the <see cref="ImageButton" /> template) and inherits
    ///     the shared <c>ToolBarStyle1</c> styling, both of which were broken during the WPF migration.
    /// </summary>
    [TestClass]
    public class ClilocFilterConfigureWindowTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task ImageButtonsRenderTheirContent()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    ClilocFilter.Filters.Clear();
                    ClilocFilter.Filters.Add( new FilterClilocEntry { Cliloc = 500000, Replacement = "hello", Hue = -1 } );

                    ClilocFilterConfigureWindow window = new ClilocFilterConfigureWindow();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    List<ImageButton> imageButtons = window.GetVisualDescendants().OfType<ImageButton>().ToList();

                    Assert.IsTrue( imageButtons.Count > 0, "No ImageButtons were found in the window" );

                    foreach ( ImageButton imageButton in imageButtons )
                    {
                        ContentPresenter presenter = imageButton.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault();

                        Assert.IsNotNull( presenter, "ImageButton template is missing a ContentPresenter" );
                        Assert.IsNotNull( presenter.Content, "ImageButton content was not rendered by its template" );
                    }

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        /// <summary>
        ///     The WPF window used a <c>ToolBar</c>, which flows its children horizontally. The Avalonia port replaces it
        ///     with a <c>StackPanel</c>, which defaults to vertical, so the toolbar items must be explicitly laid out as a row.
        /// </summary>
        [TestMethod]
        public async Task ToolBarItemsAreLaidOutHorizontally()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    ClilocFilter.Filters.Clear();

                    ClilocFilterConfigureWindow window = new ClilocFilterConfigureWindow();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    StackPanel toolBar = window.GetVisualDescendants().OfType<StackPanel>()
                        .FirstOrDefault( panel => panel.Classes.Contains( "ToolBarStyle1" ) );

                    Assert.IsNotNull( toolBar, "The window is missing its ToolBarStyle1 StackPanel" );
                    Assert.AreEqual( Orientation.Horizontal, toolBar.Orientation,
                        "The migrated toolbar must flow its items horizontally like the original WPF ToolBar" );

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        /// <summary>
        ///     The <see cref="ImageButton" /> template's <c>Border</c> had no background, so only the drawn icon was
        ///     hit-testable. Clicking the button rectangle (border/padding area) must still invoke the command.
        /// </summary>
        [TestMethod]
        public async Task ClickingAnywhereInButtonBoundsInvokesCommand()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    ClilocFilter.Filters.Clear();
                    Cliloc.Initialize( () => new Dictionary<int, string> { { 500000, "Some cliloc text" } } );

                    ClilocFilterConfigureWindow window = new ClilocFilterConfigureWindow();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    ClilocFilterConfigureViewModel vm = (ClilocFilterConfigureViewModel) window.DataContext;
                    ImageButton addButton = window.GetVisualDescendants().OfType<ImageButton>().First();

                    // A point inside the button bounds but outside the drawn icon (the border/padding area).
                    Point corner = addButton.TranslatePoint( new Point( 1, 1 ), window ) ?? default;

                    window.MouseMove( corner, RawInputModifiers.None );
                    window.MouseDown( corner, MouseButton.Left, RawInputModifiers.None );
                    window.MouseUp( corner, MouseButton.Left, RawInputModifiers.None );
                    Dispatcher.UIThread.RunJobs();

                    Assert.AreEqual( 1, vm.Items.Count,
                        "Clicking the button rectangle, not just the drawn icon, should invoke the command" );

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        private static void AddTheme( Action test )
        {
            Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
            Application.Current.Styles.Add( theme );

            try
            {
                test();
            }
            finally
            {
                Application.Current.Styles.Remove( theme );
                ClilocFilter.Filters.Clear();
            }
        }
    }
}
