using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>One page of the editor, as shown in the side menu and on the home page.</summary>
    public class NavPage : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private readonly Action<int> open;
        private bool isSelected;

        internal NavPage(int index, string icon, string title, string about, string saving, Action<int> open)
        {
            Index = index;
            Icon = icon;
            Title = title;
            About = about;
            Saving = saving;
            this.open = open;
            Open = new RelayCommand(p => open(index));
        }

        public int Index { get; }
        /// <summary>A character of the Windows symbol font.</summary>
        public string Icon { get; }
        public string Title { get; }
        public string About { get; }
        /// <summary>How changes on this page reach the game.</summary>
        public string Saving { get; }
        public ICommand Open { get; }

        public bool IsSelected
        {
            get { return isSelected; }
            set
            {
                if (value == isSelected) return;
                isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsSelected"));
                if (value) open(Index);
            }
        }
    }

    public class NavGroup
    {
        public string Title { get; internal set; }
        public List<NavPage> Pages { get; internal set; }
    }

    /// <summary>The window: side menu, page title and the Apply button.</summary>
    public class MainWindowViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        // Order of the pages in MainWindow.xaml
        private const int Home = 0, Enemies = 1, Characters = 2, Guests = 3, Equipment = 4, Focus = 5, Arts = 6, Formations = 7, Statuses = 8, Field = 9, Save = 10, World = 11, Changes = 12;
        private const string WithApply = "Needs 'Apply to game'", Direct = "Has its own save button";

        private static readonly MainWindowViewModel instance = new MainWindowViewModel();
        public static MainWindowViewModel Instance => instance;

        private int currentControlIndex;
        private bool waiting;

        private MainWindowViewModel()
        {
            Start = new StartViewModel();
            Action<int> open = i => CurrentControlIndex = i;
            HomePage = new NavPage(Home, "\uE80F", "Home", "Pick what you want to change.", "", open);
            ChangesPage = new NavPage(Changes, "\uE70F", "My changes", "Everything you changed, sharing it as a mod file, and general settings.", WithApply, open);
            Groups = new List<NavGroup>
            {
                new NavGroup { Title = "WORLD", Pages = new List<NavPage>
                {
                    new NavPage(World, "\uE707", "World map", "See which monsters live where, swap them, or add new ones by clicking on the map.", Direct, open),
                    new NavPage(Field, "\uE916", "Field effects", "How long Timeshift, Charm, Terrify and Provoke last while you walk around.", Direct, open),
                } },
                new NavGroup { Title = "ENEMIES", Pages = new List<NavPage>
                {
                    new NavPage(Enemies, "\uEBE8", "Enemies and drops", "Battle rank, stats and items of every enemy group, and the drop rates.", WithApply, open),
                } },
                new NavGroup { Title = "YOUR PARTY", Pages = new List<NavPage>
                {
                    new NavPage(Characters, "\uE716", "Characters", "Starting battle rank, stats, class and arts of every character.", WithApply, open),
                    new NavPage(Guests, "\uE8FA", "Guest unions", "Battle rank and stats of the unions that join you in story battles.", WithApply, open),
                    new NavPage(Focus, "\uE9E9", "Equipment focus", "When characters ask for better equipment, and what they ask for.", WithApply, open),
                    new NavPage(Formations, "\uE8A9", "Formations", "Bonuses, positions and requirements of every formation.", WithApply, open),
                } },
                new NavGroup { Title = "BATTLE", Pages = new List<NavPage>
                {
                    new NavPage(Equipment, "\uEA18", "Weapons and items", "Stats, prices and special effects of weapons and accessories.", WithApply, open),
                    new NavPage(Arts, "\uE945", "Arts", "Cost, power, chances and effects of combat, mystic, item and unique arts.", WithApply, open),
                    new NavPage(Statuses, "\uEB51", "Battle statuses", "How many turns ailments and boosts last in battle.", WithApply, open),
                } },
                new NavGroup { Title = "TOOLS", Pages = new List<NavPage>
                {
                    new NavPage(Save, "\uE74E", "Save game editor", "Change an existing save instead of the game itself.", Direct, open),
                } },
            };
            AllPages = new[] { HomePage }.Concat(Groups.SelectMany(g => g.Pages)).Concat(new[] { ChangesPage }).ToList();
            HomePage.IsSelected = true;
            Changesets.Instance.ListChanged += (s, e) => { waiting = true; Notify("ApplyText", "ApplyNote", "IsWaiting"); };
            WorldMapViewModel.OpenEnemyGroup = ShowEnemyGroup;
        }

        public StartViewModel Start { get; }
        public NavPage HomePage { get; }
        public NavPage ChangesPage { get; }
        public List<NavGroup> Groups { get; }
        public List<NavPage> AllPages { get; }
        public List<NavPage> Cards => AllPages.Where(p => p != HomePage).ToList();
        public NavPage Page => AllPages.First(p => p.Index == currentControlIndex);

        public int CurrentControlIndex
        {
            get { return currentControlIndex; }
            set
            {
                if (value < 0) return;
                currentControlIndex = value;
                foreach (var p in AllPages) p.IsSelected = p.Index == value;
                Notify("CurrentControlIndex", "Page");
            }
        }

        // ---- Apply button ----
        /// <summary>True while there are changes the game does not have yet.</summary>
        public bool IsWaiting => waiting;
        public string ApplyText
        {
            get
            {
                var n = Changesets.Instance.TableChangeCount;
                return n == 0 ? "No changes yet" : $"{n} change{(n == 1 ? "" : "s")}";
            }
        }
        public string ApplyNote => waiting ? "Not in the game yet" : "The game has all of them";

        internal void MarkApplied()
        {
            waiting = false;
            Notify("ApplyText", "ApplyNote", "IsWaiting");
        }

        private void ShowEnemyGroup(int group)
        {
            var formation = MonsterFormation.MonsterFormations.FirstOrDefault(f => f.Id == group);
            if (formation == null) return;
            EnemyViewModel.Instance.Browser.Show(formation);
            CurrentControlIndex = Enemies;
        }
    }
}
