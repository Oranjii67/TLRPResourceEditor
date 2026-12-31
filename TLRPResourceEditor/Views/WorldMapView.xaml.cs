using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TLRPResourceEditor.ViewModels;

namespace TLRPResourceEditor.Views
{
    public partial class WorldMapView : UserControl
    {
        public WorldMapView()
        {
            InitializeComponent();
            IsVisibleChanged += (s, e) =>
            {
                if (!IsVisible) return;
                Mouse.OverrideCursor = Cursors.Wait; // reading all maps takes a moment the first time
                try { ((WorldMapViewModel)DataContext).Open(); }
                finally { Mouse.OverrideCursor = null; }
            };
        }

        private void ShowAll(object sender, RoutedEventArgs e) => Drawing.Fit();
    }
}
