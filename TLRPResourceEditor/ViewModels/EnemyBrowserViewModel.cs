using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>One group in the list of groups of an enemy, in words.</summary>
    public class GroupRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private readonly string kind;
        private List<INotifyPropertyChanged> watched = new List<INotifyPropertyChanged>();

        internal GroupRow(MonsterFormation group, string kind)
        {
            Group = group;
            this.kind = kind;
            Watch();
            group.SubFormations.CollectionChanged += UnitsChanged;
        }

        public MonsterFormation Group { get; }
        public string Number => $"[{Group.Id}]";

        /// <summary>"2 units" or, if others are with them, "1 Vile Lizard, 2 Landworm".</summary>
        public string Who
        {
            get
            {
                var names = Group.SubFormations.Where(u => u.Monster != null).GroupBy(u => u.Monster.Name).ToList();
                if (names.Count == 1 && names[0].Key == kind) return names[0].Count() == 1 ? "1 unit" : names[0].Count() + " units";
                return string.Join(", ", names.OrderByDescending(n => n.Key == kind).Select(n => n.Count() + " " + n.Key));
            }
        }

        public string Rank
        {
            get
            {
                int low = int.MaxValue, high = 0;
                foreach (var u in Group.SubFormations)
                {
                    var values = new List<int> { u.BRMin1, u.BRMax1 };
                    if (!u.LinkedBR && u.BR2PlayerBR > 0) values.AddRange(new[] { u.BRMin2, u.BRMax2 });
                    if (!u.LinkedBR && u.BR3PlayerBR > u.BR2PlayerBR) values.AddRange(new[] { u.BRMin3, u.BRMax3 });
                    low = Math.Min(low, values.Min());
                    high = Math.Max(high, values.Max());
                }
                return high == 0 ? "" : low == high ? "BR " + low : $"BR {low}\u2013{high}";
            }
        }

        public string Where => GroupPlaces.Of(Group.Id);
        public string Title => $"{Number}  {Who}, {Rank}";
        public bool IsModified => Group.IsModified;
        public string Hint => $"{Title}\n{Where}";
        public override string ToString() => Title;

        private void Watch()
        {
            foreach (var w in watched) w.PropertyChanged -= UnitChanged;
            watched = Group.SubFormations.Cast<object>().Concat(Group.SubFormations.Select(u => (object)u.Monster)).OfType<INotifyPropertyChanged>().Distinct().ToList();
            foreach (var w in watched) w.PropertyChanged += UnitChanged;
        }

        internal void Close()
        {
            foreach (var w in watched) w.PropertyChanged -= UnitChanged;
            Group.SubFormations.CollectionChanged -= UnitsChanged;
        }

        private void UnitsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            Watch();
            Refresh();
        }

        private void UnitChanged(object sender, PropertyChangedEventArgs e) => Refresh();

        internal void Refresh()
        {
            foreach (var n in new[] { "Who", "Rank", "Title", "Where", "Hint", "IsModified" }) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }
    }

    /// <summary>The left side of the Enemies page: first the enemy, then one of the groups it appears in.</summary>
    public class EnemyBrowserViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private List<EnemyKind> all = new List<EnemyKind>();
        private EnemyKind _kind;
        private GroupRow _group;
        private string _filter = "";

        /// <summary>Called with the group to edit.</summary>
        internal Action<MonsterFormation> Picked;
        /// <summary>Raised when another enemy, group or list is shown.</summary>
        internal event Action Changed;

        public EnemyBrowserViewModel()
        {
            GroupPlaces.Changed += Load;
        }

        public List<EnemyKind> Kinds { get; private set; } = new List<EnemyKind>();
        public List<GroupRow> Groups { get; private set; } = new List<GroupRow>();

        /// <summary>Part of a name or of a place, or the number of a group.</summary>
        public string Filter
        {
            get { return _filter; }
            set
            {
                if (_filter == (value ?? "")) return;
                _filter = value ?? "";
                Find();
                Notify("Filter");
                Changed?.Invoke();
            }
        }

        private void Find()
        {
            int id;
            var words = _filter.ToLower().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var isNumber = int.TryParse(_filter.Trim(' ', '[', ']'), out id);
            Kinds = isNumber ? all.Where(k => k.Groups.Any(g => g.Id == id / 5 * 5)).ToList() : all.Where(k => words.All(k.SearchText.Contains)).ToList();
            Notify("Kinds", "Kind");
            if (isNumber && Kinds.Count > 0) Pick(Kinds[0], id / 5 * 5);
        }

        public EnemyKind Kind
        {
            get { return _kind; }
            set
            {
                if (value == null || value == _kind) return; // the list sends null while it is filled again
                Pick(value, -1);
            }
        }

        public GroupRow Group
        {
            get { return _group; }
            set
            {
                if (value == null || value == _group) return;
                _group = value;
                Notify("Group", "GroupTitle");
                Picked?.Invoke(value.Group);
                Changed?.Invoke();
            }
        }

        public string GroupsTitle => _kind == null ? "" : _kind.Groups.Count == 1 ? "Its only group" : $"Its {_kind.Groups.Count} groups";
        public string GroupTitle => _group == null ? "(pick an enemy on the left)" : $"Group {_group.Number}   {_group.Where}";

        private void Pick(EnemyKind kind, int id)
        {
            foreach (var g in Groups) g.Close();
            _kind = kind;
            Groups = kind.Groups.Select(g => new GroupRow(g, kind.Name)).ToList();
            _group = null;
            Notify("Kind", "Groups", "GroupsTitle");
            Group = Groups.FirstOrDefault(g => g.Group.Id == id) ?? Groups[0];
        }

        /// <summary>Shows a group, whatever was searched for before.</summary>
        internal void Show(MonsterFormation group)
        {
            if (group == null || group.SubFormations.Count == 0) return;
            _filter = "";
            Kinds = all;
            Notify("Filter", "Kinds");
            var kind = all.FirstOrDefault(k => k.Name == group.SubFormations[0].Monster.Name && k.Groups.Contains(group));
            if (kind != null) Pick(kind, group.Id);
        }

        /// <summary>Reads the lists again (start, language, mod loaded, units swapped) and stays at the same group.</summary>
        internal void Load()
        {
            var name = _kind?.Name;
            var id = _group?.Group.Id ?? -1;
            all = EnemyKind.All();
            if (all.Count == 0) return;
            Find();
            var kind = all.FirstOrDefault(k => k.Name == name && k.Groups.Any(g => g.Id == id)) ?? all.FirstOrDefault(k => k.Groups.Any(g => g.Id == id)) ?? all[0];
            Pick(kind, id);
        }

        internal void Refresh()
        {
            foreach (var g in Groups) g.Refresh();
        }
    }
}
