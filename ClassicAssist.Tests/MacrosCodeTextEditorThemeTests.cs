using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Assistant;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using ClassicAssist.Data.Macros;
using ClassicAssist.UI.Views.Macros;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression test for the "macro editor is always empty / not shown at all" bug.
    ///     AvaloniaEdit ships its own control themes which are not part of <see cref="FluentTheme" />. When the
    ///     AvaloniaEdit theme is not included the <see cref="TextEditor" /> has no template, collapses to zero
    ///     height and renders nothing. The real theme is loaded at application level on purpose so the test
    ///     fails when the theme include is missing.
    /// </summary>
    [TestClass]
    public class MacrosCodeTextEditorThemeTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task CodeTextEditorHasControlTheme()
        {
            await SESSION.Dispatch( () =>
            {
                Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
                Application.Current.Styles.Add( theme );

                try
                {
                    Engine.StartupPath = Path.GetDirectoryName( Assembly.GetExecutingAssembly().Location );

                    MacrosCodeTextEditor editor = new MacrosCodeTextEditor
                    {
                        SelectedItem = new MacroEntry { Macro = "print('hello')" }
                    };

                    Window window = new Window { Width = 800, Height = 600, Content = editor };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    TextEditor textEditor = editor.FindControl<TextEditor>( "CodeTextEditor" );

                    Assert.IsNotNull( textEditor, "TextEditor not found" );
                    Assert.IsTrue( textEditor.GetVisualChildren().Any(),
                        "AvaloniaEdit TextEditor has no control theme - is the AvaloniaEdit theme included?" );
                    Assert.AreEqual( "print('hello')", textEditor.Document.Text );
                    Assert.IsTrue( textEditor.Bounds.Height > 0, $"TextEditor has zero height: {textEditor.Bounds}" );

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
