using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using ClassicAssist.UI.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression test for the same class of bug as <see cref="DraggableListBoxThemeTests" />.
    ///     <see cref="TextBoxKey" /> derives from <see cref="TextBox" /> but didn't override
    ///     <c>StyleKeyOverride</c>, so it looked up a control theme for <c>TextBoxKey</c> (which doesn't exist)
    ///     and rendered nothing instead of the FluentTheme <see cref="TextBox" /> theme.
    /// </summary>
    [TestClass]
    public class TextBoxKeyThemeTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task TextBoxKeyHasTextBoxControlTheme()
        {
            await SESSION.Dispatch( () =>
            {
                Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
                Application.Current.Styles.Add( theme );

                try
                {
                    TextBoxKey textBox = new TextBoxKey();

                    Window window = new Window { Width = 400, Height = 300, Content = textBox };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    Assert.IsNotNull( textBox.Template,
                        "TextBoxKey has no control theme - does it override StyleKeyOverride to TextBox?" );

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
