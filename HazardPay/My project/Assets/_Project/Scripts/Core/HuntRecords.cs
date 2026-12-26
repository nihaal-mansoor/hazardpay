using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>What the Field Guide knows about one species.</summary>
    [Serializable]
    public class SpeciesRecord
    {
        public string species = "";
        public int kills, cleanCuts;
        /// <summary>The biggest one brought down (1 = an average animal) and who did it.</summary>
        public float biggest;
        public string biggestBy = "";
        /// <summary>Organs found by rarity (Common to Legendary).</summary>
        public int[] organs = new int[5];
    }

    [Serializable]
    public class HuntRecordsData
    {
        public int version = 1;
        public int recipeMask;
        public List<SpeciesRecord> species = new List<SpeciesRecord>();
    }

    /// <summary>
    /// The Field Guide and Record Wall (T8 item 4, N8): kept on this PC across runs in hunt_records.json. The editor and the
    /// tests use their own files, so neither touches a player's records.
    /// </summary>
    public static class HuntRecords
    {
        /// <summary>Clean cuts of a species before its cut line is drawn for you (N8).</summary>
        public const int CutsToLearn = 3;
        public const string TestSlot = "hunt_records_test.json";

        private static string fileName;
        private static HuntRecordsData data;

        /// <summary>Goes up with every change, so screens and the Record Wall know to redraw.</summary>
        public static int Version { get; private set; }

        public static string FileName => fileName ?? (Application.isEditor ? "hunt_records_editor.json" : Profile.File("hunt_records.json"));
        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        private static HuntRecordsData Data
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        public static IReadOnlyList<SpeciesRecord> All => Data.species;
        public static int RecipeMask => Data.recipeMask;

        /// <summary>Tests and smoke runs use their own file; null goes back to the normal one.</summary>
        public static void UseSlot(string name)
        {
            fileName = string.IsNullOrEmpty(name) ? null : name;
            data = null;
            Version++;
        }

        /// <summary>Reads the file again (an unreadable one starts an empty book and is left alone until something is recorded).</summary>
        public static void Load()
        {
            data = null;
            try
            {
                if (File.Exists(FilePath)) data = JsonUtility.FromJson<HuntRecordsData>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Hunt records can't be read: " + e.Message);
            }
            if (data == null) data = new HuntRecordsData();
            if (data.species == null) data.species = new List<SpeciesRecord>();
            foreach (SpeciesRecord r in data.species)
                if (r.organs == null || r.organs.Length < 5) Array.Resize(ref r.organs, 5);
            Version++;
        }

        private static void Save()
        {
            Version++;
            try
            {
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Hunt records can't be written: " + e.Message);
            }
        }

        /// <summary>Tests only: an empty book in the current slot.</summary>
        public static void Clear()
        {
            data = new HuntRecordsData();
            Save();
        }

        /// <summary>Tests only: forgets the recipes.</summary>
        public static void ForgetRecipes()
        {
            Data.recipeMask = 0;
            Save();
        }

        public static SpeciesRecord Find(string species) =>
            Data.species.Find(r => string.Equals(r.species, species, StringComparison.OrdinalIgnoreCase));

        private static SpeciesRecord Entry(string species)
        {
            SpeciesRecord r = Find(species);
            if (r != null) return r;
            r = new SpeciesRecord { species = species };
            Data.species.Add(r);
            return r;
        }

        public static int CleanCuts(string species) => Find(species)?.cleanCuts ?? 0;
        public static bool CutLearned(string species) => CleanCuts(species) >= CutsToLearn;

        public static void NoteKill(string species, float size, string by)
        {
            if (string.IsNullOrEmpty(species)) return;
            SpeciesRecord r = Entry(species);
            r.kills++;
            if (size > r.biggest) { r.biggest = size; r.biggestBy = string.IsNullOrEmpty(by) ? "You" : by; }
            Save();
        }

        /// <summary>A finished cut: what was found, and whether the knife did no harm. The third clean one completes its page.</summary>
        public static void NoteCut(string species, List<OrganInstance> organs)
        {
            if (string.IsNullOrEmpty(species) || organs == null || organs.Count == 0) return;
            UI.DaySummary.NoteOrgans(organs);
            SpeciesRecord r = Entry(species);
            foreach (OrganInstance o in organs)
                if (o != null && o.Def != null && !o.Def.IsFind) r.organs[Mathf.Clamp((int)o.Def.Rarity, 0, 4)]++;
            if (Organs.IsCleanCut(organs))
            {
                r.cleanCuts++;
                if (r.cleanCuts == CutsToLearn)
                    ShipPA.Say($"Three clean cuts! The {r.species} page of the Field Guide is complete.");
            }
            Save();
        }

        private static void NoteRecipe(Recipe recipe)
        {
            int bit = 1 << (int)recipe;
            if ((Data.recipeMask & bit) != 0) return;
            Data.recipeMask |= bit;
            Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            data = null;
            fileName = null;
            Recipes.OnDiscovered -= NoteRecipe;
            Recipes.OnDiscovered += NoteRecipe;
        }
    }
}
