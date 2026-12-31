// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>
    /// Tells which weapons would go through one that is already on a nearby pylon. Nothing is remembered: it goes by what is in
    /// the menu at that moment, so taking one weapon off makes room for others again.
    /// </summary>
    internal class Neighbours
    {
        /// <summary>In how many 10 cm places two weapons may touch.</summary>
        private const int Tolerated = 1;

        private static readonly AccessTools.FieldRef<LoadoutSelector, List<WeaponSelector>> Selectors =
            AccessTools.FieldRefAccess<LoadoutSelector, List<WeaponSelector>>("weaponSelectors");
        private static readonly AccessTools.FieldRef<LoadoutSelector, Aircraft> AircraftOf =
            AccessTools.FieldRefAccess<LoadoutSelector, Aircraft>("aircraft");
        private static readonly AccessTools.FieldRef<WeaponSelector, HardpointSet> SetOf =
            AccessTools.FieldRefAccess<WeaponSelector, HardpointSet>("hardpointSet");
        private static readonly AccessTools.FieldRef<WeaponSelector, WeaponSelector> OtherSide =
            AccessTools.FieldRefAccess<WeaponSelector, WeaponSelector>("symmetryWeaponSelector");
        private static readonly AccessTools.FieldRef<WeaponSelector, TMPro.TMP_Text> NameOf =
            AccessTools.FieldRefAccess<WeaponSelector, TMPro.TMP_Text>("hardpointName");

        private static readonly Dictionary<WeaponMount, Store> ByMount = new Dictionary<WeaponMount, Store>();
        private static readonly Dictionary<Store, Shape> Shapes = new Dictionary<Store, Shape>();

        /// <summary>Where the weapon that is being chosen would go.</summary>
        private readonly List<Matrix4x4> places = new List<Matrix4x4>();
        private readonly List<(string name, WeaponMount mount, bool trusted, List<Matrix4x4> places)> others =
            new List<(string, WeaponMount, bool, List<Matrix4x4>)>();
        private readonly Entry entry;

        /// <summary>Looks at everything that is chosen in the menu, or returns null if there is nothing to go by.</summary>
        internal static Neighbours Of(WeaponSelector selector)
        {
            LoadoutSelector menu = selector.GetComponentInParent<LoadoutSelector>();
            Aircraft aircraft = menu == null ? null : AircraftOf(menu);
            if (!Library.Offered || !MeshReader.Possible || aircraft == null || aircraft.definition == null)
                return null;
            List<WeaponSelector> all = Selectors(menu);
            return all.Contains(selector) ? new Neighbours(selector, all, menu, aircraft) : null;
        }

        // Service has no hangar selectors. The list is already expanded to physical stations.
        internal static string ServiceClash(HardpointSet[] sets, WeaponMount[] proposed)
        {
            if (!Plugin.BlockTouching.Value || !Library.Offered || !MeshReader.Possible) return null;
            for (int i = 0; i < sets.Length; i++)
            {
                var item = Library.Find(sets[i]);
                if (!proposed[i] || item == null || item.warnOnly || !item.addedSet.Contains(proposed[i])) continue;
                string other = new Neighbours(item, sets, proposed, i).InTheWay(proposed[i]);
                if (other != null) return (i + 1) + " clashes with " + other;
            }
            return null;
        }

        private Neighbours(Entry selected, HardpointSet[] sets, WeaponMount[] proposed, int index)
        {
            entry = selected;
            // All positions use the same prefab frame. Avoid world coordinates at map scale.
            var inverse = sets[index].hardpoints[0].transform.root.worldToLocalMatrix;
            for (int i = 0; i < sets.Length; i++)
            {
                if (!proposed[i]) continue;
                var poses = sets[i].hardpoints.Select(h => inverse * h.transform.localToWorldMatrix).ToList();
                if (i == index) places.AddRange(poses);
                else others.Add(("station " + (i + 1), proposed[i], false, poses));
            }
        }

        private Neighbours(WeaponSelector selector, List<WeaponSelector> all, LoadoutSelector menu, Aircraft aircraft)
        {
            Transform prefab = aircraft.definition.unitPrefab.transform;
            HardpointSet[] usual = prefab.GetComponentInChildren<WeaponManager>(true).hardpointSets;
            List<Hardpoint> parked = usual.Where(s=>s?.hardpoints!=null).SelectMany(s => s.hardpoints).Where(h => h!=null && h.transform != null).ToList();
            Dictionary<WeaponSelector, WeaponSelector> mirrors = Mirrored(all, menu);
            HardpointSet set = SetOf(selector);
            entry = Library.Find(set);
            places.AddRange(Places(set));
            if (mirrors.TryGetValue(selector, out WeaponSelector side))
                places.AddRange(Places(SetOf(side)));

            foreach (WeaponSelector other in all)
            {
                HardpointSet its = SetOf(other);
                if (other == selector || other == side || its == null || Excludes(set, all.IndexOf(other)) || Excludes(its, all.IndexOf(selector)))
                    continue;
                // The second one of a mirrored pair only gets its weapon when the loadout is made.
                WeaponSelector from = mirrors.FirstOrDefault(m => m.Value == other).Key;
                WeaponMount mount = (from != null ? from : other).GetValue();
                if (mount == null)
                    continue;
                Entry found = Library.Find(its);
                others.Add((Title(from != null ? from : other), mount, (found == null || !found.addedSet.Contains(mount)) && !UsuallyApart(set, its), Places(its)));
            }

            // The game leaves the title empty for some pairs, such as the VT-7's fuselage pylons.
            string Title(WeaponSelector section)
            {
                string shown = NameOf(section).text;
                return string.IsNullOrWhiteSpace(shown) || shown == "-" ? Regex.Replace(SetOf(section).name??"station", "^(Left|Right) ", "") : shown;
            }

            // Split Pylons can allow pylons together that the maker didn't, so nobody has tried what fits there.
            bool UsuallyApart(HardpointSet a, HardpointSet b)
            {
                int first = Usual(a), second = Usual(b);
                return first >= 0 && second >= 0 && first != second && (Excludes(usual[first], second) || Excludes(usual[second], first));
            }

            int Usual(HardpointSet hardpoints)
            {
                Hardpoint same = hardpoints.hardpoints.Where(h => h!=null && h.transform != null).Select(Parked).FirstOrDefault(h => h != null);
                return same == null ? -1 : Array.FindIndex(usual, s => s?.hardpoints!=null && s.hardpoints.Contains(same));
            }

            Hardpoint Parked(Hardpoint h)
            {
                Vector3 at = aircraft.transform.InverseTransformPoint(h.transform.position);
                return parked.Where(p => p.transform.name == h.transform.name)
                    .OrderBy(p => (prefab.InverseTransformPoint(p.transform.position) - at).sqrMagnitude).FirstOrDefault();
            }

            // The aircraft on show may have a door open or a wing folded, so places come from its prefab.
            List<Matrix4x4> Places(HardpointSet hardpoints) => hardpoints.hardpoints.Where(h => h!=null && h.transform != null).Select(h =>
            {
                Hardpoint same = Parked(h);
                return same != null ? prefab.worldToLocalMatrix * same.transform.localToWorldMatrix
                    : aircraft.transform.worldToLocalMatrix * h.transform.localToWorldMatrix;
            }).ToList();
        }

        /// <summary>
        /// Takes off weapons that a change in the menu just put where they don't fit. The lists don't offer those, but ticking
        /// "Mirrored" copies one to the other side, and switching bays brings back what was in them before.
        /// </summary>
        internal static void ClearClashing(LoadoutSelector menu)
        {
            if (!Library.Offered || AircraftOf(menu) == null)
                return;
            List<WeaponSelector> all = Selectors(menu);
            Dictionary<WeaponSelector, WeaponSelector> mirrors = Mirrored(all, menu);
            foreach (WeaponSelector selector in all.Where(s => !mirrors.ContainsValue(s)))
            {
                WeaponMount mount = selector.GetValue();
                if (mount == null || Library.Find(SetOf(selector))?.warnOnly==true)
                    continue;
                mirrors.TryGetValue(selector, out WeaponSelector side);
                // What is on the aircraft is still from before the change. Something that was already there, from a preset for
                // example, isn't touched because of a change somewhere else.
                IEnumerable<Hardpoint> spots = SetOf(selector).hardpoints.Concat(side == null ? Enumerable.Empty<Hardpoint>() : SetOf(side).hardpoints);
                if (spots.All(h => h.GetMount().WeaponMount == mount) || Of(selector)?.InTheWay(mount) == null)
                    continue;
                selector.SetValue(null);
                if (side != null)
                    side.SetValue(null);
            }
        }

        private static bool Excludes(HardpointSet set, int index) => set.precludingHardpointSets != null && set.precludingHardpointSets.Contains((byte)index);

        /// <summary>Selectors that also decide for another one, which is hidden: the game's own symmetry, or Split Pylons' "Mirrored".</summary>
        private static Dictionary<WeaponSelector, WeaponSelector> Mirrored(List<WeaponSelector> all, LoadoutSelector menu)
        {
            Dictionary<WeaponSelector, WeaponSelector> mirrors = new Dictionary<WeaponSelector, WeaponSelector>();
            foreach (WeaponSelector selector in all)
                if (OtherSide(selector) is WeaponSelector side && side != null && !side.gameObject.activeSelf)
                    mirrors[selector] = side;
            Component split = menu.GetComponent("PylonMenu");
            if (split != null && AccessTools.Field(split.GetType(), "rows")?.GetValue(split) is IEnumerable rows)
                foreach (object row in rows)
                    if (AccessTools.Field(row.GetType(), "mirrored")?.GetValue(row) is bool mirrored && mirrored
                        && AccessTools.Field(row.GetType(), "first")?.GetValue(row) is WeaponSelector first && first != null
                        && AccessTools.Field(row.GetType(), "second")?.GetValue(row) is WeaponSelector second && second != null)
                        mirrors[first] = second;
            return mirrors;
        }

        /// <summary>The name of the place whose weapon this one would go through, or null if it has room.</summary>
        internal string InTheWay(WeaponMount mount)
        {
            bool own = entry == null || !entry.addedSet.Contains(mount);
            foreach ((string name, WeaponMount other, bool trusted, List<Matrix4x4> spots) in others)
                // What the aircraft's maker put together stays together.
                if (!(own && trusted) && places.Any(p => spots.Any(s => Clash(mount, p, other, s))))
                    return name;
            if (!own)
                for (int i = 0; i < places.Count; i++)
                    for (int j = i + 1; j < places.Count; j++)
                        if (Clash(mount, places[i], mount, places[j]))
                            return "the other side";
            return null;
        }

        private static readonly Dictionary<(Entry, WeaponMount, int), bool> Impossible = new Dictionary<(Entry, WeaponMount, int), bool>();

        /// <summary>
        /// Whether a weapon goes through itself on the pylons that one list decides for, so it could never be chosen there. When
        /// left and right can be armed separately each has its own list, and a weapon that only hits the other side stays.
        /// </summary>
        internal static bool NeverFits(Entry entry, HardpointSet set, WeaponMount mount)
        {
            if (entry.warnOnly || !Plugin.BlockTouching.Value || !Library.Offered || !MeshReader.Possible || GameManager.gameState == GameState.Editor
                || set.hardpoints.Count < 2)
                return false;
            if (Impossible.TryGetValue((entry, mount, set.hardpoints.Count), out bool never))
                return never;
            // The aircraft on show may have its wings folded, so go by its prefab where that has the same pylons in one set.
            HardpointSet usual = PrefabOf(entry)?.hardpointSets.FirstOrDefault(s => s?.weaponOptions == entry.list);
            List<Matrix4x4> spots = Spots(usual != null && usual.hardpoints.Count == set.hardpoints.Count ? usual : set);
            for (int i = 0; i < spots.Count && !never; i++)
                for (int j = i + 1; j < spots.Count && !never; j++)
                    never = Clash(mount, spots[i], mount, spots[j]);
            return Impossible[(entry, mount, set.hardpoints.Count)] = never;
        }

        private static readonly Dictionary<(Entry, WeaponMount), bool> Overflowing = new Dictionary<(Entry, WeaponMount), bool>();

        /// <summary>
        /// Whether a weapon in one bay goes through everything that was made for another one. Then it doesn't really fit its own,
        /// and it would cost the player the whole other bay. On wings, big weapons of the aircraft's own do that too.
        /// </summary>
        internal static bool Overflows(Entry entry, WeaponMount mount)
        {
            if (entry.warnOnly || !Plugin.BlockTouching.Value || !Library.Offered || !MeshReader.Possible || GameManager.gameState == GameState.Editor)
                return false;
            if (Overflowing.TryGetValue((entry, mount), out bool known))
                return known;
            HardpointSet[] sets = PrefabOf(entry)?.hardpointSets;
            int index = sets == null ? -1 : Array.FindIndex(sets, s => s?.weaponOptions == entry.list);
            return Overflowing[(entry, mount)] = index >= 0 && IsBay(sets[index]) && sets.Where((other, i) =>
            {
                if (i == index || !IsBay(other) || Excludes(other, index) || Excludes(sets[index], i))
                    return false;
                List<WeaponMount> made = (Library.Find(other)?.original ?? other.weaponOptions).Where(m => m != null).ToList();
                return made.Count > 0 && made.All(m => Spots(sets[index]).Any(p => Spots(other).Any(q => Clash(mount, p, m, q))));
            }).Any();
        }

        private static bool IsBay(HardpointSet set) => set?.hardpoints!=null && set.weaponOptions!=null && set.hardpoints.Any(h => h!=null && h.bayDoors != null && h.bayDoors.Any(d => d != null));

        private static List<Matrix4x4> Spots(HardpointSet set) =>
            set.hardpoints.Where(h => h!=null && h.transform != null).Select(h => h.transform.localToWorldMatrix).ToList();

        private static WeaponManager PrefabOf(Entry entry) =>
            Encyclopedia.i.aircraft.FirstOrDefault(a => a.jsonKey == entry.craftKey)?.unitPrefab.GetComponentInChildren<WeaponManager>(true);

        internal static bool Clash(WeaponMount a, Matrix4x4 placeA, WeaponMount b, Matrix4x4 placeB)
        {
            Store first = StoreOf(a), second = StoreOf(b);
            if (first == null || second == null)
                return false;
            Matrix4x4 across = placeB.inverse * placeA;
            if(!Boxes.Touch(across, first.low, first.high, second.low, second.high))return false;
            try {return ShapeOf(first).Clash(ShapeOf(second), across)>Tolerated;}
            catch(InvalidOperationException){return true;}
        }

        internal static void Reset()
        {
            ByMount.Clear();Shapes.Clear();Impossible.Clear();Overflowing.Clear();
        }

        private static Store StoreOf(WeaponMount mount)
        {
            if (ByMount.Count == 0)
                foreach (Store store in Library.Stores)
                    ByMount[store.mount] = store;
            return ByMount.TryGetValue(mount, out Store found) && found.parts.Count > 0 && !mount.Cargo ? found : null;
        }

        private static Shape ShapeOf(Store store)
        {
            if (!Shapes.TryGetValue(store, out Shape shape))
                Shapes[store] = shape = ClipCheck.ReadShape(store);
            return shape;
        }
    }
}
