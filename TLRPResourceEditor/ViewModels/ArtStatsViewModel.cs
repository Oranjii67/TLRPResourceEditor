using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>The Arts tab: stats of combat, mystic, item, weapon, unique and monster arts.</summary>
    public class ArtStatsViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private const string AllArts = "All arts";
        private string _filter = "", _category = AllArts;
        private BattleArt _selected;
        private List<BattleArt> _loadedFrom;

        public ArtStatsViewModel()
        {
            Reset = new RelayCommand(p => _selected.Reset(), p => _selected != null && _selected.IsModified);
            Scale = new RelayCommand(p => ScaleMany(), p => ScaleStat != null && Factor >= 0 && Targets().Any());
            ResetMany = new RelayCommand(p => { var n = Targets().Where(a => a.IsModified).ToList(); n.ForEach(a => a.Reset()); Result = $"{n.Count} arts reset."; Notify("Result"); }, p => Targets().Any(a => a.IsModified));
            Refresh();
        }

        public ICommand Reset { get; }
        public ICommand Scale { get; }
        public ICommand ResetMany { get; }

        public string[] Categories { get; } = new[] { AllArts }.Concat(BattleArt.CategoryNames).ToArray();
        public List<BattleArt> Arts { get; private set; } = new List<BattleArt>();

        public List<KeyValuePair<int, string>> DamageTypes { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<KeyValuePair<int, string>> Effects { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<KeyValuePair<int, string>> Inflicted { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<KeyValuePair<int, string>> Removed { get; private set; } = new List<KeyValuePair<int, string>>();
        public List<KeyValuePair<int, string>> Items { get; private set; } = new List<KeyValuePair<int, string>>();

        public BattleArt Selected
        {
            get { return _selected; }
            set { if (value == null) return; _selected = value; Result = ""; Notify("Selected", "Result"); }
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

        // ---- change many arts at once ----
        public ArtStat[] ScaleStats => BattleArt.Scalable;
        public ArtStat ScaleStat { get; set; } = BattleArt.SPower;
        public double Factor { get; set; } = 1.5;
        public string[] Scopes { get; } = { "all tiers and versions of this art", "every art in the list on the left" };
        public int ScopeIndex { get; set; }
        public string Result { get; private set; } = "";

        private IEnumerable<BattleArt> Targets()
        {
            if (ScopeIndex == 1) return Arts;
            return _selected == null ? Enumerable.Empty<BattleArt>() : BattleArt.All.Where(_selected.IsSameArt);
        }

        private void ScaleMany()
        {
            var changed = 0;
            foreach (var art in Targets().ToList())
            {
                var before = art.Get(ScaleStat);
                art.Set(ScaleStat, (int)Math.Min(ScaleStat.Max, Math.Round(before * Factor, MidpointRounding.AwayFromZero)));
                if (art.Get(ScaleStat) != before) changed++;
            }
            Result = $"{ScaleStat.Name} changed for {changed} art{(changed == 1 ? "" : "s")}.";
            Notify("Result");
        }

        /// <summary>Called when the tab is shown: the data is read again after a mod or language change.</summary>
        public void Refresh()
        {
            if (_loadedFrom == BattleArt.All) return;
            _loadedFrom = BattleArt.All;
            var id = _selected?.Id;
            _selected = null;
            Notify("Selected");

            DamageTypes = new[] { new KeyValuePair<int, string>(-1, "Same as the weapon") }
                .Concat(Enumerable.Range(0, 16).Select(i => new KeyValuePair<int, string>(i, EffectEditorViewModel.DamageTypeText(i)))).ToList();
            Effects = new[] { new KeyValuePair<int, string>(-1, "None") }
                .Concat(EquipmentEffect.All.Where(e => e.Id == 0 || !e.IsBlank).Select(e => new KeyValuePair<int, string>(e.Id, e.Display))).ToList();
            Inflicted = StatusChoices(BattleArt.SInflicts, 51);
            Removed = StatusChoices(BattleArt.SRemoves, 41);
            Items = new[] { new KeyValuePair<int, string>(-1, "None") }
                .Concat(DropItem.All.Where(i => i.Category == DropItem.Consumables).Select(i => new KeyValuePair<int, string>(i.Key & 0xFFFF, i.Name))).ToList();
            Notify("DamageTypes", "Effects", "Inflicted", "Removed", "Items");
            Rebuild();
            Selected = BattleArt.All.FirstOrDefault(a => a.Id == id);
        }

        /// <summary>Rows 0-36 are single statuses, the ones after that combine several and are named after an art that uses them.</summary>
        private static List<KeyValuePair<int, string>> StatusChoices(ArtStat stat, int count)
        {
            var list = new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(-1, "None") };
            for (var i = 0; i < count; i++)
            {
                var user = i < 37 ? null : BattleArt.All.FirstOrDefault(a => a.Get(stat) == i);
                list.Add(new KeyValuePair<int, string>(i, i < 37 ? InflictedStatus.Name(i) : user == null ? "Combined set " + i : $"Combined, as in {user.Name}"));
            }
            return list;
        }

        private void Rebuild()
        {
            var words = _filter.ToLower().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var category = Array.IndexOf(BattleArt.CategoryNames, _category);
            Arts = BattleArt.All.Where(a => category < 0 || a.Category == category)
                .Where(a => { var t = a.Display.ToLower(); return words.All(t.Contains); })
                .OrderBy(a => a.Category == 0).ToList(); // the 222 entries called "Attack" go last
            Notify("Arts", "Selected");
        }
    }
}
