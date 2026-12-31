using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.ViewModels
{
    /// <summary>The Field Effects tab: length of Timeshift and of the Provoke / Charm / Terrify auras.</summary>
    class FieldEffectsViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(params string[] names)
        {
            foreach (var n in names)
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
        }

        private Dictionary<FieldEffects.Setting, double> values = new Dictionary<FieldEffects.Setting, double>();

        public FieldEffectsViewModel()
        {
            Save = new RelayCommand(p => Run(() => { FieldEffects.Write(values); Read(); }, "Saved to the game. Restart the game if it is running."), p => IsLoaded);
            Restore = new RelayCommand(p => Run(() => { FieldEffects.Restore(); Read(); }, "Original game files restored."), p => FieldEffects.HasBackup);
            Reload = new RelayCommand(p => Load());
            Load();
        }

        public ICommand Save { get; }
        public ICommand Restore { get; }
        public ICommand Reload { get; }

        public bool IsLoaded { get; private set; }
        public string Status { get; private set; }
        public bool IsError { get; private set; }

        public double Timeshift { get { return Get(FieldEffects.Timeshift); } set { values[FieldEffects.Timeshift] = value; } }
        public double Refill { get { return Get(FieldEffects.Refill); } set { values[FieldEffects.Refill] = value; } }
        public double Provoke { get { return Get(FieldEffects.Provoke); } set { values[FieldEffects.Provoke] = value; } }
        public double Charm { get { return Get(FieldEffects.Charm); } set { values[FieldEffects.Charm] = value; } }
        public double Terrify { get { return Get(FieldEffects.Terrify); } set { values[FieldEffects.Terrify] = value; } }

        private double Get(FieldEffects.Setting s)
        {
            double v;
            return Math.Round(values.TryGetValue(s, out v) ? v : s.Original, 1);
        }

        private void Load() => Run(Read, "Showing the lengths the game uses now.");

        private void Read()
        {
            values = FieldEffects.Read();
            IsLoaded = true;
        }

        private void Run(Action action, string success)
        {
            try
            {
                action();
                Status = success;
                IsError = false;
            }
            catch (UnauthorizedAccessException)
            {
                Fail("Windows did not allow changing the game's files. Close the editor, right-click it and choose 'Run as administrator'.");
            }
            catch (FileNotFoundException)
            {
                Fail("The game's script files were not found. Set the game folder on the My changes page, then click Reload.");
            }
            catch (Exception e)
            {
                Fail(e is IOException && !(e is InvalidDataException) ? "The game's files are in use. Close the game and try again. (" + e.Message + ")" : e.Message);
            }
            Notify("Timeshift", "Refill", "Provoke", "Charm", "Terrify", "IsLoaded", "Status", "IsError");
            CommandManager.InvalidateRequerySuggested();
        }

        private void Fail(string message)
        {
            Status = message;
            IsError = true;
        }
    }
}
