using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Assistant;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using ClassicAssist.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression test for the crash when clicking the edit (pencil) button on a macro row whose name is
    ///     null. Avalonia's <see cref="TextBox.Text" /> can be null (WPF coerced it to an empty string), so
    ///     <c>EditTextBlock.ShowTextBox</c> threw a <see cref="NullReferenceException" /> reading
    ///     <c>Text.Length</c>.
    /// </summary>
    [TestClass]
    public class EditTextBlockTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task PencilButtonWithNullTextDoesNotThrow()
        {
            await SESSION.Dispatch( () =>
            {
                Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
                Application.Current.Styles.Add( theme );

                try
                {
                    Engine.StartupPath = Path.GetDirectoryName( Assembly.GetExecutingAssembly().Location );

                    EditTextBlock edit = new EditTextBlock { Text = null };
                    Window window = new Window { Width = 200, Height = 50, Content = edit };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    Button pencil = edit.FindControl<Button>( "pencilButton" );

                    Assert.IsNotNull( pencil, "pencilButton not found" );

                    pencil.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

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
