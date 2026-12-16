using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for LibraryPage.xaml
    /// </summary>
    public partial class LibraryPage
    {
        public LibraryPage()
        {
            DataContext = new LibraryViewModel();
            InitializeComponent();
        }
    }
}
