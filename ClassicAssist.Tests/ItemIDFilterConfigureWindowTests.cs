using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassicAssist.UI.Views.Filters;
using ClassicAssist.UI.Views.Filters.ItemIDFilter;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression tests for the Avalonia port of the ItemID filter windows. The toolbar was migrated from a WPF
    ///     <c>ToolBar</c> to a plain <c>StackPanel</c>, so the shared <c>Button</c> style (which uses a large
    ///     <c>Padding</c>) must be overridden locally, and the item tooltip must not scale its image to the popup's
    ///     available space.
    /// </summary>
    [TestClass]
    public class ItemIDFilterConfigureWindowTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task ToolBarButtonsAreCompact()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    ItemIDFilterConfigureWindow window = new ItemIDFilterConfigureWindow();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    StackPanel toolBar = window.GetVisualDescendants().OfType<StackPanel>()
                        .FirstOrDefault( panel => panel.Classes.Contains( "ToolBarStyle1" ) );

                    Assert.IsNotNull( toolBar, "The window is missing its ToolBarStyle1 StackPanel" );
                    Assert.AreEqual( Orientation.Horizontal, toolBar.Orientation,
                        "The migrated toolbar must flow its items horizontally like the original WPF ToolBar" );

                    List<Button> buttons = toolBar.GetVisualDescendants().OfType<Button>().ToList();

                    Assert.AreEqual( 2, buttons.Count, "The toolbar should contain an Add and a Remove button" );

                    foreach ( Button button in buttons )
                    {
                        Assert.IsTrue( button.Padding.Left <= 6,
                            $"Toolbar icon buttons must not inherit the global button padding (was {button.Padding})" );
                        Assert.IsTrue( button.Bounds.Width < 40 && button.Bounds.Height < 30,
                            $"Toolbar icon buttons should be compact (was {button.Bounds})" );
                    }

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        /// <summary>
        ///     The tooltip is shown inside a <see cref="ToolTip" /> popup, which measures its content against the screen
        ///     rather than infinity. The item image previously used the default <c>Stretch="Uniform"</c>, so it was scaled
        ///     up to fill the popup (the whole screen) instead of rendering at the graphic's size.
        /// </summary>
        [TestMethod]
        public async Task TooltipSizesToImageRatherThanAvailableSpace()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    ItemIDTooltipControl tooltip = new ItemIDTooltipControl
                    {
                        Image = MakeBitmap( 44, 44 ), ItemName = "Some item name"
                    };

                    // A large host means a buggy Uniform image would measure to fill it.
                    Window window = new Window { Width = 800, Height = 600, Content = tooltip };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    Assert.IsTrue( tooltip.DesiredSize.Height < 100,
                        $"The tooltip should hug the image, not fill the available space (was {tooltip.DesiredSize})" );
                    Assert.IsTrue( tooltip.DesiredSize.Width < 400,
                        $"The tooltip should hug the image, not fill the available space (was {tooltip.DesiredSize})" );

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        /// <summary>
        ///     The WPF window laid the toolbar and the list out inside the same margin. The migrated outer grid had no
        ///     margin while the list grid carried its own, so the buttons were indented differently to the list.
        /// </summary>
        [TestMethod]
        public async Task ToolBarIsAlignedWithTheList()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    ItemIDFilterConfigureWindow window = new ItemIDFilterConfigureWindow();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    StackPanel toolBar = window.GetVisualDescendants().OfType<StackPanel>()
                        .FirstOrDefault( panel => panel.Classes.Contains( "ToolBarStyle1" ) );
                    DataGrid grid = window.GetVisualDescendants().OfType<DataGrid>().First();

                    double toolBarLeft = toolBar.TranslatePoint( new Point( 0, 0 ), window )?.X ?? -1;
                    double gridLeft = grid.TranslatePoint( new Point( 0, 0 ), window )?.X ?? -2;

                    Assert.IsTrue( Math.Abs( toolBarLeft - gridLeft ) < 1,
                        $"The toolbar buttons should line up with the list (toolbar x={toolBarLeft}, list x={gridLeft})" );

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        private static Bitmap MakeBitmap( int width, int height )
        {
            WriteableBitmap bmp = new WriteableBitmap( new PixelSize( width, height ), new Vector( 96, 96 ),
                PixelFormat.Bgra8888, AlphaFormat.Premul );

            using ( ILockedFramebuffer fb = bmp.Lock() )
            {
            }

            return bmp;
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
            }
        }
    }
}
