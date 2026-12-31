using System.ComponentModel;
using System.Windows.Data;
using Commander;
using PropertyChanged;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    public class EnemyViewModel
    {
        private static readonly EnemyViewModel _instance = new EnemyViewModel();

        private string _equipFilterString;
        private string _monsterChangeFormationFilterString;

        private MonsterFormation selectedSubFormation { get; set; }

        /// <summary>The Drops and Drop rates pages.</summary>
        public DropEditorViewModel DropEditor { get; } = new DropEditorViewModel();

        /// <summary>The lists on the left: enemies and their groups.</summary>
        public EnemyBrowserViewModel Browser { get; } = new EnemyBrowserViewModel();
        /// <summary>The page "Change many".</summary>
        public EnemyBulkViewModel Bulk { get; }

        public Monster SelectedTypeChangeMonster { get; set; }
        public MonsterFormation SelectedMonsterFormation { get; set; }
        public MonsterFormation SelectedSubFormation { get; set; }

        public CollectionView MonsterChangeListView { get; set; }
        public int MonsterListSelection          { get; set; }
        public string MonsterChangeFormationFilterString { get { return _monsterChangeFormationFilterString; } set { _monsterChangeFormationFilterString = value; MonsterChangeListView.Refresh(); } }

        public Equipment SelectedEquipment { get; set; }
        public CollectionView EquipmentListView { get; set; }
        public string EquipmentFilterStringString { get { return _equipFilterString; } set { _equipFilterString = value;EquipmentListView.Refresh();} }

        public static EnemyViewModel Instance => _instance;

        private EnemyViewModel()
        {
            Files.enemyViewModel = this;

            Bulk = new EnemyBulkViewModel(Browser);
            Browser.Picked = f => SelectedMonsterFormation = f;
            Browser.Load();

            MonsterChangeListView = (CollectionView)new CollectionViewSource { Source = Monster.Monsters }.View;
            MonsterChangeListView.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
            MonsterChangeListView.Filter = MonsterChangeFormationFilter;

            EquipmentListView = (CollectionView)new CollectionViewSource{Source = Equipment.Equipments}.View;
            EquipmentListView.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
            EquipmentListView.Filter = EquipmentFilter;
        }

        private bool EquipmentFilter(object obj)
        {
            var equipment = obj as Equipment;
            if (_equipFilterString == null || equipment == null)
                return true;

            return equipment.NameString.ToLower().Contains(_equipFilterString.ToLower());
        }

        private bool MonsterChangeFormationFilter(object obj)
        {
            var monsterFormation = obj as Monster;
            if (_monsterChangeFormationFilterString == null || monsterFormation == null)
                return true;

            int id;
            var isId = int.TryParse(_monsterChangeFormationFilterString, out id);

            if (isId)
                return monsterFormation.Id == id;

            return monsterFormation.Name.ToLower().Contains(_monsterChangeFormationFilterString.ToLower());
        }

        [OnCommand("ChangeMonster")]
        private void ChangeMonsterType()
        {
            if (SelectedTypeChangeMonster == null || SelectedMonsterFormation == null)
                return;

            if (SelectedMonsterFormation.SubFormations.Count - 1 < MonsterListSelection || MonsterListSelection < 0)
                return;

            SelectedSubFormation.Monster = SelectedTypeChangeMonster;
            SelectedSubFormation.Name = SelectedTypeChangeMonster.Name;
            SelectedMonsterFormation.Name = SelectedMonsterFormation.SubFormations[0].Name;
            SelectedMonsterFormation.WriteNewMonsterList();
            Browser.Load(); // the group now belongs to another enemy too
        }

        [OnCommandCanExecute("ChangeMonster")]
        private bool CanChangeMonsterType()
        {
            if (SelectedTypeChangeMonster == null || SelectedMonsterFormation == null)
                return false;

            if (SelectedMonsterFormation.SubFormations.Count - 1 < MonsterListSelection || MonsterListSelection < 0)
                return false;

            if (SelectedSubFormation == null)
                return false;

            return true;
        }

        [OnCommand("ChangeEquipmentMain")]
        private void ChangeSelectedEquipment()
        {
            if (SelectedEquipment == null || SelectedSubFormation == null)
                return;

            SelectedSubFormation.Monster.Equipment1Id = SelectedEquipment.Id;
            SelectedSubFormation.Monster.EquipmentMain = $"[{SelectedEquipment.Id}] {SelectedEquipment.NameString}";
        }

        [OnCommandCanExecute("ChangeEquipmentMain")]
        private bool ChangeSelectedEquipmentCanExecute()
        {
            return SelectedEquipment != null && SelectedSubFormation != null;
        }

        [OnCommand("ChangeEquipmentOff")]
        private void ChangeSelectedEquipmentOff()
        {
            if (SelectedEquipment == null || SelectedSubFormation == null)
                return;

            SelectedSubFormation.Monster.Equipment2Id = SelectedEquipment.Id;
            SelectedSubFormation.Monster.EquipmentOff = $"[{SelectedEquipment.Id}] {SelectedEquipment.NameString}";
        }

        [OnCommandCanExecute("ChangeEquipmentOff")]
        private bool ChangeSelectedEquipmentOffCanExecute()
        {
            return SelectedEquipment != null && SelectedSubFormation != null;
        }

        [OnCommand("AddEnemyToFormation")]
        private void AddMonsterToFormation()
        {
            MonsterFormation monsterFormation = SelectedMonsterFormation.SubFormations[0];
            int offset = monsterFormation.Offset + SelectedMonsterFormation.SubFormations.Count * 48;
            MonsterFormation item = new MonsterFormation
            {
                Id = monsterFormation.Id + SelectedMonsterFormation.SubFormations.Count,
                Name = (string)monsterFormation.Name.Clone(),
                BRMin1 = monsterFormation.BRMin1,
                BRMax1 = monsterFormation.BRMax1,
                BR1PlayerBR = 0,
                BRMin2 = monsterFormation.BRMin2,
                BRMax2 = monsterFormation.BRMax2,
                BR2PlayerBR = monsterFormation.BR2PlayerBR,
                BRMin3 = monsterFormation.BRMin3,
                BRMax3 = monsterFormation.BRMax3,
                BR3PlayerBR = monsterFormation.BR3PlayerBR,
                BRMaxLevel = monsterFormation.BRMaxLevel,
                BRAddLevelMin = monsterFormation.BRAddLevelMin,
                BRAddLevelMax = monsterFormation.BRAddLevelMax,
                Monster = monsterFormation.Monster,
                FileName = Files.BattleFile,
                Offset = offset
            };

            SelectedMonsterFormation.SubFormations.Add(item);
            SelectedMonsterFormation.WriteNewMonsterList();
        }

        [OnCommandCanExecute("AddEnemyToFormation")]
        private bool CanAddEnemyToFormation()
        {
            return (SelectedMonsterFormation != null && SelectedMonsterFormation.SubFormations.Count < 5);
        }

        [OnCommand("RemoveEnemyFromFormation")]
        private void RemoveMonsterFromFormation()
        {
            if (SelectedMonsterFormation == null || SelectedMonsterFormation.SubFormations.Count == 1 || MonsterListSelection < 1)
                return;

            SelectedMonsterFormation.SubFormations.RemoveAt(MonsterListSelection);
            SelectedMonsterFormation.WriteNewMonsterList();
        }

        [OnCommandCanExecute("RemoveEnemyFromFormation")]
        private bool CanRemoveMonsterFromFormation()
        {
            return (SelectedMonsterFormation != null && SelectedMonsterFormation.SubFormations.Count > 1 && MonsterListSelection > 0);
        }
    }
}
