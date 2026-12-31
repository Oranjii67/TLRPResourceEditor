using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using PropertyChanged;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    class UnitViewModel
    {
        private Unit _selectedUnit;
        private string _unitFilterString;

        public CollectionView UnitView { get; set; }

        public Unit SelectedUnit
        {
            get { return _selectedUnit; }
            set
            {
                if (ClassChoices == null || ClassChoices.Count == 0)
                    ClassChoices = LoadClassChoices(); // data may not have been loaded when this view was created
                _selectedUnit = value;
                foreach (var tab in ArtTabs)
                    tab.Load(value);
            }
        }

        public string UnitFilterString { get { return _unitFilterString; } set { _unitFilterString = value; UnitView.Refresh(); } }

        /// <summary>All classes as "Name [id]" for the class dropdown (Key = class id).</summary>
        public List<KeyValuePair<int, string>> ClassChoices { get; set; }

        /// <summary>Combat / Mystic / Item tabs of the "Starting arts" section.</summary>
        public List<ArtTabViewModel> ArtTabs { get; } = new List<ArtTabViewModel>
        {
            new ArtTabViewModel(ArtKind.Combat, "Combat arts"),
            new ArtTabViewModel(ArtKind.Mystic, "Mystic arts"),
            new ArtTabViewModel(ArtKind.Item, "Item arts"),
        };

        public bool ArtNamesMissing => !StartingArts.NamesFound;

        // Arts learned later (table 270 questions)
        public List<MysticArts> MysticArtsList { get; set; } = Enum.GetValues(typeof(MysticArts)).Cast<MysticArts>().ToList();
        private MysticArts? selectedMysticArts;
        public MysticArts? SelectedMysticArts
        {
            get { return (SelectedUnit != null && SelectedUnit.PartyTalkSelect != null) ? SelectedUnit.PartyTalkSelect.MysticArtLearned : selectedMysticArts; }
            set { if (SelectedUnit != null && SelectedUnit.PartyTalkSelect != null && value != null) SelectedUnit.PartyTalkSelect.MysticArtLearned = (MysticArts)value; }
        }

        public List<ItemArts> ItemArtsList { get; set; } = Enum.GetValues(typeof(ItemArts)).Cast<ItemArts>().ToList();
        private ItemArts? selectedItemArts;
        public ItemArts? SelectedItemArts
        {
            get { return (SelectedUnit != null && SelectedUnit.PartyTalkSelect != null) ? SelectedUnit.PartyTalkSelect.ItemArtLearned : selectedItemArts; }
            set { if (SelectedUnit != null && SelectedUnit.PartyTalkSelect != null && value != null) SelectedUnit.PartyTalkSelect.ItemArtLearned = (ItemArts)value; }
        }

        public UnitViewModel()
        {
            UnitView = (CollectionView)new CollectionViewSource { Source = Unit.Units }.View;
            UnitView.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
            UnitView.Filter = UnitFilter;
            ClassChoices = LoadClassChoices();
        }

        private static List<KeyValuePair<int, string>> LoadClassChoices()
        {
            try { return Unit.ClassChoices; }
            catch { return new List<KeyValuePair<int, string>>(); }
        }

        private bool UnitFilter(object obj)
        {
            var unit = obj as Unit;
            if (_unitFilterString == null || unit == null)
                return true;

            return unit.Name.ToLower().Contains(_unitFilterString.ToLower());
        }
    }

    /// <summary>One tab (Combat / Mystic / Item) of the starting-arts editor.</summary>
    class ArtTabViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private Unit _unit;
        private ArtSet _set;

        public ArtTabViewModel(ArtKind kind, string title)
        {
            Kind = kind;
            Title = title;
            Header = title;
            AddArt = new RelayCommand(p => { (p as ArtCategoryRow)?.Add(); Refresh(); }, p => (p as ArtCategoryRow)?.CanAdd == true);
            RemoveArt = new RelayCommand(p => { var s = p as ArtSlotView; s?.Row.RemoveAt(s.Slot); Refresh(); }, p => (p as ArtSlotView)?.IsEditable == true);
        }

        public ArtKind Kind { get; }
        public string Title { get; }
        public RelayCommand AddArt { get; }
        public RelayCommand RemoveArt { get; }

        /// <summary>Every set of this kind, for the "uses art set" dropdown.</summary>
        public List<ArtSet> AllSets { get; private set; } = new List<ArtSet>();
        public List<ArtCategoryRow> Rows { get; private set; } = new List<ArtCategoryRow>();
        public string Header { get; private set; }
        public string Note { get; private set; }
        public bool NoteIsWarning { get; private set; }
        public bool IsEditable { get; private set; }

        public ArtSet SelectedSet
        {
            get { return _set; }
            set
            {
                if (value == null || _unit == null || value == _set)
                    return;
                _unit.SetArtSet(Kind, value.Id);
                Load(_unit);
            }
        }

        public void Load(Unit unit)
        {
            _unit = unit;
            _set = unit == null ? null : StartingArts.Find(Kind, unit.ArtSetId(Kind));
            Rows = _set?.Rows ?? new List<ArtCategoryRow>();
            Refresh();
        }

        private void Refresh()
        {
            var set = _set;
            IsEditable = set != null && !set.IsLocked;
            Header = $"{Title} ({Rows.Sum(r => r.Filled.Count)})";
            if (_unit == null || set == null)
            {
                Note = _unit == null ? "" : "This character's art set was not found in the game data.";
                NoteIsWarning = _unit != null;
            }
            else if (set.IsLocked)
            {
                Note = $"Uses the shared empty placeholder set ({set.Users.Count} character entries use it), so it can't be edited. " +
                       "To give this character starting arts, pick a set that has arts in the list above.";
                NoteIsWarning = true;
            }
            else
            {
                var users = set.Users.Select(u => u.Name).Distinct().ToList();
                if (users.Count > 1)
                {
                    Note = $"Shared set: {users.Count} characters start with these arts ({string.Join(", ", users.Take(6))}{(users.Count > 6 ? ", ..." : "")}). " +
                           "Changing an art here changes it for all of them.";
                    NoteIsWarning = true;
                }
                else
                {
                    Note = "Only this character uses this set.";
                    NoteIsWarning = false;
                }
            }
            // rebuild so the dropdown texts ("used by ...", arts list) are current
            AllSets = StartingArts.Sets.Where(s => s.Kind == Kind).ToList();
            Notify(nameof(AllSets), nameof(SelectedSet), nameof(Rows), nameof(Header), nameof(Note), nameof(NoteIsWarning), nameof(IsEditable));
        }
    }
}
