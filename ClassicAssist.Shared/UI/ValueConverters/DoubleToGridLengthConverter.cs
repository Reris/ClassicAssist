#region License

// Copyright (C) 2025 Reetus
// 
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

#endregion

using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace ClassicAssist.Shared.UI.ValueConverters
{
    /// <summary>
    ///     Converts between <see cref="double" /> pixel values and <see cref="GridLength" />.
    ///     Avalonia has no built in conversion, which means bindings such as
    ///     <c>ColumnDefinition.Width="{Binding SomeDouble}"</c> silently fail and leave the
    ///     column at its default width (causing a GridSplitter to collapse it to zero).
    /// </summary>
    public class DoubleToGridLengthConverter : IValueConverter
    {
        public object Convert( object value, Type targetType, object parameter, CultureInfo culture )
        {
            if ( value == null || value == AvaloniaProperty.UnsetValue )
            {
                return BindingOperations.DoNothing;
            }

            if ( value is double doubleValue )
            {
                return new GridLength( doubleValue );
            }

            if ( value is GridLength gridLength )
            {
                return gridLength;
            }

            return BindingOperations.DoNothing;
        }

        public object ConvertBack( object value, Type targetType, object parameter, CultureInfo culture )
        {
            if ( value == null || value == AvaloniaProperty.UnsetValue )
            {
                return BindingOperations.DoNothing;
            }

            if ( value is double doubleValue )
            {
                return doubleValue;
            }

            if ( value is GridLength gridLength )
            {
                return gridLength.IsAbsolute ? gridLength.Value : (object) BindingOperations.DoNothing;
            }

            return BindingOperations.DoNothing;
        }
    }
}
