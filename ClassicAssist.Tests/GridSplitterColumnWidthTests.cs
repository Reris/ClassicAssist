using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using ClassicAssist.Shared.UI.ValueConverters;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     Regression tests for the GridSplitter "jumps to 0" bug.
    ///     Avalonia's <see cref="ColumnDefinition" /> is an <see cref="Avalonia.AvaloniaObject" /> without a
    ///     DataContext, and there is no implicit conversion between <see cref="double" /> and
    ///     <see cref="GridLength" />. A <c>Width="{Binding SomeDouble}"</c> therefore silently fails, leaving the
    ///     column at its default star width, so a GridSplitter drag funnels all the space into the other column
    ///     and collapses it to zero.
    /// </summary>
    [TestClass]
    public class GridSplitterColumnWidthTests
    {
        [TestMethod]
        public void DoubleToGridLengthConverterConvertsBothWays()
        {
            DoubleToGridLengthConverter converter = new DoubleToGridLengthConverter();

            Assert.AreEqual( new GridLength( 200 ), converter.Convert( 200.0, typeof( GridLength ), null, CultureInfo.InvariantCulture ) );
            Assert.AreEqual( 200.0, converter.ConvertBack( new GridLength( 200 ), typeof( double ), null, CultureInfo.InvariantCulture ) );
            Assert.AreEqual( BindingOperations.DoNothing, converter.Convert( null, typeof( GridLength ), null, CultureInfo.InvariantCulture ) );
            Assert.AreEqual( BindingOperations.DoNothing, converter.ConvertBack( new GridLength( 1, GridUnitType.Star ), typeof( double ), null, CultureInfo.InvariantCulture ) );
        }
    }
}
