using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace TLRPResourceEditor.Data
{
    public class BatchObservableCollection<T> : ObservableCollection<T>
    {
        private bool _inBatchUpdate;

        public void StartBatch()
        {
            _inBatchUpdate = true;
        }

        public new void Add(T item)
        {
            if (_inBatchUpdate)
            {
                base.Items.Add(item);
            }
            else
            {
                base.Add(item);
            }
        }

        public new void Clear()
        {
            if (_inBatchUpdate)
            {
                base.Items.Clear();
            }
            else
            {
                base.Clear();
            }
        }

        protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
        {
            if (!_inBatchUpdate)
            {
                base.OnCollectionChanged(e);
            }
        }

        protected override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            if (!_inBatchUpdate)
            {
                base.OnPropertyChanged(e);
            }
        }

        public void StopBatch()
        {
            _inBatchUpdate = false;
            OnPropertyChanged(new PropertyChangedEventArgs("Count"));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }
}
