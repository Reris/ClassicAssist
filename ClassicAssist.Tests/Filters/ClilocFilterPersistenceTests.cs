using ClassicAssist.Data.Filters;
using ClassicAssist.UI.ViewModels.Filters;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace ClassicAssist.Tests.Filters
{
    /// <summary>
    ///     Cliloc filter entries are persisted inside the profile's <c>General.Filters[].Options</c>. This guards the
    ///     <see cref="ClilocFilter.Serialize" /> / <see cref="ClilocFilter.Deserialize" /> shape used by that section.
    /// </summary>
    [TestClass]
    public class ClilocFilterPersistenceTests
    {
        [TestInitialize]
        [TestCleanup]
        public void ClearFilters()
        {
            ClilocFilter.Filters.Clear();
        }

        [TestMethod]
        public void EntriesSurviveSerializeAndDeserialize()
        {
            ClilocFilter.Filters.Add( new FilterClilocEntry { Cliloc = 500000, Replacement = "hello", Hue = 42, ShowOverhead = true } );

            ClilocFilter filter = new ClilocFilter();

            JObject serialized = filter.Serialize();

            ClilocFilter.Filters.Clear();
            Assert.AreEqual( 0, ClilocFilter.Filters.Count );

            filter.Deserialize( serialized );

            Assert.AreEqual( 1, ClilocFilter.Filters.Count, "Cliloc filter entry was not restored" );
            Assert.AreEqual( 500000, ClilocFilter.Filters[0].Cliloc );
            Assert.AreEqual( "hello", ClilocFilter.Filters[0].Replacement );
            Assert.AreEqual( 42, ClilocFilter.Filters[0].Hue );
            Assert.IsTrue( ClilocFilter.Filters[0].ShowOverhead );
        }
    }
}
