using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>One property line of the effect being edited.</summary>
    public abstract class EffectValueRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected EffectValueRow(EquipmentEffect effect, EffectField field)
        {
            Effect = effect;
            Field = field;
        }

        public EquipmentEffect Effect { get; }
        public EffectField Field { get; }
        public string Label => Field.Label;
        public string ScaleText => Field.ScaleText;

        public int Value
        {
            get { return Effect.GetValue(Field); }
            set
            {
                if (value == Effect.GetValue(Field)) return;
                Effect.SetValue(Field, value);
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Value"));
            }
        }
    }

    public class EffectNumberRow : EffectValueRow
    {
        public EffectNumberRow(EquipmentEffect effect, EffectField field) : base(effect, field) { }
    }

    public class EffectChoiceRow : EffectValueRow
    {
        public EffectChoiceRow(EquipmentEffect effect, EffectField field) : base(effect, field)
        {
            Choices = EquipmentEffect.Choices(field, effect.GetValue(field));
        }

        public List<KeyValuePair<int, string>> Choices { get; }
    }

    /// <summary>The "Special effect" part of the Equipment tab: browse, assign, copy and edit effects (table 84).</summary>
    public class EffectEditorViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private Equipment _item;
        private EquipmentEffect _current;
        private string _filter = "";
        private bool _onlyUsed;
        private List<EquipmentEffect> _loadedFrom;
        private readonly HashSet<int> _pinned = new HashSet<int>(); // fields added by the user that still have no value

        public EffectEditorViewModel()
        {
            UseOnItem = new RelayCommand(p => { _item.Effect = _current.Id; Refresh(); }, p => CanUse);
            MakeCopy = new RelayCommand(p => MakeOwnCopy(), p => _item != null && _current != null && _current.Id != 0);
            Reset = new RelayCommand(p => { _current.ResetToOriginal(); _pinned.Clear(); Refresh(); }, p => _current != null && _current.IsModified);
            AddField = new RelayCommand(p => Add(SelectedAdd), p => _current != null && _current.Id != 0 && SelectedAdd != null);
            RemoveField = new RelayCommand(p => Remove((p as EffectValueRow)?.Field), p => p is EffectValueRow);
        }

        public ICommand UseOnItem { get; }
        public ICommand MakeCopy { get; }
        public ICommand Reset { get; }
        public ICommand AddField { get; }
        public ICommand RemoveField { get; }

        public List<KeyValuePair<int, string>> StatusChoices { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<KeyValuePair<int, string>> DamageTypeChoices { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<KeyValuePair<int, string>> NameChoices { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<EquipmentEffect> EffectList { get; private set; } = new List<EquipmentEffect>();
        public List<EffectField> AddChoices { get; private set; } = new List<EffectField>();
        public EffectField SelectedAdd { get; set; }
        public ObservableCollection<EffectValueRow> Rows { get; } = new ObservableCollection<EffectValueRow>();

        public string ItemEffectText { get; private set; } = "";
        public string Note { get; private set; } = "";
        public bool NoteIsWarning { get; private set; }
        /// <summary>Row 0 is "no effect" for every item without one, so it must stay empty.</summary>
        public bool IsEditable => _current != null && _current.Id != 0;
        public bool CanUse => _item != null && _current != null && _item.Effect != _current.Id;

        public string Filter
        {
            get { return _filter; }
            set { _filter = value ?? ""; RebuildList(); }
        }

        public bool OnlyUsed
        {
            get { return _onlyUsed; }
            set { _onlyUsed = value; RebuildList(); }
        }

        /// <summary>The effect shown on the right. Selecting one only shows it; "Use on this item" assigns it.</summary>
        public EquipmentEffect Current
        {
            get { return _current; }
            set
            {
                if (value == null || value == _current) return; // null = the list was filtered, keep what is shown
                _current = value;
                _pinned.Clear();
                Refresh();
            }
        }

        public int NameId
        {
            get { return _current == null ? 1 : _current.NameId; }
            set { if (_current != null && _current.Id != 0 && value > 0 && value != _current.NameId) { _current.NameId = value; Refresh(); } }
        }

        /// <summary>Fills the dropdowns. Must run before the item is shown, so they already contain its values.</summary>
        public void EnsureLoaded()
        {
            if (_loadedFrom == EquipmentEffect.All) return;
            _loadedFrom = EquipmentEffect.All;
            _current = null;
            _pinned.Clear();
            StatusChoices = InflictedStatus.Choices();
            DamageTypeChoices = Enumerable.Range(0, 16).Select(i => new KeyValuePair<int, string>(i, DamageTypeText(i))).ToList();
            var names = new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(1, "(no text)") };
            for (var i = 2; i < GameWords.Effects.Count && i < 1181; i++)
            {
                var text = GameWords.Text(GameWords.Effects, i);
                if (text != null) names.Add(new KeyValuePair<int, string>(i, text));
            }
            NameChoices = names;
            Notify("StatusChoices", "DamageTypeChoices", "NameChoices");
            RebuildList();
        }

        // Table 83: the three grades add 20 / 50 / 100, "Omni" counts as every type.
        internal static string DamageTypeText(int i)
        {
            var name = GameWords.DamageType(i);
            if (i == 0) return name;
            return i < 13 ? $"{name} ({new[] { 20, 50, 100 }[(i - 1) % 3]})" : $"{name} ({new[] { 100, 150, 200 }[i - 13]})";
        }

        public void Load(Equipment item)
        {
            EnsureLoaded();
            _item = item;
            _pinned.Clear();
            _current = item == null ? null : EquipmentEffect.Get(item.Effect);
            Refresh();
        }

        private void RebuildList()
        {
            var words = _filter.ToLower().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var used = _onlyUsed ? new HashSet<int>(Equipment.Equipments.Select(e => e.Effect)) : null;
            EffectList = EquipmentEffect.All.Where(e => (e.Id == 0 || !e.IsBlank) && (used == null || used.Contains(e.Id)))
                .Where(e => { var t = (e.Display + " " + e.Summary).ToLower(); return words.All(t.Contains); }).ToList();
            Notify("EffectList", "Current");
        }

        private void MakeOwnCopy()
        {
            var copy = _current.CopyToSpareRow();
            if (copy == null)
            {
                Note = "There is no unused effect slot left for another copy.";
                NoteIsWarning = true;
                Notify("Note", "NoteIsWarning");
                return;
            }
            _item.Effect = copy.Id;
            _current = copy;
            _pinned.Clear();
            RebuildList();
            Refresh();
        }

        private void Add(EffectField field)
        {
            foreach (var f in WithPair(field))
            {
                _pinned.Add(f.Offset);
                if (f.Kind == EffectKind.Number && f.Scale.Length > 0) _current.SetValue(f, f.Scale[0]);
                else if (f.Kind == EffectKind.Flag) _current.SetValue(f, 1);
            }
            Refresh();
        }

        private void Remove(EffectField field)
        {
            if (field == null || _current == null) return;
            foreach (var f in WithPair(field))
            {
                _pinned.Remove(f.Offset);
                _current.SetValue(f, f.None);
            }
            Refresh();
        }

        private static IEnumerable<EffectField> WithPair(EffectField f)
        {
            yield return f;
            if (f.Pair >= 0) yield return EquipmentEffect.FieldAt(f.Pair);
        }

        private bool IsShown(EffectField f) => WithPair(f).Any(x => _current.Has(x) || _pinned.Contains(x.Offset));

        private void Refresh()
        {
            Rows.Clear();
            if (_current != null)
            {
                foreach (var f in EquipmentEffect.Fields.Where(IsShown))
                    Rows.Add(f.IsChoice ? (EffectValueRow)new EffectChoiceRow(_current, f) : new EffectNumberRow(_current, f));
                // the bonus of a race pair is added together with its race
                AddChoices = EquipmentEffect.Fields.Where(f => !IsShown(f) && !(f.Pair >= 0 && f.Kind == EffectKind.Number)).ToList();
            }
            else
                AddChoices = new List<EffectField>();
            SelectedAdd = null;

            var own = _item == null ? null : EquipmentEffect.Get(_item.Effect);
            ItemEffectText = _item == null ? "" : own == null ? "effect " + _item.Effect : own.Display;
            BuildNote();
            Notify("Current", "NameId", "AddChoices", "SelectedAdd", "ItemEffectText", "Note", "NoteIsWarning", "IsEditable", "CanUse");
            CommandManager.InvalidateRequerySuggested();
        }

        private void BuildNote()
        {
            NoteIsWarning = false;
            if (_current == null) { Note = ""; return; }
            if (_current.Id == 0) { Note = "No special effect. Pick an effect on the left and click 'Use on this item'."; return; }

            var others = _current.Items.Where(e => e != _item).ToList();
            var parts = new List<string>();
            if (others.Count > 0)
                parts.Add($"{others.Count} other item{(others.Count == 1 ? "" : "s")} ({string.Join(", ", others.Take(3))}{(others.Count > 3 ? ", ..." : "")})");
            if (_current.IsUsedByArts) parts.Add("some battle arts");
            if (_current.IsUsedByFormations) parts.Add("some formations");
            if (parts.Count == 0)
                Note = CanUse ? "Nothing else uses this effect." : "Only this item uses this effect, so you can edit it freely.";
            else
            {
                Note = "Also used by " + string.Join(" and ", parts) + ". Editing it below changes all of them. To change only this item, click 'Make own copy' first.";
                NoteIsWarning = true;
            }
        }
    }
}
