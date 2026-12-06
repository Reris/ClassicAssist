using Avalonia;
using Avalonia.Headless;

namespace ClassicAssist.Tests
{
    /// <summary>
    ///     A single Avalonia headless session shared by all headless test classes.
    ///     Starting a second <see cref="HeadlessUnitTestSession" /> in the same process breaks runtime XAML
    ///     type resolution in the first one, so every headless test must reuse this instance.
    /// </summary>
    internal static class HeadlessTestSession
    {
        private class TestApp : Application
        {
        }

        internal static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew( typeof( TestApp ) );
    }
}
