using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using Commander;
using PropertyChanged;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    public class EquipmentFocusViewModel
    {
        private string _filter;
        private Unit _selectedUnit;

        public CollectionView UnitView { get; set; }
        public AimSettings Settings => AimSettings.Instance;

        public List<AimPathRow> PathRows { get; set; } = new List<AimPathRow>();
        public AimPathRow SelectedRow { get; set; }
        public string PathInfo { get; set; }

        public string FilterString
        {
            get { return _filter; }
            set { _filter = value; UnitView.Refresh(); }
        }

        public Unit SelectedUnit
        {
            get { return _selectedUnit; }
            set
            {
                var old = (object)_selectedUnit as INotifyPropertyChanged; // interface is woven in by Fody
                if (old != null)
                    old.PropertyChanged -= UnitChanged;
                _selectedUnit = value;
                var now = (object)_selectedUnit as INotifyPropertyChanged;
                if (now != null)
                    now.PropertyChanged += UnitChanged;
                RefreshPath();
                SetTalk(_selectedUnit?.PartyTalkSelect);
            }
        }

        // ---- Focus questions (table 270: when the character asks which focus to take) ----
        private Talk _talk;

        /// <summary>The selected character's talk row, or null if this character never asks the focus question.</summary>
        public Talk SelectedTalk { get; set; }
        public bool HasFocusQuestion => SelectedTalk != null;
        public string FocusDefaults { get; set; }
        public string FocusSummary { get; set; }
        public string FocusWarning { get; set; }
        /// <summary>True when the 2nd question is set before the 1st; the 2nd box turns red.</summary>
        public bool FocusOrderInvalid { get; set; }

        [OnCommand("ResetFocusQuestions")]
        private void ResetFocusQuestions()
        {
            if (SelectedTalk == null)
                return;
            SelectedTalk.FocusBR1 = SelectedTalk.DefaultFocusBR1;
            SelectedTalk.FocusBR2 = SelectedTalk.DefaultFocusBR2;
        }

        private void SetTalk(Talk talk)
        {
            var old = (object)_talk as INotifyPropertyChanged;
            if (old != null)
                old.PropertyChanged -= TalkChanged;
            _talk = talk;
            var now = (object)_talk as INotifyPropertyChanged;
            if (now != null)
                now.PropertyChanged += TalkChanged;
            SelectedTalk = talk;
            RefreshFocusText();
        }

        private void TalkChanged(object sender, PropertyChangedEventArgs e)
        {
            RefreshFocusText();
        }

        private void RefreshFocusText()
        {
            var t = _talk;
            if (_selectedUnit == null)
            {
                FocusDefaults = FocusSummary = FocusWarning = "";
                FocusOrderInvalid = false;
                return;
            }
            if (t == null)
            {
                FocusDefaults = "";
                FocusSummary = "This character never asks the focus question in the game data, so there is nothing to set here.";
                FocusWarning = "";
                FocusOrderInvalid = false;
                return;
            }
            FocusDefaults = $"(game default {t.DefaultFocusBR1} and {t.DefaultFocusBR2})";
            FocusSummary = $"After a battle where your BR reaches {t.FocusBR1}, {_selectedUnit.Name} asks Rush whether to focus on Balanced, Combat or Mystic. "
                         + $"At BR {t.FocusBR2} they ask again. The answer decides which of the three paths below they follow.";
            FocusOrderInvalid = t.FocusBR2 < t.FocusBR1;
            var warnings = new List<string>();
            if (t.FocusBR2 < t.FocusBR1)
                warnings.Add("The second question is set to an earlier BR than the first.");
            if (t.FocusBR1 == t.FocusBR2)
                warnings.Add("Both questions are at the same BR; the character may only ask once.");
            var users = Unit.Units.Count(u => u.PartyTalkSelect != null && u.PartyTalkSelect.Row == t.Row);
            if (users > 1)
                warnings.Add($"{users} character entries share these questions; changing them changes all of them.");
            FocusWarning = string.Join(" ", warnings);
        }

        // ---- Equipment picker ----
        private string _equipmentFilter;

        /// <summary>All 1515 items of the equipment table as "[id] Name", searchable.</summary>
        public CollectionView EquipmentView { get; set; }
        public Equipment SelectedEquipment { get; set; }
        public AimStep SelectedStep { get; set; }

        public string EquipmentFilterString
        {
            get { return _equipmentFilter; }
            set { _equipmentFilter = value; EquipmentView.Refresh(); }
        }

        public bool CanSetEquipment => SelectedStep != null && SelectedEquipment != null;
        public bool CanClear => SelectedStep != null;

        [OnCommand("SetMainHand")]
        private void SetMainHand()
        {
            if (CanSetEquipment)
                SelectedStep.MainId = SelectedEquipment.Id;
        }

        [OnCommand("SetOffHand")]
        private void SetOffHand()
        {
            if (CanSetEquipment)
                SelectedStep.SubId = SelectedEquipment.Id;
        }

        [OnCommand("ClearMainHand")]
        private void ClearMainHand()
        {
            if (CanClear)
                SelectedStep.MainId = -1;
        }

        [OnCommand("ClearOffHand")]
        private void ClearOffHand()
        {
            if (CanClear)
                SelectedStep.SubId = -1;
        }

        private bool EquipmentFilter(object obj)
        {
            var e = obj as Equipment;
            if (e == null)
                return false;
            return string.IsNullOrEmpty(_equipmentFilter) || e.ToString().ToLower().Contains(_equipmentFilter.ToLower());
        }

        public EquipmentFocusViewModel()
        {
            UnitView = (CollectionView)new CollectionViewSource { Source = Unit.Units }.View;
            UnitView.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
            UnitView.Filter = Filter;

            EquipmentView = (CollectionView)new CollectionViewSource { Source = Equipment.Equipments }.View;
            EquipmentView.Filter = EquipmentFilter;
        }

        private void UnitChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Unit.AIMTypeEquipment))
                RefreshPath();
        }

        private void RefreshPath()
        {
            var u = _selectedUnit;
            PathRows = u == null ? new List<AimPathRow>() : AimPathRow.PathFor(u.AIMTypeEquipment);
            SelectedRow = PathRows.FirstOrDefault();
            if (u == null)
                PathInfo = "";
            else if (u.AIMTypeEquipment < 0)
                PathInfo = "This character has no focus path, so they never ask for equipment.";
            else
            {
                var users = Unit.Units.Count(x => x.AIMTypeEquipment == u.AIMTypeEquipment);
                PathInfo = users > 1
                    ? $"Shared: {users} characters use path row {u.AIMTypeEquipment}, so editing the steps below changes all of them."
                    : "";
            }
        }

        private bool Filter(object obj)
        {
            var unit = obj as Unit;
            if (unit == null)
                return false;
            if (unit.AIMTypeEquipment < 0 && unit.Id != 0)
                return false; // nothing to edit; Rush (row 0) stays visible
            return string.IsNullOrEmpty(_filter) || unit.ToString().ToLower().Contains(_filter.ToLower());
        }
    }
}
