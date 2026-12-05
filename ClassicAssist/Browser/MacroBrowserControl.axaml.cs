using System.IO;
using System.Reflection;
using Avalonia.Controls;

using System.Xml;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;

namespace ClassicAssist.Browser
{
    /// <summary>
    ///     Interaction logic for MainWindow.axaml
    /// </summary>
    public partial class MacroBrowserControl : UserControl
    {
        public MacroBrowserControl()
        {
            InitializeComponent();

            CodeTextEditor.SyntaxHighlighting = HighlightingLoader.Load(
                new XmlTextReader( Path.Combine( Path.GetDirectoryName( Assembly.GetExecutingAssembly().Location ),
                    "Python.Dark.xshd" ) ), HighlightingManager.Instance );
        }
    }
}