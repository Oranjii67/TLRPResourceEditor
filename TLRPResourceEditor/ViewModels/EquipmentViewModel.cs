using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using PropertyChanged;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    public class EquipmentViewModel
    {
        private string _filter;
        private Equipment _selected;

        /// <summary>The Effects page (special effect of the selected item).</summary>
        public EffectEditorViewModel Effects { get; } = new EffectEditorViewModel();

        public CollectionView EquipmentListView { get; set; }
        public List<string> RequestedBy { get; set; } = new List<string>();

        public Equipment SelectedEquipment
        {
            get { return _selected; }
            set
            {
                Effects.EnsureLoaded(); // dropdown contents first, then the item they show
                _selected = value;
                RequestedBy = value == null ? new List<string>() : FindRequesters(value.Id);
                Effects.Load(value);
            }
        }

        public string EquipmentFilterString
        {
            get { return _filter; }
            set { _filter = value; EquipmentListView.Refresh(); }
        }

        public EquipmentViewModel()
        {
            EquipmentListView = (CollectionView)new CollectionViewSource { Source = Equipment.Equipments }.View;
            EquipmentListView.SortDescriptions.Add(new SortDescription("Id", ListSortDirection.Ascending));
            EquipmentListView.Filter = Filter;
        }

        /// <summary>Characters whose equipment focus path asks for this item (any focus type, any step).</summary>
        private static List<string> FindRequesters(int id)
        {
            var result = new List<string>();
            foreach (var unit in Unit.Units)
            {
                if (unit.AIMTypeEquipment < 0)
                    continue;
                foreach (var row in AimPathRow.PathFor(unit.AIMTypeEquipment))
                {
                    var step = row.Steps.FirstOrDefault(s => s.BattleRank >= 0 && (s.MainId == id || s.SubId == id));
                    if (step != null)
                    {
                        result.Add($"{unit}  ({row.TypeName}, step {step.Number}, BR {step.BattleRank})");
                        break;
                    }
                }
            }
            if (result.Count == 0)
                result.Add("(no character's focus path asks for this item)");
            return result;
        }

        private bool Filter(object obj)
        {
            var e = obj as Equipment;
            if (e == null)
                return false;
            return string.IsNullOrEmpty(_filter) || e.ToString().ToLower().Contains(_filter.ToLower());
        }
    }
}
