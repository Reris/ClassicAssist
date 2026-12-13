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
using ClassicAssist.Controls.DraggableListBox;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression test for the "agent tab lists are always empty" bug.
    ///     <see cref="DraggableListBox" /> derives from <see cref="ListBox" />. Avalonia resolves a control's
    ///     theme via <c>StyleKeyOverride</c>, which defaults to the concrete type, so the subclass looked up a
    ///     control theme for <c>DraggableListBox</c> (which doesn't exist) instead of inheriting the FluentTheme
    ///     <see cref="ListBox" /> theme. The control ended up with no template, collapsed to zero height and
    ///     rendered nothing, so every list that used it (Organizer / Dress / Friends / Vendor Buy) appeared empty.
    /// </summary>
    [TestClass]
    public class DraggableListBoxThemeTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task DraggableListBoxHasListBoxControlTheme()
        {
            await SESSION.Dispatch( () =>
            {
                Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
                Application.Current.Styles.Add( theme );

                try
                {
                    DraggableListBox list = new DraggableListBox
                    {
                        ItemsSource = new ObservableCollection<string> { "Organizer" }
                    };

                    Window window = new Window { Width = 400, Height = 300, Content = list };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    Assert.IsNotNull( list.Template,
                        "DraggableListBox has no control theme - does it override StyleKeyOverride to ListBox?" );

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
