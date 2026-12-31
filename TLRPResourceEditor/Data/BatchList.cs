using System.ComponentModel;

namespace TLRPResourceEditor.Data
{
    public class BatchList<T> : BindingList<T>
    {
        public BatchList()
        {
            base.AllowEdit = true;
            base.AllowNew = true;
            base.AllowRemove = true;
        }

        public void StartBatch()
        {
            base.RaiseListChangedEvents = false;
        }

        public void StopBatch()
        {
            base.RaiseListChangedEvents = true;
            ResetBindings();
        }
    }

}