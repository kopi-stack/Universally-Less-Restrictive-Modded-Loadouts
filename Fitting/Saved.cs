// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;

namespace ULRML.Fit
{
    /// <summary>Results of the shape checks, which take a while, so that only new aircraft and weapons need checking.</summary>
    internal static class Saved
    {
        private static string File => Path.Combine(Paths.CachePath, "ULRML-fit-040.txt");

        private static readonly Dictionary<string, bool> Fits = new Dictionary<string, bool>();
        private static readonly HashSet<string> Used = new HashSet<string>();

        internal static void Load()
        {
            Fits.Clear();
            Used.Clear();
            try
            {
                if (!System.IO.File.Exists(File))
                    return;
                string[] lines = System.IO.File.ReadAllLines(File);
                if (lines.Length == 0 || lines[0] != "rules " + Fitting.Rules)
                    return;
                foreach (string line in lines.Skip(1))
                    if (line.Length > 2 && (line.StartsWith("+ ") || line.StartsWith("- ")))
                        Fits[line.Substring(2)] = line[0] == '+';
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Couldn't read the saved results, so everything is checked again: " + e.Message);
                Fits.Clear();
            }
        }

        private static string Key(Slot slot, Store store) => $"{slot.print} {slot.index} {store.print}";

        internal static bool? Get(Slot slot, Store store)
        {
            string key = Key(slot, store);
            Used.Add(key);
            return Fits.TryGetValue(key, out bool fits) ? fits : (bool?)null;
        }

        internal static void Set(Slot slot, Store store, bool fits) => Fits[Key(slot, store)] = fits;

        internal static void Save()
        {
            // Results for things that are switched off right now are kept, up to a point.
            IEnumerable<KeyValuePair<string, bool>> keep = Fits.Count < 200000 ? Fits : Fits.Where(f => Used.Contains(f.Key));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(File));
                string temporary = File + "." + Guid.NewGuid().ToString("N");
                System.IO.File.WriteAllLines(temporary, new[] { "rules " + Fitting.Rules }.Concat(keep.Select(f => (f.Value ? "+ " : "- ") + f.Key)));
                if (System.IO.File.Exists(File))System.IO.File.Replace(temporary,File,null);
                else System.IO.File.Move(temporary,File);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Couldn't save the results: " + e.Message);
            }
        }

        /// <summary>A short fingerprint that is the same on every computer.</summary>
        internal static string Print(string text)
        {
            ulong hash = 14695981039346656037;
            foreach (char c in text)
                hash = (hash ^ c) * 1099511628211;
            return hash.ToString("x16");
        }
    }
}
