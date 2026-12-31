using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>The Formations tab.</summary>
    public class FormationsViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private const string Every = "All formations";
        private string _filter = "", _category = Every;
        private BattleFormation _selected;
        private List<BattleFormation> _loadedFrom;
        private int picked = -1;

        public FormationsViewModel()
        {
            Reset = new RelayCommand(p => _selected.Reset(), p => _selected != null && _selected.IsModified);
            ResetShape = new RelayCommand(p => { _selected.Shape.Reset(); picked = -1; UpdateSquares(); }, p => _selected != null && _selected.Shape.IsModified);
            RemovePenalties = new RelayCommand(p => Many(f => f.RemovePenalties(), "Penalties removed from"), p => Targets().Any());
            RemoveRequirements = new RelayCommand(p => Many(f => f.RemoveRequirements(), "Trait requirements removed from"), p => Targets().Any());
            Unlock = new RelayCommand(p => Many(f => f.NoNeedToFind = true, "No longer need to be found:"), p => Targets().Any());
            ResetMany = new RelayCommand(p => Many(f => f.Reset(), "Reset:"), p => Targets().Any(f => f.IsModified));
            Squares = Enumerable.Range(0, FormationShape.Size * FormationShape.Size).Select(i => new FormationSquare(this, i)).ToList();
            Ranks = Enumerable.Range(0, 5).Select(i => new FormationRank(this, i)).ToList();
            Refresh();
        }

        public ICommand Reset { get; }
        public ICommand ResetShape { get; }
        public ICommand RemovePenalties { get; }
        public ICommand RemoveRequirements { get; }
        public ICommand Unlock { get; }
        public ICommand ResetMany { get; }

        public string[] Categories { get; } = new[] { Every }.Concat(BattleFormation.CategoryNames).ToArray();
        public List<BattleFormation> Formations { get; private set; } = new List<BattleFormation>();
        public List<KeyValuePair<int, string>> Effects { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<FormationSquare> Squares { get; }
        public List<FormationRank> Ranks { get; }

        public BattleFormation Selected
        {
            get { return _selected; }
            set
            {
                if (value == null) return;
                _selected = value;
                picked = -1;
                Result = "";
                UpdateSquares();
                Notify("Selected", "Result", "SharedNote");
            }
        }

        public string SharedNote
        {
            get
            {
                if (_selected == null) return "";
                var others = _selected.Shape.Users.Where(u => u != _selected).ToList();
                return others.Count == 0 ? "" : $"Shared with {others.Count} other level{(others.Count == 1 ? "" : "s")}: {string.Join(", ", others.Take(3).Select(u => u.Name))}{(others.Count > 3 ? ", ..." : "")}";
            }
        }

        public string Filter
        {
            get { return _filter; }
            set { _filter = value ?? ""; Rebuild(); }
        }

        public string Category
        {
            get { return _category; }
            set { if (value == null) return; _category = value; Rebuild(); }
        }

        // ---- positions: click a member, then the square to move it to ----
        internal int MemberAt(int square) => _selected == null ? -1 : _selected.Shape.MemberAt(square / FormationShape.Size, square % FormationShape.Size);
        internal bool IsPicked(int square) => picked >= 0 && MemberAt(square) == picked;

        internal void Click(int square)
        {
            if (_selected == null) return;
            var member = MemberAt(square);
            if (picked < 0) picked = member;
            else
            {
                if (member != picked) _selected.Shape.Move(picked, square / FormationShape.Size, square % FormationShape.Size);
                picked = -1;
            }
            UpdateSquares();
        }

        private void UpdateSquares()
        {
            Squares.ForEach(s => s.NotifyAll());
            Ranks.ForEach(r => r.NotifyAll());
        }

        // ---- change several at once ----
        public string[] Scopes { get; } = { "this formation only", "all levels and upgrades of this formation", "every formation in the list on the left" };
        public int ScopeIndex { get; set; }
        public string Result { get; private set; } = "";

        private IEnumerable<BattleFormation> Targets()
        {
            if (ScopeIndex == 2) return Formations;
            if (_selected == null) return Enumerable.Empty<BattleFormation>();
            return ScopeIndex == 1 && _selected.IsPlayer ? BattleFormation.All.Where(f => f.IsPlayer && f.Family == _selected.Family) : new[] { _selected };
        }

        private void Many(Action<BattleFormation> action, string text)
        {
            var list = Targets().ToList();
            list.ForEach(action);
            Result = $"{text} {list.Count} formation{(list.Count == 1 ? "" : "s")}.";
            Notify("Result");
        }

        /// <summary>Called when the tab is shown: the data is read again after a mod or language change.</summary>
        public void Refresh()
        {
            if (_loadedFrom == BattleFormation.All) return;
            _loadedFrom = BattleFormation.All;
            var id = _selected?.Id;
            _selected = null;
            Notify("Selected");
            Effects = new[] { new KeyValuePair<int, string>(-1, "None") }
                .Concat(EquipmentEffect.All.Where(e => !e.IsBlank || BattleFormation.All.Any(f => f.Effect == e.Id)).Select(e => new KeyValuePair<int, string>(e.Id, e.Display))).ToList();
            Notify("Effects");
            Rebuild();
            Selected = BattleFormation.All.FirstOrDefault(f => f.Id == id);
            UpdateSquares();
        }

        private void Rebuild()
        {
            var words = _filter.ToLower().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Formations = BattleFormation.All.Where(f => _category == Every || f.CategoryName == _category)
                .Where(f => { var t = f.Display.ToLower(); return words.All(t.Contains); }).ToList();
            Notify("Formations", "Selected");
        }
    }

    /// <summary>One square of the 5x5 position grid.</summary>
    public class FormationSquare : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private readonly FormationsViewModel owner;
        private readonly int index;

        internal FormationSquare(FormationsViewModel owner, int index)
        {
            this.owner = owner;
            this.index = index;
            Click = new RelayCommand(p => owner.Click(index));
        }

        public ICommand Click { get; }
        public string Text { get { var m = owner.MemberAt(index); return m < 0 ? "" : (m + 1).ToString(); } }
        public bool IsPicked => owner.IsPicked(index);
        internal void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    /// <summary>Front or back rank of one member.</summary>
    public class FormationRank : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private readonly FormationsViewModel owner;
        private readonly int index;

        internal FormationRank(FormationsViewModel owner, int index) { this.owner = owner; this.index = index; }

        public string Text => (index + 1).ToString();
        public bool IsFront
        {
            get { return owner.Selected != null && owner.Selected.Shape.IsFront(index); }
            set { if (owner.Selected != null) owner.Selected.Shape.SetFront(index, value); }
        }
        internal void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
