using System.Windows.Data;
using PropertyChanged;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    public class StatusEffectsViewModel
    {
        private bool _onlyWithDuration = true;

        public CollectionView UnionView { get; set; }
        public CollectionView UnitView { get; set; }

        /// <summary>Hide rows whose duration is 0 (no fixed length) to keep the lists short.</summary>
        public bool OnlyWithDuration
        {
            get { return _onlyWithDuration; }
            set { _onlyWithDuration = value; UnionView.Refresh(); UnitView.Refresh(); }
        }

        public StatusEffectsViewModel()
        {
            UnionView = (CollectionView)new CollectionViewSource { Source = StatusEffect.UnionStatuses }.View;
            UnitView = (CollectionView)new CollectionViewSource { Source = StatusEffect.UnitStatuses }.View;
            UnionView.Filter = Filter;
            UnitView.Filter = Filter;
        }

        private bool Filter(object obj)
        {
            var s = obj as StatusEffect;
            return s != null && (!_onlyWithDuration || s.HasDuration);
        }
    }
}
