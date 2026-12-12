using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression tests for the restyled numeric up/down. The pre-Avalonia UI used Xceed's IntegerUpDown - a
    ///     compact, whole-number spin box. The Avalonia port used the stock Fluent NumericUpDown, which is 32px tall
    ///     with two 34px-wide spinner buttons. <c>Resources/NumericUpDown.axaml</c> shrinks it back down to the
    ///     original size (keeping Avalonia's own spinner button look) and restricts it to integers.
    /// </summary>
    [TestClass]
    public class NumericUpDownThemeTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task SpinnerIsCompactAndKeepsTheFluentButtonStyle()
        {
            await SESSION.Dispatch( () => AddTheme( () =>
            {
                Window window = ShowOut( new NumericUpDown { Minimum = 0, Maximum = 100, Value = 5, Width = 120 }, out NumericUpDown spinBox );

                try
                {
                    Assert.IsTrue( spinBox.Bounds.Height <= 24,
                        $"The restyled NumericUpDown should be compact like the original IntegerUpDown, but was {spinBox.Bounds.Height}px tall" );

                    RepeatButton increase = GetButton( spinBox, "PART_IncreaseButton" );
                    RepeatButton decrease = GetButton( spinBox, "PART_DecreaseButton" );

                    Assert.IsNotNull( increase, "The spinner is missing its increase button" );
                    Assert.IsNotNull( decrease, "The spinner is missing its decrease button" );

                    Assert.IsTrue( increase.Bounds.Width <= 20,
                        $"The increase button should be narrow (WPF-sized), but was {increase.Bounds.Width}px wide" );
                    Assert.IsTrue( decrease.Bounds.Width <= 20,
                        $"The decrease button should be narrow (WPF-sized), but was {decrease.Bounds.Width}px wide" );

                    // The buttons carry the Fluent spinner theme, so Avalonia's own button style (chevron, hover,
                    // pressed) is preserved rather than replaced.
                    Assert.IsNotNull( increase.Theme, "The spinner buttons should keep Avalonia's Fluent button style" );

                    // The rest of the box should stay a normal themed text box (not stretched by the global
                    // Button padding, which RepeatButton otherwise inherits as a Button subclass).
                    Assert.AreEqual( new Thickness( 0 ), increase.Padding,
                        "The spinner buttons must not inherit the global Button padding" );
                }
                finally
                {
                    window.Close();
                }
            } ), CancellationToken.None );
        }

        [TestMethod]
        public async Task OnlyAcceptsWholeNumbers()
        {
            await SESSION.Dispatch( () => AddTheme( () =>
            {
                Window window = ShowOut( new NumericUpDown { Minimum = 0, Maximum = 100, Value = 5 }, out NumericUpDown spinBox );

                try
                {
                    Assert.AreEqual( "0", spinBox.FormatString, "Values should be displayed without decimals" );
                    Assert.AreEqual( 1m, spinBox.Increment, "The spinner should step by whole numbers" );
                    Assert.AreEqual( NumberStyles.Integer, spinBox.ParsingNumberStyle,
                        "Only integer input should be accepted" );

                    // Typing a fractional value must not update the underlying (integer) value.
                    spinBox.Text = "5.5";
                    Dispatcher.UIThread.RunJobs();

                    Assert.AreEqual( 5m, spinBox.Value, "A fractional entry must not be accepted" );
                }
                finally
                {
                    window.Close();
                }
            } ), CancellationToken.None );
        }

        [TestMethod]
        public async Task SpinnerButtonsChangeTheValue()
        {
            await SESSION.Dispatch( () => AddTheme( () =>
            {
                Window window = ShowOut( new NumericUpDown { Minimum = 0, Maximum = 10, Value = 5 }, out NumericUpDown spinBox );

                try
                {
                    Click( window, GetButton( spinBox, "PART_DecreaseButton" ) );
                    Assert.AreEqual( 4m, spinBox.Value, "Clicking the decrease button should decrement the value" );

                    Click( window, GetButton( spinBox, "PART_IncreaseButton" ) );
                    Click( window, GetButton( spinBox, "PART_IncreaseButton" ) );
                    Assert.AreEqual( 6m, spinBox.Value, "Clicking the increase button should increment the value" );
                }
                finally
                {
                    window.Close();
                }
            } ), CancellationToken.None );
        }

        private static RepeatButton GetButton( NumericUpDown spinBox, string name )
        {
            return spinBox.GetVisualDescendants().OfType<RepeatButton>().FirstOrDefault( b => b.Name == name );
        }

        private static Window ShowOut( NumericUpDown spinBox, out NumericUpDown outSpinBox )
        {
            outSpinBox = spinBox;

            StackPanel panel = new StackPanel
            {
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top
            };
            panel.Children.Add( spinBox );

            Window window = new Window { Width = 300, Height = 120, Content = panel };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            return window;
        }

        private static void Click( Window window, Control control )
        {
            Point point = control.TranslatePoint( new Point( control.Bounds.Width / 2, control.Bounds.Height / 2 ), window ) ?? default;

            window.MouseMove( point, RawInputModifiers.None );
            window.MouseDown( point, MouseButton.Left, RawInputModifiers.None );
            window.MouseUp( point, MouseButton.Left, RawInputModifiers.None );
            Dispatcher.UIThread.RunJobs();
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
