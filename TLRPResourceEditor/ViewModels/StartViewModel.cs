using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Data;
using System.Windows.Forms;
using Commander;
using Microsoft.Win32;
using Ookii.Dialogs.Wpf;
using PropertyChanged;
using TLRPResourceEditor.Data;
using TLRPResourceEditor.Models;
using TLRPResourceEditor.Properties;
using Vestris.ResourceLib;

namespace TLRPResourceEditor.ViewModels
{
    [ImplementPropertyChanged]
    public class StartViewModel
    {
        // The selected language
        public List<Language> LanguageList { get; set; } = Enum.GetValues(typeof(Language)).Cast<Language>().ToList();
        private Language _selectedLanguage = Language.English;
        public Language SelectedLanguage
        {
            get { return _selectedLanguage; }
            set { _selectedLanguage = value; Files.Language = value; }
        }

        public string CookedPcPath { get; set; } = Files.CookedPCPath;

        public Changesets Changes => Changesets.Instance;

        public CollectionView ChangesListView { get; set; }

        /// <summary>One line telling the user what the change list currently contains / where it came from.</summary>
        public string ModStatus { get; set; } = ModFiles.StartupStatus;

        public StartViewModel()
        {
            ChangesListView = (CollectionView)new CollectionViewSource
            {
                Source = Changes
            }.View;
        }

        private static string AskFile(bool save, string title, string filter, string defaultExt)
        {
            System.Windows.Forms.FileDialog dialog = save
                ? (System.Windows.Forms.FileDialog)new System.Windows.Forms.SaveFileDialog { OverwritePrompt = true }
                : new System.Windows.Forms.OpenFileDialog { CheckFileExists = true };
            using (dialog)
            {
                dialog.Title = title;
                dialog.Filter = filter;
                dialog.DefaultExt = defaultExt;
                dialog.AddExtension = true;
                dialog.RestoreDirectory = true;
                return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
            }
        }

        /// <summary>Reload every tab so it shows the current change list.</summary>
        private static void RefreshData() => Files.Language = Files.Language;

        [OnCommand("SaveModFile")]
        private void SaveModFile()
        {
            var path = AskFile(true, "Save mod file", ModFiles.ModFileFilter, "tlrmod");
            if (path == null) return;
            try
            {
                ModFiles.SaveModFile(path);
                ModStatus = $"Saved {Changes.TableChangeCount} changes to {path}.";
            }
            catch (Exception ex) { MessageBox.Show("Could not save the mod file:\n\n" + ex.Message); }
        }

        [OnCommand("LoadModFile")]
        private void LoadModFile()
        {
            var path = AskFile(false, "Load mod file", "TLR mod or winmm.dll (*.tlrmod, winmm.dll)|*.tlrmod;winmm.dll;winmm.dll.backup*|All files|*.*", "tlrmod");
            if (path == null) return;

            var merge = false;
            if (Changes.TableChangeCount > 0)
            {
                var answer = MessageBox.Show(
                    $"You already have {Changes.TableChangeCount} changes.\n\nYes = add the mod on top of them (merge; the loaded mod wins where both change the same value)\nNo = replace them with the mod\nCancel = do nothing",
                    "Load mod file", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                merge = answer == DialogResult.Yes;
            }
            try
            {
                var isDll = Path.GetFileName(path).StartsWith("winmm.dll", StringComparison.OrdinalIgnoreCase)
                            || Path.GetExtension(path).Equals(".dll", StringComparison.OrdinalIgnoreCase);
                if (!(isDll ? ModFiles.LoadFromDll(path, merge) : ModFiles.LoadModFile(path, merge)))
                {
                    MessageBox.Show("This is not a valid TLR mod file or editor-made winmm.dll.");
                    return;
                }
                RefreshData();
                ModStatus = $"{(merge ? "Merged" : "Loaded")} {Path.GetFileName(path)}: now {Changes.TableChangeCount} changes. Click 'Apply to game' to use them in the game.";
            }
            catch (Exception ex) { MessageBox.Show("Could not load the mod file:\n\n" + ex.Message); }
        }

        [OnCommand("ExportCsv")]
        private void ExportCsv()
        {
            var path = AskFile(true, "Export changes as CSV", "CSV (*.csv)|*.csv", "csv");
            if (path == null) return;
            try
            {
                ModFiles.ExportCsv(path);
                ModStatus = $"Wrote a readable list of {Changes.TableChangeCount} changes to {path}.";
            }
            catch (Exception ex) { MessageBox.Show("Could not write the CSV:\n\n" + ex.Message); }
        }

        [OnCommand("ClearAllChanges")]
        private void ClearAllChanges()
        {
            if (MessageBox.Show("Remove all changes from the editor?\n\nThe game is not affected until you click 'Apply to game' (which would then install an empty mod).",
                    "Clear all changes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            Changes.ClearAll();
            RefreshData();
            ModStatus = "All changes cleared. The editor now shows the original game data.";
        }

        [OnCommand("ImportChangesets")]
        private void ImportChangesets()
        {
            DirectoryInfo parent = Directory.GetParent(Files.CookedPCPath);
            string initialDirectory = null;
            while (parent.Parent.Exists)
            {
                parent = parent.Parent;
                if (parent.GetDirectories().Any((DirectoryInfo i) => i.Name == "Binaries"))
                {
                    initialDirectory = Path.Combine(parent.FullName, "Binaries");
                    break;
                }
            }

            string fileName;
            using (System.Windows.Forms.OpenFileDialog openFileDialog = new System.Windows.Forms.OpenFileDialog
            {
                Title = "Import TLRMod winmm.dll",
                SupportMultiDottedExtensions = true,
                Filter = "TLRMod winmm.dll|winmm.dll;winmm.dll.backup*",
                RestoreDirectory = true,
                Multiselect = false,
                CheckFileExists = true,
                CheckPathExists = true,
                InitialDirectory = initialDirectory
            })
            {
                if (openFileDialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                fileName = openFileDialog.FileName;
            }

            try
            {
                if (ModFiles.LoadFromDll(fileName, merge: false))
                {
                    RefreshData();
                    ModStatus = $"Imported {Changes.TableChangeCount} changes from {fileName}.";
                }
                else
                {
                    MessageBox.Show("Invalid TLRMod winmm.dll!");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not read that winmm.dll:\n\n" + ex.Message);
            }
        }

        [OnCommand("ExportChangesets")]
        private void ExportChangesets()
        {
            RunExport(ExportChangesetsCore);
        }

        [OnCommand("ExportOptimized")]
        private void ExportOptimized()
        {
            RunExport(ExportOptimizedCore);
        }

        /// <summary>
        /// Runs an export and reports failures instead of crashing the editor.
        /// The usual failure is a game installed under Program Files with the editor not elevated.
        /// </summary>
        private static void RunExport(Action export)
        {
            try
            {
                export();
                MainWindowViewModel.Instance.MarkApplied();
                MessageBox.Show("Done. Your changes are in the game now.\n\nStart the game (or restart it) to play with them.", "Apply to game");
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show("Windows refused to write winmm.dll into the game's Binaries folder.\n\n" +
                                "Close the editor and start it again with right-click > Run as administrator, " +
                                "or move the game out of C:\\Program Files.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Export failed:\n\n" + ex);
            }
        }

        private void ExportChangesetsCore()
        {
            DirectoryInfo parent = Directory.GetParent(Files.CookedPCPath);
            string text = null;
            while (parent.Parent.Exists)
            {
                parent = parent.Parent;
                if (parent.GetDirectories().Any((DirectoryInfo i) => i.Name == "Binaries"))
                {
                    text = Path.Combine(parent.FullName, "Binaries");
                    break;
                }
            }
            if (text == null)
            {
                MessageBox.Show("Could not find path to The Last Remnant's Binaries folder. Please enter the path manually.");
                var folderBrowserDialog = new VistaFolderBrowserDialog { Description = Resources.StartWindowViewModel_EnterNewBinPath_ };
                if (folderBrowserDialog.ShowDialog() != true)
                {
                    return;
                }
                text = folderBrowserDialog.SelectedPath;
            }
            string winmmDllPath = Path.Combine(text, "winmm.dll");
            if (File.Exists(winmmDllPath))
            {
                int num = 1;
                string winmmDllBackupPath = winmmDllPath + ".backup-" + num;
                while (File.Exists(winmmDllBackupPath))
                {
                    winmmDllBackupPath = winmmDllPath + ".backup-" + num;
                    num++;
                }
                File.Copy(winmmDllPath, winmmDllBackupPath);
            }

            using (Stream winmmBinFileStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TLRPResourceEditor.winmm.bin"))
            {
                using (FileStream winmmDllStream = new FileStream(winmmDllPath, FileMode.Create, FileAccess.Write))
                    winmmBinFileStream.CopyTo(winmmDllStream);
            }
            using (ResourceInfo resourceInfo = new ResourceInfo())
            {
                resourceInfo.Load(winmmDllPath);
                GenericResource genericResource = (GenericResource)resourceInfo.Resources[new ResourceId("SETTINGS")][0];

                using (MemoryStream memoryStream = new MemoryStream())
                {
                    using (BinaryWriter writer = new BinaryWriter(memoryStream))
                    {
                        Changes.Freeze(writer);
                    }
                    genericResource.Data = memoryStream.ToArray();
                    genericResource.SaveTo(winmmDllPath);
                }
            }
        }

        private void ExportOptimizedCore()
        {
            DirectoryInfo parent = Directory.GetParent(Files.CookedPCPath);
            string text = null;
            while (parent.Parent.Exists)
            {
                parent = parent.Parent;
                if (parent.GetDirectories().Any((DirectoryInfo i) => i.Name == "Binaries"))
                {
                    text = Path.Combine(parent.FullName, "Binaries");
                    break;
                }
            }
            if (text == null)
            {
                MessageBox.Show("Could not find path to The Last Remnant's Binaries folder. Please enter the path manually.");
                var folderBrowserDialog = new VistaFolderBrowserDialog { Description = Resources.StartWindowViewModel_EnterNewBinPath_ };
                if (folderBrowserDialog.ShowDialog() != true)
                {
                    return;
                }
                text = folderBrowserDialog.SelectedPath;
            }
            string text2 = Path.Combine(text, "winmm.dll");
            if (File.Exists(text2))
            {
                int num = 1;
                string text3 = text2 + ".backup-" + num;
                while (File.Exists(text3))
                {
                    text3 = text2 + ".backup-" + num;
                    num++;
                }
                File.Copy(text2, text3);
            }
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("TLRPResourceEditor.winmm.bin"))
            {
                using (FileStream destination = new FileStream(text2, FileMode.Create, FileAccess.Write))
                    stream.CopyTo(destination);
            }

            using (ResourceInfo resourceInfo = new ResourceInfo())
            {
                resourceInfo.Load(text2);
                GenericResource genericResource = (GenericResource)resourceInfo.Resources[new ResourceId("SETTINGS")][0];

                using (MemoryStream memoryStream = new MemoryStream())
                {
                    using (BinaryWriter writer = new BinaryWriter(memoryStream))
                    {
                        Changes.OptimizedFreeze(writer);
                    }
                    genericResource.Data = memoryStream.ToArray();
                    genericResource.SaveTo(text2);
                }
            }
        }


        [OnCommand("RestoreBattleData")]
        private void RestoreBattleDataExecute()
        {
            try
            {
                if (File.Exists(Files.BattleFile + ".backup"))
                    File.Copy(Files.BattleFile + ".backup", Files.BattleFile, true);
                Files.Language = Files.Language;
            }
            catch (IOException)
            {
                MessageBox.Show(Resources.FileCannotBeOverwritten);
            }
            catch (Exception x)
            {
                MessageBox.Show(x.ToString());
            }
        }

        [OnCommandCanExecute("RestoreBattleData")]
        private bool RestoreBattleDataCanExecute()
        {
            return File.Exists(Files.BattleFile);
        }

        [OnCommand("RestoreMapData")]
        private void RestoreMapDataExecute()
        {
            try
            {
                foreach (var entry in Files.MapFiles)
                {
                    if (File.Exists(entry.MapFile + ".backup"))
                        File.Copy(entry.MapFile + ".backup", entry.MapFile, true);
                }
                Files.Language = Files.Language;
            }
            catch (IOException)
            {
                MessageBox.Show(Resources.FileCannotBeOverwritten);
            }
            catch (Exception x)
            {
                MessageBox.Show(x.ToString());
            }
        }

        [OnCommandCanExecute("RestoreMapData")]
        private bool RestoreMapDataExecuteCanExecute()
        {
            return File.Exists(Files.BattleFile);
        }

        //[OnCommand("RandomizeEnemyStats")]
        //private void RandomizeAllEnemyStats()
        //{
        //    // TODO: possibly move to Monster.cs and MonsterFormation.cs

        //    var r = new Random();
        //    var maxHP = 40000;
        //    var mapAP = 2000;
        //    byte maxStat = 255;
        //    byte maxDefense = 100;
        //    byte maxBR = 255;

        //    try
        //    {
        //        // Change the raw bytes themselves all at once, otherwise there would be
        //        // hundreds of thousands of costly disk accesses
        //        var data = File.ReadAllBytes(Files.BattleFile);
        //        for (var i = 0; i < 2344; i++)
        //        {
        //            var offset = Files.TableOffsets[259] + i * 208;
        //            var hp = BitConverter.ToInt32(data, 12 + offset);
        //            var ap = BitConverter.ToInt32(data, 16 + offset);
        //            var str = data[21 + offset];
        //            var itl = data[22 + offset];
        //            var spd = data[23 + offset];
        //            var unq = data[26 + offset];
        //            var ten = data[27 + offset];
        //            var defSlash = data[92 + offset];
        //            var defBludgeon = data[93 + offset];
        //            var defMaul = data[94 + offset];
        //            var defPierce = data[95 + offset];
        //            var defFlame = data[96 + offset];
        //            var defThunder = data[97 + offset];
        //            var defFrost = data[98 + offset];
        //            var defAcid = data[99 + offset];
        //            var defVenom = data[100 + offset];

        //            data[21 + offset] = Math.Min(maxStat, (byte)r.Next(str / 2, str * 2));
        //            data[22 + offset] = Math.Min(maxStat, (byte)r.Next(itl / 2, itl * 2));
        //            data[23 + offset] = Math.Min(maxStat, (byte)r.Next(spd / 2, spd * 2));
        //            data[26 + offset] = Math.Min(maxStat, (byte)r.Next(unq / 2, unq * 2));
        //            data[27 + offset] = Math.Min(maxStat, (byte)r.Next(ten / 2, ten * 2));
        //            data[92 + offset] = Math.Min(maxDefense, (byte)r.Next(defSlash / 2, defSlash * 2));
        //            data[93 + offset] = Math.Min(maxDefense, (byte)r.Next(defBludgeon / 2, defBludgeon * 2));
        //            data[94 + offset] = Math.Min(maxDefense, (byte)r.Next(defMaul / 2, defMaul * 2));
        //            data[95 + offset] = Math.Min(maxDefense, (byte)r.Next(defPierce / 2, defPierce * 2));
        //            data[96 + offset] = Math.Min(maxDefense, (byte)r.Next(defFlame / 2, defFlame * 2));
        //            data[97 + offset] = Math.Min(maxDefense, (byte)r.Next(defThunder / 2, defThunder * 2));
        //            data[98 + offset] = Math.Min(maxDefense, (byte)r.Next(defFrost / 2, defFrost * 2));
        //            data[99 + offset] = Math.Min(maxDefense, (byte)r.Next(defAcid / 2, defAcid * 2));
        //            data[100 + offset] = Math.Min(maxDefense, (byte)r.Next(defVenom / 2, defVenom * 2));
        //            var newHP = BitConverter.GetBytes(Math.Min(maxHP, r.Next(hp / 2, hp * 2)));
        //            var newAP = BitConverter.GetBytes(Math.Min(mapAP, r.Next(ap / 2, ap * 2)));
        //            Array.Copy(newHP, 0, data, 12 + offset, 4);
        //            Array.Copy(newAP, 0, data, 16 + offset, 4);
        //        }

        //        for (var i = 0; i < 2292; i++)
        //        {
        //            var offset = Files.TableOffsets[123] + i * 240;
        //            var brMax = data[43 + offset];
        //            var brAddMin = data[44 + offset];
        //            var brAddMax = data[45 + offset];

        //            data[43 + offset] = Math.Min(maxBR, (byte)r.Next(brMax / 2, brMax * 2));
        //            data[44 + offset] = (byte)Math.Min(maxBR - 1, (byte)r.Next(brAddMin / 2, brAddMin * 2));
        //            data[45 + offset] = (byte)Math.Min(data[44 + offset] + 1, (byte)r.Next(brAddMax / 2, brAddMax * 2));
        //        }

        //        File.WriteAllBytes(Files.BattleFile, data);
        //        Files.Language = Files.Language;
        //    }
        //    catch (IOException)
        //    {
        //        MessageBox.Show(Resources.FileCannotBeOverwritten);
        //    }
        //    catch (Exception x)
        //    {
        //        MessageBox.Show(x.ToString());
        //    }

        //}

        //[OnCommandCanExecute("RandomizeEnemyStats")]
        //private bool RandomizeAllEnemyStatsCanExecute()
        //{
        //    return File.Exists(Files.BattleFile) && Monster.Monsters.Count > 0;
        //}

        [OnCommand("RandomizeAllArts")]
        private void RandomizeAllUnitArts()
        {
            // TODO: changes should be written directly insides the byte array.
            //       Until then, first check whether we have access to the files:
            // TOTO: Possibly move to Unit.cs

            FileStream stream = null;
            try
            {
                stream = File.Open(Files.BattleFile, FileMode.Open, FileAccess.ReadWrite);
            }
            catch (IOException)
            {
                MessageBox.Show(Resources.FileCannotBeOverwritten);
                return;
            }
            finally
            {
                stream?.Close();
            }

            try
            {
                var brMin = 0;
                var brMax = 80;

                var r = new Random();
                var itemvalues = Enum.GetValues(typeof(ItemArts));
                var mysticvalues = Enum.GetValues(typeof(MysticArts));

                foreach (var unit in Unit.Units)
                {
                    if (unit.PartyTalkSelect == null)
                        continue;

                    unit.PartyTalkSelect.ItemArtLearned = (ItemArts)itemvalues.GetValue(r.Next(itemvalues.Length));
                    unit.PartyTalkSelect.MysticArtLearned = (MysticArts)mysticvalues.GetValue(r.Next(mysticvalues.Length));
                    unit.PartyTalkSelect.ItemBR = r.Next(brMin, brMax + 1);
                    unit.PartyTalkSelect.MysticBR = r.Next(brMin, brMax + 1);
                }
            }
            catch (IOException)
            {
                MessageBox.Show(Resources.FileCannotBeOverwritten);
            }
            catch (Exception x)
            {
                MessageBox.Show(x.ToString());
            }
        }

        [OnCommandCanExecute("RandomizeAllArts")]
        private bool RandomizeAllUnitArtsCanExecute()
        {
            return File.Exists(Files.BattleFile) && Unit.Units.Count > 0;
        }

        [OnCommand("EnterNewTLRPath")]
        private void EnterNewPath()
        {
            var dialog = new VistaFolderBrowserDialog { Description = Resources.MainWindowViewModel_EnterNewPath_ };
            if (dialog.ShowDialog() == true)
            {
                Files.ReadBasicInfo(dialog.SelectedPath);
                CookedPcPath = Files.CookedPCPath;
                if (Files.CookedPCPath != null)
                {
                    using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\TLRMod"))
                    {
                        registryKey.SetValue("CookedPCPath", Files.CookedPCPath);
                    }
                }
                Files.Language = Files.Language;
            }
        }

        [OnCommand("MassImportBR")]
        private void MassImportEnemyBR()
        {
            string fileName;
            using (System.Windows.Forms.OpenFileDialog openFileDialog = new System.Windows.Forms.OpenFileDialog
            {
                Title = "Mass import enemy BR (CSV template or old *.br.py)",
                SupportMultiDottedExtensions = true,
                Filter = "Mass BR files (*.csv, *.br.py)|*.csv;*.br.py|BR spreadsheet (*.csv)|*.csv|Old TLRMod BR file (*.br.py)|*.br.py",
                RestoreDirectory = true,
                Multiselect = false,
                CheckFileExists = true,
                CheckPathExists = true
            })
            {
                if (openFileDialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                fileName = openFileDialog.FileName;
            }

            if (fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                MassImportCsv(fileName);
                return;
            }

            char[] array = File.ReadAllText(fileName).ToCharArray();
            MassImportParser massImportParser = new MassImportParser();
            try
            {
                foreach (KeyValuePair<int, MassImportParser.MinMax> item in massImportParser.Parse(array, array.Length))
                {
                    int num = item.Key / 5;
                    if (num < 0 || num >= MonsterFormation.MonsterFormations.Count)
                    {
                        continue;
                    }
                    int num2 = item.Key % 5;
                    MonsterFormation monsterFormation = MonsterFormation.MonsterFormations[num];
                    MassImportParser.MinMax value = item.Value;
                    if (num2 == 0)
                    {
                        for (int i = 0; i < monsterFormation.SubFormations.Count; i++)
                        {
                            monsterFormation.SubFormations[i].BRMin1 = value.min;
                            monsterFormation.SubFormations[i].BRMin2 = value.min;
                            monsterFormation.SubFormations[i].BRMin3 = value.min;
                            monsterFormation.SubFormations[i].BRMax1 = value.max;
                            monsterFormation.SubFormations[i].BRMax2 = value.max;
                            monsterFormation.SubFormations[i].BRMax3 = value.max;
                            monsterFormation.SubFormations[i].BRAddLevelMin = 0;
                            monsterFormation.SubFormations[i].BRAddLevelMax = 0;
                            monsterFormation.SubFormations[i].BRMaxLevel = 0;
                        }
                    }
                    else
                    {
                        // The unit list only holds existing units, so look the slot up by id
                        // (indexing the list by slot crashed for unions with fewer units).
                        var unit = monsterFormation.SubFormations.FirstOrDefault(u => u.Id % 5 == num2);
                        if (unit == null)
                            continue;
                        unit.BRMin1 = value.min;
                        unit.BRMin2 = value.min;
                        unit.BRMin3 = value.min;
                        unit.BRMax1 = value.max;
                        unit.BRMax2 = value.max;
                        unit.BRMax3 = value.max;
                        unit.BRAddLevelMin = 0;
                        unit.BRAddLevelMax = 0;
                        unit.BRMaxLevel = 0;
                    }
                }
                ModStatus = "Imported the old-format BR file " + Path.GetFileName(fileName) + ". Click 'Apply to game' to use it.";
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Mass Import Parsing Error", MessageBoxButtons.OK, MessageBoxIcon.Hand);
            }
        }

        private void MassImportCsv(string fileName)
        {
            try
            {
                var r = MassBrCsv.Import(fileName);
                var msg = $"BR spreadsheet {Path.GetFileName(fileName)}: {r.Lines} lines applied to {r.UnitsChanged} enemy units.";
                if (r.Errors.Count > 0)
                {
                    msg += $" {r.Errors.Count} lines skipped.";
                    MessageBox.Show(msg + "\n\n" + string.Join("\n", r.Errors.Take(25)) + (r.Errors.Count > 25 ? "\n..." : ""),
                        "Mass BR import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                ModStatus = msg + " Click 'Apply to game' to use them in the game.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not read the BR spreadsheet:\n\n" + ex.Message);
            }
        }

        [OnCommand("ExportBrTemplate")]
        private void ExportBrTemplate()
        {
            var path = AskFile(true, "Export enemy BR spreadsheet", "CSV (*.csv)|*.csv", "csv");
            if (path == null) return;
            try
            {
                var n = MassBrCsv.ExportTemplate(path);
                ModStatus = $"Wrote the BR of {n} enemy units to {path}. Edit it (e.g. in Excel) and load it with Mass Import Enemy BR.";
            }
            catch (Exception ex) { MessageBox.Show("Could not write the spreadsheet:\n\n" + ex.Message); }
        }
    }
}
