using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>The Drops and Drop rates pages of the Enemies tab.</summary>
    public class DropEditorViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private string _filter = "";
        private string _category;
        private DropSlot _slot;

        public DropEditorViewModel()
        {
            _category = Categories[0];
            UseItem = new RelayCommand(p => SelectedSlot.SetItem(SelectedItem), p => SelectedSlot != null && SelectedItem != null);
            EmptySlot = new RelayCommand(p => SelectedSlot.Clear(), p => SelectedSlot != null && SelectedSlot.HasItem);
            Multiply = new RelayCommand(p => DropRate.MultiplyAll(Factor), p => Factor > 0);
            ResetRates = new RelayCommand(p => DropRate.ResetAll());
            DropItem.Loaded += () => { SelectedItem = null; Notify("SelectedItem", "Rates"); Rebuild(); };
            Rebuild();
        }

        public ICommand UseItem { get; }
        public ICommand EmptySlot { get; }
        public ICommand Multiply { get; }
        public ICommand ResetRates { get; }

        public double Factor { get; set; } = 2;
        public List<DropRate> Rates => DropRate.Rows;

        public string[] Categories { get; } = { "All items", DropItem.Components, DropItem.Consumables, DropItem.Captured, DropItem.Weapons, DropItem.Accessories };
        public List<DropItem> Items { get; private set; } = new List<DropItem>();
        public DropItem SelectedItem { get; set; }

        public DropSlot SelectedSlot
        {
            get { return _slot; }
            set { _slot = value; Notify("SelectedSlot"); }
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

        private void Rebuild()
        {
            var words = _filter.ToLower().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            Items = DropItem.All.Where(i => _category == Categories[0] || i.Category == _category)
                .Where(i => { var t = i.Display.ToLower(); return words.All(t.Contains); })
                .OrderBy(i => i.Name, System.StringComparer.CurrentCultureIgnoreCase).ToList();
            Notify("Items");
        }
    }
}
