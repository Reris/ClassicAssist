using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassicAssist.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression test for the ResponsiveGrid theme-fallback bug.
    ///     <see cref="ResponsiveGrid.UpdateItems" /> re-parents its items into per-column panels. If an item is
    ///     measured after being detached from the visual tree it has no style host, so Avalonia resolves the
    ///     application-level Fluent fallback (and never re-applies the ClassicAssist theme on re-parent). The items
    ///     must therefore be measured while still attached.
    ///     The real theme is loaded at <em>application</em> level on purpose: a window-scoped style does not
    ///     reproduce the fallback.
    /// </summary>
    [TestClass]
    public class ResponsiveGridStyleTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async System.Threading.Tasks.Task ItemsKeepCustomControlThemeAfterReparenting()
        {
            await SESSION.Dispatch( () =>
            {
                Styles theme = (Styles) AvaloniaXamlLoader.Load( new Uri( "avares://ClassicAssist/Resources/Theme.axaml" ) );
                Application.Current.Styles.Add( theme );

                try
                {
                    ResponsiveGrid grid = new ResponsiveGrid { MinWidth = 200 };

                    for ( int i = 0; i < 6; i++ )
                    {
                        grid.Items.Add( new GroupBox
                        {
                            Header = "Group " + i,
                            Content = new StackPanel { Children = { new CheckBox { Content = "Option " + i } } }
                        } );
                    }

                    Window window = new Window { Width = 600, Height = 400, Content = grid };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    // OnLoaded only wires SizeChanged up after the first pass; a resize forces UpdateItems to
                    // re-parent the items (the code path that used to detach and measure).
                    window.Width = 800;
                    Dispatcher.UIThread.RunJobs();
                    window.Width = 600;
                    Dispatcher.UIThread.RunJobs();

                    CheckBox checkBox = grid.GetVisualDescendants().OfType<CheckBox>().FirstOrDefault();
                    Assert.IsNotNull( checkBox, "Expected the themed items to have been laid out." );

                    // The ClassicAssist CheckBox template exposes a named "CheckBorder"; Fluent's does not.
                    List<string> names = checkBox.GetVisualDescendants().OfType<Control>().Select( c => c.Name ).ToList();
                    Assert.IsTrue( names.Contains( "CheckBorder" ), "CheckBox lost the ClassicAssist template after re-parenting." );

                    // Fluent's CheckBox has MinHeight 32, the ClassicAssist theme pins it to 0.
                    Assert.AreEqual( 0, checkBox.MinHeight, "CheckBox resolved the Fluent fallback (MinHeight) after re-parenting." );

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
