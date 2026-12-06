using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Threading;
using ClassicAssist.UI.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     <see cref="StretchyWrapPanel" /> is used in the macros editor footer. When the panel is arranged at zero
    ///     width (the left column dragged all the way over, or the window squeezed), every child measures to zero and
    ///     the proportional arrange divides by zero, producing a NaN rectangle that fails the whole layout pass with
    ///     "Invalid Arrange rectangle".
    /// </summary>
    [TestClass]
    public class StretchyWrapPanelLayoutTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async System.Threading.Tasks.Task ZeroWidthArrangeDoesNotThrow()
        {
            await SESSION.Dispatch( () =>
            {
                // Mirrors the MacrosTabControl footer: a collapsible star column (here driven to zero, as the
                // splitter would) containing a centred StretchyWrapPanel full of buttons.
                StretchyWrapPanel panel = new StretchyWrapPanel
                {
                    Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center
                };

                for ( int i = 0; i < 12; i++ )
                {
                    panel.Children.Add( new Button { Content = "Button " + i } );
                }

                Grid grid = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,0" ) };
                grid.Children.Add( new Button { Height = 15 } );

                Grid.SetColumn( panel, 1 );
                grid.Children.Add( panel );

                Window window = new Window { Width = 400, Height = 300, Content = grid };
                window.Show();
                Dispatcher.UIThread.RunJobs();

                // Reaching this point without an InvalidOperationException is the assertion.
                Assert.AreEqual( 0, panel.Bounds.Width, 0.5 );

                window.Close();
            }, CancellationToken.None );
        }

        [TestMethod]
        public async System.Threading.Tasks.Task ProportionalArrangeStretchesLineToPanelWidth()
        {
            await SESSION.Dispatch( () =>
            {
                StretchyWrapPanel panel = new StretchyWrapPanel { Orientation = Orientation.Horizontal };

                panel.Children.Add( new Button { Content = "A" } );
                panel.Children.Add( new Button { Content = "B" } );
                panel.Children.Add( new Button { Content = "C" } );

                Window window = new Window { Width = 500, Height = 200, Content = panel };
                window.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.AreEqual( 500, panel.Bounds.Width, 0.5 );

                // StretchProportionally should scale the single line so it exactly fills the panel width.
                double arranged = panel.Children.Cast<Control>().Sum( c => c.Bounds.Width );

                // Allow a pixel of accumulated layout rounding.
                Assert.AreEqual( panel.Bounds.Width, arranged, 2.0 );

                foreach ( Control child in panel.Children.Cast<Control>() )
                {
                    Assert.IsTrue( double.IsFinite( child.Bounds.Width ) && child.Bounds.Width >= 0 );
                    Assert.IsTrue( double.IsFinite( child.Bounds.Height ) && child.Bounds.Height >= 0 );
                }

                window.Close();
            }, CancellationToken.None );
        }
    }
}
