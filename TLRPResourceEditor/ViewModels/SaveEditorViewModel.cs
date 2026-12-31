using System;
using System.IO;
using System.Windows.Data;
using System.Windows.Forms;
using Commander;
using PropertyChanged;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    public class SaveEditorViewModel
    {
        private string _filter;

        public SaveGame Save { get; set; }
        public SaveUnit SelectedUnit { get; set; }
        public CollectionView UnitView { get; set; }
        public string Status { get; set; } = "Open a save file to begin. The game must not be running while you save.";
        public bool HasSave => Save != null;

        public string FilterString
        {
            get { return _filter; }
            set { _filter = value; UnitView?.Refresh(); }
        }

        /// <summary>Default save folder of the PC version: Documents\My Games\The Last Remnant\RushGame\Save.</summary>
        private static string DefaultSaveFolder()
        {
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "The Last Remnant", "RushGame", "Save"),
                Path.Combine(Environment.GetEnvironmentVariable("OneDrive") ?? "", "Documents", "My Games", "The Last Remnant", "RushGame", "Save"),
            };
            foreach (var c in candidates)
                if (Directory.Exists(c))
                    return c;
            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        [OnCommand("OpenSave")]
        private void OpenSave()
        {
            string path;
            using (var dialog = new OpenFileDialog
            {
                Title = "Open The Last Remnant save",
                Filter = "TLR saves|savegame*|All files|*.*",
                InitialDirectory = DefaultSaveFolder(),
                CheckFileExists = true,
            })
            {
                if (dialog.ShowDialog() != DialogResult.OK)
                    return;
                path = dialog.FileName;
            }

            try
            {
                Save = SaveGame.Load(path);
                UnitView = (CollectionView)new CollectionViewSource { Source = Save.Units }.View;
                UnitView.Filter = Filter;
                SelectedUnit = null;
                Status = $"Loaded {Path.GetFileName(path)}: {Save.Units.Count} characters." +
                         (Save.ChecksumWasValid ? "" : "  Warning: its checksum did not match; it will be fixed on save.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open the save:\n\n" + ex.Message);
            }
        }

        [OnCommand("WriteSave")]
        private void WriteSave()
        {
            if (Save == null)
                return;
            try
            {
                var backup = Save.Save();
                Status = $"Saved {Path.GetFileName(Save.FilePath)}. Previous version kept as {Path.GetFileName(backup)}.";
                MessageBox.Show(Status);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not write the save (is the game still running?):\n\n" + ex.Message);
            }
        }

        [OnCommand("ResetMainWeapon")]
        private void ResetMainWeapon()
        {
            SelectedUnit?.MainWeapon?.ResetToItemStats();
        }

        [OnCommand("ResetOffWeapon")]
        private void ResetOffWeapon()
        {
            SelectedUnit?.OffWeapon?.ResetToItemStats();
        }

        private bool Filter(object obj)
        {
            var unit = obj as SaveUnit;
            if (string.IsNullOrEmpty(_filter) || unit == null)
                return true;
            return unit.DisplayName.ToLower().Contains(_filter.ToLower());
        }
    }
}
