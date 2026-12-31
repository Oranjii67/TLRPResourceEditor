using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace TLRPResourceEditor.Views
{
    public partial class EquipmentView : UserControl, IComponentConnector
    {
        public EquipmentView()
        {
            InitializeComponent();
        }

        /// <summary>Keeps the shown effect visible when another item is selected.</summary>
        private void EffectList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var list = (ListBox)sender;
            if (list.SelectedItem != null)
                list.ScrollIntoView(list.SelectedItem);
        }
    }
}