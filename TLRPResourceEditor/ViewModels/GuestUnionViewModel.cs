using System.Windows.Data;
using PropertyChanged;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    public class GuestUnionViewModel
    {
        private string _filter;

        public CollectionView PartySetView { get; set; }

        public PartySet SelectedPartySet { get; set; }
        public GuestUnion SelectedUnion { get; set; }
        public GuestSlot SelectedSlot { get; set; }

        /// <summary>Filters by label or character name.</summary>
        public string FilterString
        {
            get { return _filter; }
            set { _filter = value; PartySetView.Refresh(); }
        }

        public GuestUnionViewModel()
        {
            PartySetView = (CollectionView)new CollectionViewSource { Source = PartySet.PartySets }.View;
            PartySetView.Filter = Filter;
        }

        private bool Filter(object obj)
        {
            var set = obj as PartySet;
            if (string.IsNullOrEmpty(_filter) || set == null)
                return true;
            return set.DisplayName.ToLower().Contains(_filter.ToLower());
        }
    }
}
