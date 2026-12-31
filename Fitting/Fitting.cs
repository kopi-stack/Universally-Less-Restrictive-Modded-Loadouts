// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>What the rules need to know about a weapon mount.</summary>
    internal class Store
    {
        internal WeaponMount mount;
        internal string key, name, type, print, previous;
        internal bool special, nuclear, bomb;
        /// <summary>Whether any aircraft carries it in a bay with doors, or outside one.</summary>
        internal bool usedInside, usedOutside;
        /// <summary>Whether it hangs on a normal pylon or in a normal bay somewhere, next to missiles and bombs.</summary>
        internal bool usedAsStore;
        /// <summary>Whether it is one of only one or two missiles that some small rail or bay takes. It may then go in others like that.</summary>
        internal bool usedAlone;
        /// <summary>Whether any aircraft carries it away from its centreline, on a wing or a pair of fuselage pylons.</summary>
        internal bool usedOffCentre;
        /// <summary>
        /// A turret, or something without a weapon in it. Most of those are part of one aircraft, such as nose turrets and
        /// inside tanks, but some are pods for any pylon, such as flare and ECM pods.
        /// </summary>
        internal bool turret, unarmed, pod;
        internal int uses;
        internal float mass;
        internal Vector3 low, high;
        internal HashSet<int> launch = new HashSet<int>();
        internal List<(Mesh mesh, Matrix4x4 place)> parts;

        internal string Group => name + "|" + mount.ammo;
    }

    /// <summary>One hardpoint set of one aircraft, with the weapons its maker chose.</summary>
    internal class Slot
    {
        internal AircraftDefinition craft;
        internal string craftKey, print, previous;
        internal int index;
        internal HardpointSet set;
        internal List<Store> approved;
        internal bool inside;
        /// <summary>Mounted on its side or upside down, as on most wingtips.</summary>
        internal bool sideways;
        /// <summary>The examples for what else fits. A pod says little about missiles and bombs.</summary>
        internal List<Store> usual => approved.Where(s => !s.special && !s.unarmed).ToList();
    }

    /// <summary>
    /// Decides what goes where. The makers' own weapon lists are the guide: they show how much room there is, which kind of
    /// mount belongs, and how far weapons may touch the aircraft.
    /// </summary>
    internal static class Fitting
    {
        /// <summary>Raise this when the shape check changes, so that saved results are thrown away.</summary>
        internal const int Rules = 7;

        /// <summary>How far from the middle still counts as the middle.</summary>
        private const float Centre = 0.1f;
        private const float ExtraRoom = 0.1f;
        private const float ExtraMass = 1.25f;
        /// <summary>With fewer weapons than this there is too little to go by, except for missiles of the same kind.</summary>
        internal const int EnoughToJudge = 3;

        /// <summary>
        /// Weapons that the rules of thumb leave out, because the aircraft has nothing like them or they are a little longer, but
        /// that belong there all the same. They still have to pass the shape check.
        /// </summary>
        private static readonly Dictionary<string, HashSet<string>> AlsoTry = new Dictionary<string, HashSet<string>>
        {
            ["Aryx_MiG-15"] = new HashSet<string>
                { "P_FlarePod1", "Aryx_ExternalFlareLauncher16", "Aryx_ExternalFlareLauncher32", "Aryx_ExternalTargetingPod" }
        };

        internal static List<Store> Stores(IEnumerable<WeaponMount> mounts) =>
            mounts.Where(m => m != null && m.prefab != null && !string.IsNullOrEmpty(m.jsonKey)).Distinct().Select(Measure).ToList();

        internal static Store Measure(WeaponMount mount)
        {
            GameObject prefab = mount.prefab;
            Weapon[] weapons = prefab.GetComponentsInChildren<Weapon>(true);
            Store store = new Store
            {
                mount = mount, key = mount.jsonKey, name = mount.info != null ? mount.info.weaponName ?? "" : "",
                type = weapons.Length > 0 ? weapons[0].GetType().Name : "", nuclear = mount.info != null && mount.info.nuclear,
                bomb = mount.info != null && (mount.info.bomb || mount.info.glideBomb),
                mass = Mathf.Max(mount.mass, mount.emptyMass)
            };
            foreach (MountedMissile missile in weapons.OfType<MountedMissile>())
                store.launch.Add((int)RailDirection(missile));

            Matrix4x4 toHardpoint = Matrix4x4.TRS(prefab.transform.localPosition, prefab.transform.localRotation, prefab.transform.localScale)
                * prefab.transform.worldToLocalMatrix;
            store.parts = Parts(prefab.transform, toHardpoint, null);
            store.print=Saved.WeaponKey(store);
            if(store.parts.Count>0 && !Saved.Bounds(store))
            {
                MeasureBounds(store);
                Saved.SaveBounds(store);
            }
            // The game can't mount a weapon that has no data. One aircraft mod has such a missile in a rack of three.
            store.special = store.parts.Count == 0 || weapons.Any(w => w.info == null) || mount.radar || mount.Cargo || mount.Troops
                || mount.tailHook || mount.slingloadHook || mount.countermeasure && weapons.Length > 0 || mount.GunAmmo
                || prefab.GetComponentInChildren<UnitPart>(true) != null
                || weapons.Any(w => w is MountedUnit || w is MountedJATO || w is MountedTroops || w is UnitCargo)
                || mount.NotAllowed(false);
            store.unarmed = weapons.Length == 0;
            store.turret = mount.turret || prefab.GetComponentInChildren<Turret>(true) != null;
            if(Saved.Migrating)store.previous = Saved.Print($"{store.key} {store.name} {mount.ammo} {store.low:F3} {store.high:F3} {Mathf.RoundToInt(store.mass)} {store.special} "
                + string.Join(";",store.parts.Select(p=>p.mesh.vertexCount+"@"+p.place.ToString("F4"))));
            return store;
        }

        static void MeasureBounds(Store store)
        {
            store.low = Vector3.one * float.MaxValue;
            store.high = -store.low;
            foreach ((Mesh mesh, Matrix4x4 place) in store.parts)
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 side = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
                    Vector3 point = place.MultiplyPoint3x4(mesh.bounds.center + Vector3.Scale(mesh.bounds.extents, side));
                    store.low = Vector3.Min(store.low, point);
                    store.high = Vector3.Max(store.high, point);
                }
        }

        private static readonly AccessTools.FieldRef<MountedMissile, MountedMissile.RailDirection> RailDirection =
            AccessTools.FieldRefAccess<MountedMissile, MountedMissile.RailDirection>("railDirection");

        /// <summary>Everything visible under a transform.</summary>
        internal static List<(Mesh, Matrix4x4)> Parts(Transform root, Matrix4x4 toWanted, ICollection<Renderer> except)
        {
            return Visible(root, root, except).Select(v => (v.mesh, toWanted * v.holder.localToWorldMatrix * v.place)).ToList();
        }

        /// <summary>
        /// The visible meshes of an aircraft or weapon that hang from one of its parts, with what holds each and where on it. A mesh
        /// with bones, such as some landing gear, is where its bones are, not where the object itself is.
        /// </summary>
        internal static List<(Mesh mesh, Renderer renderer, Transform holder, Matrix4x4 place)> Visible(Transform root, Transform from, ICollection<Renderer> except)
        {
            List<(Mesh, Renderer, Transform, Matrix4x4)> parts = new List<(Mesh, Renderer, Transform, Matrix4x4)>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || except != null && except.Contains(renderer) || !Shown(renderer.transform, root))
                    continue;
                if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null && skinned.bones.Length > 0
                    && skinned.sharedMesh.bindposes.Length == skinned.bones.Length)
                {
                    int bone = Array.FindIndex(skinned.bones, b => b != null && b.IsChildOf(from));
                    if (bone >= 0)
                        parts.Add((skinned.sharedMesh, renderer, skinned.bones[bone], skinned.sharedMesh.bindposes[bone]));
                    continue;
                }
                if (!renderer.transform.IsChildOf(from))
                    continue;
                Mesh mesh = renderer is SkinnedMeshRenderer plain ? plain.sharedMesh
                    : renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh != null)
                    parts.Add((mesh, renderer, renderer.transform, Matrix4x4.identity));
            }
            return parts;
        }

        private static bool Shown(Transform part, Transform root)
        {
            for (; part != root && part != null; part = part.parent)
                if (!part.gameObject.activeSelf)
                    return false;
            return true;
        }

        internal static List<Slot> Slots(IEnumerable<AircraftDefinition> aircraft, List<Store> stores)
        {
            Dictionary<WeaponMount, Store> byMount = stores.ToDictionary(s => s.mount);
            List<Slot> slots = new List<Slot>();
            foreach (AircraftDefinition craft in aircraft)
            {
                if (craft == null || String.IsNullOrEmpty(craft.jsonKey))
                    continue;
                WeaponManager weapons = craft != null && craft.unitPrefab != null ? craft.unitPrefab.GetComponentInChildren<WeaponManager>(true) : null;
                if (weapons == null || weapons.hardpointSets == null)
                    continue;
                for (int i = 0; i < weapons.hardpointSets.Length; i++)
                {
                    HardpointSet set = weapons.hardpointSets[i];
                    if(set?.weaponOptions==null || set.hardpoints==null || set.hardpoints.Any(h=>h==null))continue;
                    slots.Add(new Slot
                    {
                        craft = craft, craftKey = craft.jsonKey, index = i, set = set,
                        approved = set.weaponOptions.Where(w => w != null && byMount.ContainsKey(w)).Distinct().Select(w => byMount[w]).ToList(),
                        inside = ULRML.Rules.Any((set.name??"").ToLowerInvariant(),"bay","internal","recess") || set.hardpoints.Any(h => h.bayDoors != null && h.bayDoors.Any(d => d != null)),
                        sideways = set.hardpoints.Any(h => h.transform != null && Vector3.Angle(h.transform.up, craft.unitPrefab.transform.up) > 45)
                    });
                }
            }
            foreach (Slot slot in slots)
            {
                bool among = slot.approved.Count(s => s.type == nameof(MountedMissile)) >= EnoughToJudge;
                bool alone=OnlyMissiles(slot);
                bool off=slot.set.hardpoints.Any(h => h.transform != null &&
                    Mathf.Abs(slot.craft.unitPrefab.transform.InverseTransformPoint(h.transform.position).x) > Centre);
                foreach (Store store in slot.approved)
                {
                    store.uses++;
                    if (slot.inside)
                        store.usedInside = true;
                    else
                        store.usedOutside = true;
                    store.usedAlone |= alone;
                    if (among)
                        store.usedAsStore = true;
                    if (off)
                    {
                        store.usedOffCentre = true;
                        if (among && !slot.inside)
                            store.pod = store.turret || store.unarmed;
                    }
                }
            }
            foreach (Store store in stores)
                store.special |= (store.turret || store.unarmed) && !store.pod;
            // Some bays have no doors of their own.
            foreach (Slot slot in slots)
                if (!slot.inside && slot.usual.Count > 0 && slot.usual.Count(s => s.usedInside) * 2 > slot.usual.Count)
                    slot.inside = true;
            return slots;
        }
        internal static void LegacyKeys(List<Slot> craft)
        {
            if(!Saved.CanImport(craft[0].craft) || craft.Any(s=>s.approved.Any(a=>!Saved.CanImport(a.mount))))return;
            string print = Saved.Print(craft[0].craftKey + string.Join(";", craft.Select(s => $"{s.set.name}:{string.Join(",", s.approved.Select(a => a.previous))}:"
                + string.Join(",", s.set.hardpoints.Select(h => h.transform == null ? "" : (s.craft.unitPrefab.transform.worldToLocalMatrix*h.transform.localToWorldMatrix).ToString("F4")))))
                + craft[0].craft.unitPrefab.GetComponentsInChildren<MeshFilter>(true).Sum(m => m.sharedMesh == null ? 0L : m.sharedMesh.vertexCount));
            foreach (Slot slot in craft)slot.previous=print;
        }

        internal static bool CanJudge(Slot slot) => (slot.usual.Count >= EnoughToJudge || OnlyMissiles(slot))
            && slot.set.hardpoints.Count > 0 && slot.set.hardpoints.All(h => h.transform != null);

        /// <summary>
        /// A rail or small bay for one or two missiles, such as many wingtips. That is enough to go by for more of the same: what
        /// they are for, how big and heavy they are and how they are held. Bays that also take cargo are something else.
        /// </summary>
        private static bool OnlyMissiles(Slot slot) => slot.approved.Count > 0 && slot.approved.Count < EnoughToJudge
            && slot.approved.All(s => !s.special && s.type == nameof(MountedMissile) && !s.bomb);

        private static bool AgainstAircraft(Store store) =>
            store.mount.info != null && store.mount.info.effectiveness.antiAir > store.mount.info.effectiveness.antiSurface;

        /// <summary>Everything that can be told without looking at shapes. Returns why a weapon doesn't belong, or null if it does.</summary>
        internal static string Reject(Store store, Slot slot, List<Store> guide, List<Slot> craftSlots)
        {
            if (store.special)
                return "special";
            if (!store.usedAsStore && !(store.usedAlone && guide.Count < EnoughToJudge))
                return "not a normal store";
            // Guns that only go under the middle of an aircraft are shaped to lie against its belly, not to hang from a pylon.
            if (store.type == nameof(Gun) && !store.usedInside && !store.usedOffCentre)
                return "belly gun";
            if (slot.inside ? !store.usedInside : !store.usedOutside)
                return "wrong kind of mount";
            if (AlsoTry.TryGetValue(slot.craftKey, out HashSet<string> wanted) && wanted.Contains(store.key))
                return null;
            // With so little to go by, only missiles that do the same, or a single one that is no bigger a load than what is there.
            // The Q-4D takes either an IRM-S2 or an AGM-48 in one small bay.
            if (guide.Count < EnoughToJudge && (store.type != nameof(MountedMissile) || store.bomb
                || !guide.Any(s => AgainstAircraft(s) == AgainstAircraft(store)) && (store.mount.ammo != 1 || store.mass > guide.Min(s => s.mass))))
                return "for something else";
            bool strict = slot.inside || slot.sideways, known = guide.Any(s => s.type == store.type);
            if (!known && strict)
                return "type not used in this place";
            if (!known && !store.unarmed && store.type != nameof(MountedMissile) && store.type != nameof(Gun)
                && !craftSlots.Any(s => s.approved.Any(a => a.type == store.type)))
                return "type not used on this aircraft";
            if (slot.sideways && store.bomb && guide.Count(s => s.bomb) * 3 < guide.Count)
                return "bomb on its side";
            if (strict && store.launch.Any(d => !guide.Any(s => s.launch.Contains(d))))
                return "launch direction";
            if (store.nuclear && !craftSlots.Any(s => s.approved.Any(a => a.nuclear)))
                return "nuclear";
            if (store.mass > guide.Max(s => s.mass) * ExtraMass)
                return "too heavy";
            return Size(store,guide);
        }

        internal static string Size(Store store,List<Store> guide)
        {
            return Size(store,Low(guide),High(guide));
        }
        internal static string Size(Store store,Vector3 guideLow,Vector3 guideHigh)
        {
            Vector3 room = Vector3.one * ExtraRoom, low = guideLow - room, high = guideHigh + room;
            for (int axis = 0; axis < 3; axis++)
                if (store.low[axis] < low[axis] || store.high[axis] > high[axis])
                    return "too big";
            return null;
        }

        internal static Vector3 Low(IEnumerable<Store> stores) => stores.Select(s => s.low).Aggregate(Vector3.Min);
        internal static Vector3 High(IEnumerable<Store> stores) => stores.Select(s => s.high).Aggregate(Vector3.Max);

    }
}
