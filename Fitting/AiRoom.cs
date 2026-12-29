// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>
    /// Computer-controlled aircraft pick every weapon by itself. With added weapons in the lists, two next to each other may
    /// not fit, which players can't do in the menu. One of them is then swapped for something that does.
    /// </summary>
    [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons))]
    internal static class AiRoomPatch
    {
        private const int Tries = 12;

        // After other mods have emptied pylons that can't be used together.
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(WeaponManager __instance, Aircraft ___aircraft, Airbase parentAirbase, Loadout __result)
        {
            if (__result == null || ___aircraft == null || ___aircraft.definition == null || !Plugin.AiUsesAdded.Value || !Plugin.BlockTouching.Value
                || !Library.Offered || !MeshReader.Possible)
                return;
            // Places come from the prefab, where doors are shut and wings are out.
            Transform prefab = ___aircraft.definition.unitPrefab.transform;
            HardpointSet[] sets = prefab.GetComponentInChildren<WeaponManager>(true).hardpointSets;
            if (sets.Length != __instance.hardpointSets.Length)
                return;
            List<(WeaponMount mount, bool own, List<Matrix4x4> places)> kept = new List<(WeaponMount, bool, List<Matrix4x4>)>();
            for (int i = 0; i < sets.Length && i < __result.mounts.Count; i++)
            {
                WeaponMount mount = __result.mounts[i].WeaponMount;
                if (mount == null)
                    continue;
                Entry entry = Library.Find(sets[i]);
                bool Own(WeaponMount m) => entry == null || !entry.addedSet.Contains(m);
                List<Matrix4x4> places = sets[i].hardpoints.Where(h => h.transform != null)
                    .Select(h => prefab.worldToLocalMatrix * h.transform.localToWorldMatrix).ToList();
                bool HasRoom(WeaponMount m)
                {
                    bool own = Own(m);
                    if (kept.Any(k => !(own && k.own) && places.Any(p => k.places.Any(q => Neighbours.Clash(m, p, k.mount, q)))))
                        return false;
                    return own || !places.Where((p, a) => places.Skip(a + 1).Any(q => Neighbours.Clash(m, p, m, q))).Any();
                }

                if (!HasRoom(mount))
                {
                    mount = Others(__instance.hardpointSets[i], parentAirbase, ___aircraft).Take(Tries).FirstOrDefault(HasRoom);
                    __result.mounts[i] = mount == null ? Loadout.Mount.Empty : new Loadout.Mount(mount);
                }
                if (mount != null)
                    kept.Add((mount, Own(mount), places));
            }
        }

        /// <summary>
        /// What else the game would let it have, in random order. No nuclear weapons: the game has already worked out how many
        /// warheads this aircraft takes.
        /// </summary>
        private static List<WeaponMount> Others(HardpointSet set, Airbase airbase, Aircraft aircraft)
        {
            List<WeaponMount> all = new List<WeaponMount>();
            WeaponChecker.GetAvailableWeaponsNonAlloc(null, set, airbase, airbase != null ? airbase.CurrentHQ : aircraft.NetworkHQ, false, all);
            all.RemoveAll(m => m.Cargo || m.info != null && m.info.nuclear);
            return all.OrderBy(_ => Random.value).ToList();
        }
    }
}
