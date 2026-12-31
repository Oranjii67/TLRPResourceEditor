using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TLRPResourceEditor.Data;

namespace TLRPResourceEditor.Models
{
    /// <summary>
    /// Length of the effects on the field map. They are not in the battle tables, so winmm.dll cannot change them;
    /// they are constants in the game's script packages:
    ///  - PLANStartup.u, defaults of PlanRushPlayerController: the Timeshift gauge (1.0) loses fSpecialRunStaminaDec
    ///    and regains fSpecialRunStaminaHeal per second. (RushGame.u has other values, which this class overrides.)
    ///  - PLAN.u, PlanFieldAI_Actor.Gather_Accident_Enemy: AddBadCond(10 / 11 / 12, 20.0) = Provoke / Charm / Terrify Aura.
    /// The first change keeps the original file as "*.u.backup".
    /// </summary>
    internal static class FieldEffects
    {
        public const double MinSeconds = 0.5, MaxSeconds = 3600;

        public class Setting
        {
            public string File;
            /// <summary>The bytes right in front of the value; must occur exactly once in the unpacked file.</summary>
            public byte[] Signature;
            /// <summary>True if the file stores "per second" instead of seconds.</summary>
            public bool IsRate;
            public double Original;
        }

        public static readonly Setting Timeshift = Property(0xE3, 1 / 0.14);
        public static readonly Setting Refill = Property(0xE4, 1 / 0.07);
        public static readonly Setting Provoke = Aura(10);
        public static readonly Setting Charm = Aura(11);
        public static readonly Setting Terrify = Aura(12);
        public static readonly Setting[] All = { Timeshift, Refill, Provoke, Charm, Terrify };

        // Property tag: name, type FloatProperty, size 4, index 0.
        private static Setting Property(byte name, double original) => new Setting
        {
            File = "PLANStartup.u", IsRate = true, Original = original,
            Signature = new byte[] { name, 0, 0, 0, 0, 0, 0, 0, 0xD2, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0 }
        };

        // Script code: call AddBadCond, byte constant <condition>, float constant.
        private static Setting Aura(byte condition) => new Setting
        {
            File = "PLAN.u", Original = 20,
            Signature = new byte[] { 0x1C, 0x73, 0xFF, 0xFF, 0xFF, 0x2C, condition, 0x1E }
        };

        private static string PathOf(string file) => Path.Combine(Files.CookedPCPath, file);
        private static string BackupOf(string file) => PathOf(file) + ".backup";

        public static bool HasBackup => Files.CookedPCPath != null && All.Any(s => File.Exists(BackupOf(s.File)));

        private static int Find(ScriptPackage package, Setting s)
        {
            var p = package.FindUnique(s.Signature);
            if (p < 0)
                throw new InvalidDataException(s.File + " is a different version than the one this editor knows, so it was left alone.");
            return p;
        }

        /// <summary>Current lengths in seconds.</summary>
        public static Dictionary<Setting, double> Read()
        {
            var result = new Dictionary<Setting, double>();
            foreach (var group in All.GroupBy(s => s.File))
            {
                var package = new ScriptPackage(File.ReadAllBytes(PathOf(group.Key)));
                foreach (var s in group)
                {
                    double v = package.ReadFloat(Find(package, s));
                    result[s] = s.IsRate ? (v > 0 ? 1 / v : MaxSeconds) : v;
                }
            }
            return result;
        }

        /// <summary>Writes the lengths. All files are prepared and checked before the first one is changed.</summary>
        public static void Write(Dictionary<Setting, double> seconds)
        {
            var output = new Dictionary<string, byte[]>();
            foreach (var group in seconds.GroupBy(s => s.Key.File))
            {
                var package = new ScriptPackage(File.ReadAllBytes(PathOf(group.Key)));
                var changed = false;
                foreach (var s in group)
                {
                    var length = Math.Max(MinSeconds, Math.Min(MaxSeconds, s.Value));
                    var value = (float)(s.Key.IsRate ? 1 / length : length);
                    var p = Find(package, s.Key);
                    if (Math.Abs(package.ReadFloat(p) - value) < 1e-7) continue;
                    package.WriteFloat(p, value);
                    changed = true;
                }
                if (!changed) continue;
                var file = package.ToFile();
                if (!new ScriptPackage(file).Data.SequenceEqual(package.Data)) // read it back before touching the game
                    throw new InvalidDataException("Could not rebuild " + group.Key + "; nothing was changed.");
                output[group.Key] = file;
            }
            foreach (var o in output)
            {
                if (!File.Exists(BackupOf(o.Key)))
                    File.Copy(PathOf(o.Key), BackupOf(o.Key));
                MakeWritable(PathOf(o.Key));
                File.WriteAllBytes(PathOf(o.Key), o.Value);
            }
        }

        /// <summary>Puts the original files back.</summary>
        public static void Restore()
        {
            foreach (var file in All.Select(s => s.File).Distinct().Where(f => File.Exists(BackupOf(f))))
            {
                MakeWritable(PathOf(file));
                File.Copy(BackupOf(file), PathOf(file), true);
            }
        }

        /// <summary>Some installations mark the game's files read-only, which would block saving.</summary>
        private static void MakeWritable(string path)
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
    }
}
