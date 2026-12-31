using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>The World map page: what lives where, with other or extra monsters.</summary>
    public class WorldMapViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private readonly HashSet<FieldMap> changed = new HashSet<FieldMap>();
        private FieldMap _map;
        private FieldArea _area;
        private FieldMonster _monster;
        private AddedMonster _selected;
        private SpotMonster _spotMonster;
        private int marker = -1;
        private LevelPackage level;
        private string _filter = "";
        private string loadedFrom;

        public WorldMapViewModel()
        {
            Add = new RelayCommand(p => AddMonster(), p => _monster != null && Spot.HasValue && _area != null && AddedMonsters.FreeId(_area) != 0);
            Remove = new RelayCommand(p => RemoveMonster(), p => _selected != null);
            Replace = new RelayCommand(p => ChangeSpot(_monster), p => _spotMonster != null && _monster != null && (_monster.Group != _spotMonster.Monster.Group || _monster.Model != _spotMonster.Monster.Model));
            PutBack = new RelayCommand(p => ChangeSpot(_spotMonster.Original), p => _spotMonster != null && _spotMonster.IsChanged);
            OpenEnemy = new RelayCommand(p => OpenEnemyGroup?.Invoke(_spotMonster != null ? _spotMonster.Monster.Group : _selected.Monster.Group), p => _spotMonster != null || _selected != null);
            RemoveAll = new RelayCommand(p => RemoveEverything(), p => Maps.Any(m => m.Areas.Any(a => a.ChangeCount > 0)));
            Save = new RelayCommand(p => SaveChanges(), p => changed.Count > 0);
        }

        public ICommand Add { get; }
        public ICommand Remove { get; }
        public ICommand Replace { get; }
        public ICommand PutBack { get; }
        public ICommand OpenEnemy { get; }
        /// <summary>Shows an enemy group on the Enemies page.</summary>
        internal static Action<int> OpenEnemyGroup;
        public ICommand RemoveAll { get; }
        public ICommand Save { get; }

        public List<FieldMap> Maps { get; private set; } = new List<FieldMap>();
        public List<FieldArea> Areas { get; private set; } = new List<FieldArea>();
        public List<FieldMonster> Monsters { get; private set; } = new List<FieldMonster>();
        public List<AddedMonster> Added => _area == null ? new List<AddedMonster>() : _area.Added.ToList();

        // ---- what the drawing shows ----
        /// <summary>Raised when the drawing has to be made again.</summary>
        public event Action DrawingChanged;
        public event Action AreaChanged;
        internal List<Spot> PathPoints => level == null ? new List<Spot>() : level.PathPoints;
        /// <summary>The game's own markers: id to place.</summary>
        internal Dictionary<int, Spot> Markers => level == null ? new Dictionary<int, Spot>() : level.Markers;
        internal Spot? Spot { get; private set; }
        internal int SelectedMarker => marker;
        internal MiniMap Picture { get; private set; }

        internal bool IsChanged(int id) => _area != null && _area.Spots.Any(s => s.MarkerId == id && s.IsChanged);
        internal bool IsRare(int id) => _area != null && _area.Spots.Where(s => s.MarkerId == id).Any() && _area.Spots.Where(s => s.MarkerId == id).All(s => s.IsSpecial);
        /// <summary>The names shown next to the mouse.</summary>
        internal List<int> LooksAt(int id) => _area == null ? new List<int>() : _area.Spots.Where(s => s.MarkerId == id).Select(s => s.Look).Where(l => l >= 0).Distinct().Take(5).ToList();

        internal string NamesAt(int id)
        {
            if (_area == null) return "";
            var names = _area.Spots.Where(s => s.MarkerId == id).Select(s => s.Monster.Name).Distinct().ToList();
            return names.Count == 0 ? "nothing" : string.Join(", ", names.Take(3)) + (names.Count > 3 ? $" and {names.Count - 3} more" : "");
        }

        // ---- which panel is shown ----
        public bool ShowGuide => marker < 0 && !Spot.HasValue && _selected == null;
        public bool ShowSpot => marker >= 0;
        public bool ShowAdd => Spot.HasValue;
        public bool ShowAdded => _selected != null;
        public List<SpotMonster> SpotMonsters => _area == null || marker < 0 ? new List<SpotMonster>() : _area.Spots.Where(s => s.MarkerId == marker).ToList();

        public SpotMonster SpotMonster
        {
            get { return _spotMonster; }
            set { if (value == null) return; _spotMonster = value; Notify("SpotMonster", "SpotWhen"); } // the list box sends null while it is refilled
        }
        public string SpotWhen => _spotMonster == null ? "" : "Appears: " + _spotMonster.When;

        internal void PickMarker(int id)
        {
            Clear();
            marker = id;
            _spotMonster = SpotMonsters.FirstOrDefault();
            Refresh();
        }

        internal void PickAdded(AddedMonster added)
        {
            Clear();
            _selected = added;
            Refresh();
        }

        internal void PickNothing()
        {
            Clear();
            Refresh();
        }

        private void Clear()
        {
            marker = -1;
            _spotMonster = null;
            _selected = null;
            Spot = null;
            Status = "";
        }

        private void ChangeSpot(FieldMonster monster)
        {
            var old = _spotMonster.Monster.Name;
            _spotMonster.Monster = monster;
            changed.Add(_map);
            Status = $"{old} is now {monster.Name}. Click 'Save to game' when you are done.";
            Refresh();
        }

        internal void Pick(Spot spot)
        {
            Clear();
            Spot = spot;
            Status = _area != null && _area.Added.Any(a => a.Place.DistanceTo(spot) < 1) ? "There is already an added monster on this point. Pick another one." : "";
            Refresh();
        }

        // ---- choices ----
        public FieldMap Map
        {
            get { return _map; }
            set
            {
                if (value == null || value == _map) return;
                _map = value;
                Areas = value.Areas.ToList();
                Notify("Map", "Areas");
                Area = Areas.FirstOrDefault();
            }
        }

        public FieldArea Area
        {
            get { return _area; }
            set
            {
                if (value == null || value == _area) return;
                _area = value;
                Clear();
                level = null;
                Picture = null;
                try
                {
                    level = AddedMonsters.OpenLevel(value);
                    Picture = MiniMaps.Open(value.Level);
                    if (!level.CanAdd) Status = "Monsters can't be added to this area: it has no monster markers or walking paths to build on.";
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is ArgumentException || e is IndexOutOfRangeException)
                {
                    Status = "This area could not be opened: " + e.Message;
                }
                Notify("Area");
                Refresh();
                AreaChanged?.Invoke();
            }
        }

        public string Filter
        {
            get { return _filter; }
            set { _filter = value ?? ""; FilterMonsters(); }
        }

        public FieldMonster Monster
        {
            get { return _monster; }
            set { if (value == null) return; _monster = value; Notify("Monster", "SeenOn", "AddText", "ReplaceText"); }
        }
        public string AddText => _monster == null ? "Add (choose a monster below first)" : "Add " + _monster.Name + " here";
        public string ReplaceText => _monster == null ? "Replace (choose a monster below first)" : "Replace with " + _monster.Name;
        public string SeenOn => _monster == null ? "No monster chosen yet" : $"Chosen: {_monster.Display}. In the game on: {_monster.SeenOn}";

        public AddedMonster Selected => _selected;
        public string SelectedText => _selected == null ? "" : _selected.Display;

        public int Chance { get; set; } = 100;
        public int Respawn { get; set; } = 600;
        public int Progress { get; set; }
        public string Status { get; private set; } = "";
        public string Unsaved => changed.Count == 0 ? "" : "Not saved yet: " + string.Join(", ", changed.Select(m => m.Name));

        private void AddMonster()
        {
            var place = Spot.Value;
            if (level == null || !level.CanAdd || _area.Added.Any(a => a.Place.DistanceTo(place) < 1)) return;
            _area.Added.Add(new AddedMonster { Monster = _monster, Id = AddedMonsters.FreeId(_area), Place = place, Chance = Chance, Respawn = Respawn, Progress = Progress });
            changed.Add(_map);
            Clear();
            Status = $"{_monster.Name} added (blue dot). Click 'Save to game' when you are done.";
            Refresh();
        }

        private void RemoveMonster()
        {
            _area.Added.Remove(_selected);
            changed.Add(_map);
            Clear();
            Status = "Removed. Click 'Save to game' when you are done.";
            Refresh();
        }

        private void RemoveEverything()
        {
            foreach (var map in Maps.Where(m => m.Areas.Any(a => a.ChangeCount > 0)))
            {
                map.Areas.ForEach(a => { a.Added.Clear(); a.Spots.ForEach(s => s.Monster = s.Original); });
                changed.Add(map);
            }
            Clear();
            Status = "All maps are back to normal here. Click 'Save to game' to put the original files back.";
            Refresh();
        }

        private void SaveChanges()
        {
            var done = new List<string>();
            try
            {
                foreach (var map in changed.ToList())
                {
                    AddedMonsters.Save(map);
                    changed.Remove(map);
                    done.Add(map.Name);
                }
                Status = $"Saved: {string.Join(", ", done)}. Restart the game to see the change.";
                GroupPlaces.Load(); // the Enemies page shows where each group is
            }
            catch (UnauthorizedAccessException)
            {
                Status = "Windows did not allow writing to the game folder. Close the editor, right-click it, choose 'Run as administrator' and try again.";
            }
            catch (IOException e)
            {
                Status = "Not saved. Close the game and try again. (" + e.Message + ")";
            }
            catch (InvalidDataException e)
            {
                Status = e.Message;
            }
            Refresh();
        }

        private void Refresh()
        {
            Maps = Maps.ToList(); // new lists, so that the boxes show the new "(changed)" texts
            Areas = _map == null ? new List<FieldArea>() : _map.Areas.ToList();
            Notify("Maps", "Map", "Areas", "Area");
            Notify("Added", "Status", "Unsaved", "ShowGuide", "ShowSpot", "ShowAdd", "ShowAdded", "SpotMonsters", "SpotMonster", "SpotWhen", "Selected", "SelectedText");
            DrawingChanged?.Invoke();
        }

        /// <summary>Called when the tab is shown. Reads the maps the first time and after the game folder has changed.</summary>
        public void Open()
        {
            if (Files.CookedPCPath == null || loadedFrom == Files.CookedPCPath) return;
            loadedFrom = Files.CookedPCPath;
            AddedMonsters.Load();
            changed.Clear();
            Maps = AddedMonsters.Maps;
            _map = null;
            _area = null;
            Notify("Maps");
            FilterMonsters();
            Map = Maps.FirstOrDefault();
            if (AddedMonsters.Problems.Count > 0) Status = "Could not read " + string.Join("; ", AddedMonsters.Problems);
            Refresh();
        }

        private void FilterMonsters()
        {
            var words = _filter.ToLower().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Monsters = AddedMonsters.Monsters.Where(m => words.All(m.SearchText.Contains)).ToList();
            Notify("Monsters", "Monster");
        }
    }
}
