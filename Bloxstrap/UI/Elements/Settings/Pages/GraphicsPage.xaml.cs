using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for GraphicsPage.xaml
    /// </summary>
    public partial class GraphicsPage
    {
        public GraphicsPage()
        {
            DataContext = new GraphicsViewModel();
            InitializeComponent();
        }
    }
}
