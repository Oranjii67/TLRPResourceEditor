using System.Windows.Controls;
using TLRPResourceEditor.ViewModels;

namespace TLRPResourceEditor.Views
{
    public partial class ArtStatsView : UserControl
    {
        public ArtStatsView()
        {
            InitializeComponent();
            // the data may have been read again (mod loaded, language changed) since the tab was last open
            IsVisibleChanged += (s, e) => { if (IsVisible) ((ArtStatsViewModel)DataContext).Refresh(); };
        }
    }
}
