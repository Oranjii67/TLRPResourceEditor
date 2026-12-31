using System.Collections.Generic;
using TLRPResourceEditor.Models;

namespace TLRPResourceEditor.Data
{
    /// <summary>
    /// Text lists read straight from the game's word tables. Entry 0 is the "... dummy" entry, so a
    /// km_namen value can be used as the index directly. "/" means the entry has no text.
    /// </summary>
    internal static class GameWords
    {
        /// <summary>Table 33: names of special effects ("[Slash] Defense + 2").</summary>
        public static List<string> Effects { get; private set; } = new List<string>();
        /// <summary>Table 32: damage types ("Slash", "Mighty Slash", ...).</summary>
        public static List<string> DamageTypes { get; private set; } = new List<string>();
        /// <summary>Table 34: statuses. 1-64 = unit statuses (row + 1), 65-128 = union statuses (row + 65).</summary>
        public static List<string> Statuses { get; private set; } = new List<string>();
        /// <summary>Table 59: races and monster families (table 261 row + 1).</summary>
        public static List<string> Races { get; private set; } = new List<string>();
        /// <summary>Table 49: names of the areas of a map ("The Speckled Chasm").</summary>
        public static List<string> Areas { get; private set; } = new List<string>();
        /// <summary>Table 31: formation names.</summary>
        public static List<string> Formations { get; private set; } = new List<string>();

        public static void Load(byte[] data)
        {
            Effects = Read(data, "Special Elements");
            DamageTypes = Read(data, "Element Type");
            Statuses = Read(data, "Status Ailments");
            Races = Read(data, "Race");
            Formations = Read(data, "Formation");
            Areas = Read(data, "City Locations");
        }

        private static List<string> Read(byte[] data, string label)
        {
            var list = StartingArts.ReadWordTable(data, label) ?? new List<string>();
            for (var i = 0; i < list.Count; i++)
                list[i] = list[i].TrimStart('\u2020', '\uFF40', '\uFF66', '\u66FF', ' '); // icon characters in front of "Mighty"/"Godly" and upgraded formation names
            return list;
        }

        /// <summary>The text of an entry, or null if the entry is missing or empty.</summary>
        public static string Text(List<string> list, int index)
        {
            if (index < 1 || index >= list.Count) return null;
            var s = list[index];
            return string.IsNullOrEmpty(s) || s == "/" ? null : s;
        }

        public static string UnitStatus(int row) => Text(Statuses, row + 1) ?? "unit status " + row;
        public static string UnionStatus(int row) => Text(Statuses, row + 65) ?? "union status " + row;
        public static string Race(int row) => Text(Races, row + 1) ?? "race " + row;
        public static string DamageType(int row) => Text(DamageTypes, row + 1) ?? "damage type " + row;
    }
}
