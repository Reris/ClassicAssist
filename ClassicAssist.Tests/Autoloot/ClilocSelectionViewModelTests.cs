using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ClassicAssist.UI.ViewModels.Autoloot;
using ClassicAssist.UO.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests.Autoloot
{
    /// <summary>
    ///     Regression tests for the "Choose by Cliloc" selection window's view model. The filter used to clear and
    ///     re-add every match to the bound collection (one notification per entry, seconds for the ~100k entry cliloc
    ///     list) and the OK button never re-evaluated its CanExecute when a row was selected.
    /// </summary>
    [TestClass]
    public class ClilocSelectionViewModelTests
    {
        [TestInitialize]
        [TestCleanup]
        public void ResetClilocs()
        {
            Cliloc.Initialize( () => new Dictionary<int, string>() );
        }

        private static void Seed()
        {
            Cliloc.Initialize( () => new Dictionary<int, string>
            {
                { 1, "Hello World" }, { 2, "Goodbye World" }, { 500000, "Some Cliloc Text" }
            } );
        }

        [TestMethod]
        public void FilterMatchesValueCaseInsensitively()
        {
            Seed();
            ClilocSelectionViewModel vm = new ClilocSelectionViewModel();

            vm.FilterText = "hello";

            Assert.AreEqual( 1, vm.FilteredClilocs.Count );
            Assert.AreEqual( 1, vm.FilteredClilocs[0].Key );
        }

        [TestMethod]
        public void FilterMatchesClilocNumber()
        {
            Seed();
            ClilocSelectionViewModel vm = new ClilocSelectionViewModel();

            vm.FilterText = "500000";

            Assert.AreEqual( 1, vm.FilteredClilocs.Count );
            Assert.AreEqual( 500000, vm.FilteredClilocs[0].Key );
        }

        [TestMethod]
        public void EmptyFilterShowsAllEntries()
        {
            Seed();
            ClilocSelectionViewModel vm = new ClilocSelectionViewModel();

            Assert.AreEqual( 3, vm.FilteredClilocs.Count );

            vm.FilterText = "world";
            Assert.AreEqual( 2, vm.FilteredClilocs.Count );

            vm.FilterText = "";
            Assert.AreEqual( 3, vm.FilteredClilocs.Count );
        }

        /// <summary>
        ///     Filtering must swap in a freshly built collection instead of clearing and adding each match, otherwise
        ///     the bound grid receives one notification per entry and the search becomes unusably slow.
        /// </summary>
        [TestMethod]
        public void FilterReplacesResultsCollectionInOneShot()
        {
            Seed();
            ClilocSelectionViewModel vm = new ClilocSelectionViewModel();

            ObservableCollection<ClilocSelectionViewModel.ClilocEntry> before = vm.FilteredClilocs;
            int oldCollectionMutations = 0;
            int replacements = 0;

            before.CollectionChanged += ( s, e ) => oldCollectionMutations++;

            vm.PropertyChanged += ( s, e ) =>
            {
                if ( e.PropertyName == nameof( ClilocSelectionViewModel.FilteredClilocs ) )
                {
                    replacements++;
                }
            };

            vm.FilterText = "world";

            Assert.AreEqual( 0, oldCollectionMutations, "The previous results collection must not be mutated" );
            Assert.AreEqual( 1, replacements, "The results collection should be replaced in a single notification" );
            Assert.AreNotSame( before, vm.FilteredClilocs );
            Assert.AreEqual( 2, vm.FilteredClilocs.Count );
        }

        [TestMethod]
        public void SelectingAnEntryRaisesOkCanExecuteChanged()
        {
            Seed();
            ClilocSelectionViewModel vm = new ClilocSelectionViewModel();

            Assert.IsFalse( vm.OKCommand.CanExecute( null ) );

            bool raised = false;
            vm.OKCommand.CanExecuteChanged += ( s, e ) => raised = true;

            vm.SelectedCliloc = vm.FilteredClilocs.First();

            Assert.IsTrue( raised, "OKCommand.CanExecuteChanged was not raised after selecting a cliloc" );
            Assert.IsTrue( vm.OKCommand.CanExecute( null ) );
        }
    }
}
