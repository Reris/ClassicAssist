using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClassicAssist.Data.Filters;
using ClassicAssist.UI.Views.Filters;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression tests for the Avalonia port of the Sound filter configure window. The original WPF window was a
    ///     <c>ListView</c> with a <c>GridView</c> grouped by category into expanders; Avalonia has no
    ///     <c>CollectionViewSource</c>/<c>GroupStyle</c>, so the port groups explicitly and renders a <see cref="TreeView" />.
    /// </summary>
    [TestClass]
    public class SoundFilterConfigureWindowTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task EntriesAreGroupedByCategoryAndExpanded()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    SoundFilterConfigureWindow window = CreateWindow( out _ );
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    TreeView tree = window.GetVisualDescendants().OfType<TreeView>().First();
                    List<TreeViewItem> allItems = tree.GetVisualDescendants().OfType<TreeViewItem>().ToList();

                    List<TreeViewItem> groups =
                        allItems.Where( i => i.DataContext is SoundFilterCategoryGroup ).ToList();
                    List<TreeViewItem> entries = allItems.Where( i => i.DataContext is SoundFilterEntry ).ToList();

                    Assert.AreEqual( 2, groups.Count, "Items should be grouped into two categories" );
                    Assert.AreEqual( 3, entries.Count, "Every sound entry should be rendered" );

                    CollectionAssert.AreEquivalent( new[] { "Combat", "Magic" },
                        groups.Select( g => ( (SoundFilterCategoryGroup) g.DataContext ).Name ).ToArray(),
                        "Categories should be shown as the expander/group headers" );

                    Assert.IsTrue( groups.All( g => g.IsExpanded ), "Groups should be expanded by default" );
                    Assert.IsTrue( entries.All( e => e.IsVisible ), "Entries should be visible while their group is expanded" );

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        /// <summary>
        ///     The original grid rendered the "✓" checkbox in its own right-hand column. The TreeView port keeps that
        ///     column by right-aligning the checkbox within each row, so every checkbox must line up vertically.
        /// </summary>
        [TestMethod]
        public async Task EnabledCheckboxesAreRightAlignedInAColumn()
        {
            await SESSION.Dispatch( () =>
            {
                AddTheme( () =>
                {
                    SoundFilterConfigureWindow window = CreateWindow( out _ );
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();

                    TreeView tree = window.GetVisualDescendants().OfType<TreeView>().First();
                    List<TreeViewItem> entries = tree.GetVisualDescendants().OfType<TreeViewItem>()
                        .Where( i => i.DataContext is SoundFilterEntry ).ToList();

                    double treeRight = tree.TranslatePoint( new Point( tree.Bounds.Width, 0 ), window )?.X ?? 0;

                    List<double> checkboxRightEdges = new List<double>();

                    foreach ( TreeViewItem entry in entries )
                    {
                        CheckBox checkBox = entry.GetVisualDescendants().OfType<CheckBox>().FirstOrDefault();

                        Assert.IsNotNull( checkBox, "Every sound entry row should render an Enabled checkbox" );

                        double right = checkBox.TranslatePoint( new Point( checkBox.Bounds.Width, 0 ), window )?.X ?? -1;
                        checkboxRightEdges.Add( right );

                        Assert.IsTrue( right <= treeRight + 0.5, "The checkbox column should stay inside the tree bounds" );
                        Assert.IsTrue( treeRight - right < 15, "The checkbox column should be aligned to the right edge" );
                    }

                    Assert.AreEqual( 1, checkboxRightEdges.Distinct( new DoubleComparer() ).Count(),
                        "All checkboxes should share the same right edge (a single aligned column)" );

                    CheckBox first = entries
                        .First( e => ( (SoundFilterEntry) e.DataContext ).Name == "a" )
                        .GetVisualDescendants().OfType<CheckBox>().First();
                    Assert.IsTrue( first.IsChecked, "The checkbox should reflect the entry's Enabled value" );

                    window.Close();
                } );
            }, CancellationToken.None );
        }

        private static SoundFilterConfigureWindow CreateWindow( out ObservableCollection<SoundFilterEntry> items )
        {
            items = new ObservableCollection<SoundFilterEntry>
            {
                new SoundFilterEntry { Name = "a", LocalizedName = "Sword Swing", Category = "Combat", Enabled = true },
                new SoundFilterEntry { Name = "b", LocalizedName = "Shield Block", Category = "Combat" },
                new SoundFilterEntry { Name = "c", LocalizedName = "Fireball", Category = "Magic" }
            };

            return new SoundFilterConfigureWindow( items );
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

        private class DoubleComparer : IEqualityComparer<double>
        {
            public bool Equals( double x, double y )
            {
                return Math.Abs( x - y ) < 0.5;
            }

            public int GetHashCode( double obj )
            {
                return 0;
            }
        }
    }
}
