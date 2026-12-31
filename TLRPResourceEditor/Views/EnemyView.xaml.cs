using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using MahApps.Metro.Controls;

namespace TLRPResourceEditor.Views
{
    public partial class EnemyView : UserControl, IComponentConnector
    {
        public EnemyView()
        {
            InitializeComponent();
            CloseFlyout(null, null); // selections made while the page was built were ignored
        }

        private void EquipmentChangeMainhandFlyoutOpen(object sender, RoutedEventArgs e)
        {
            EquipChangeMain.IsOpen = true;
            EquipChangeOff.IsOpen = false;
        }

        private void EquipmentChangeOffhandFlyoutOpen(object sender, RoutedEventArgs e)
        {
            EquipChangeOff.IsOpen = true;
            EquipChangeMain.IsOpen = false;
        }

        private void MonsterTypeFlyoutOpen(object sender, RoutedEventArgs e)
        {
            MonsterChange.IsOpen = true;
        }

        private void FlyoutDone(object sender, RoutedEventArgs e)
        {
            MonsterChange.IsOpen = false;
            EquipChangeMain.IsOpen = false;
            EquipChangeOff.IsOpen = false;
        }

        private void CloseFlyout(object sender, SelectionChangedEventArgs e)
        {
            // An enemy is already selected while the page is being built; the parts further down do not exist yet then.
            if (OpenMonsterChangeFlyout == null || MonsterFormationList == null) return;
            if (MonsterChange != null)
            {
                MonsterChange.IsOpen = false;
            }
            if (EquipChangeMain != null)
            {
                EquipChangeMain.IsOpen = false;
            }
            if (EquipChangeOff != null)
            {
                EquipChangeOff.IsOpen = false;
            }
            OpenMonsterChangeFlyout.IsEnabled = Monsterlist?.SelectedItem != null;
            if (MonsterFormationList.SelectedItem != null) MonsterFormationList.ScrollIntoView(MonsterFormationList.SelectedItem);
        }
    }
}