// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>
    /// Holds weapons against the shape of the aircraft. The makers' own weapons often touch it a little, so what counts is
    /// touching it where none of those do, or hanging further away from it than any of them.
    /// </summary>
    internal class ClipCheck
    {
        private const float Margin = 0.3f;
        /// <summary>How many 10 cm places may be touched that no approved weapon touches.</summary>
        private const int NewTouches = 1;
        private const float GapLimit = 0.15f;
        private const float ExtraGap = 0.02f;

        /// <summary>The visible parts of an aircraft, without the pylons that only appear with a weapon.</summary>
        internal class Craft
        {
            internal readonly List<Part> parts = new List<Part>();
        }

        internal class Part
        {
            internal Vector3[] triangles;
            internal Vector3 low, high;
            internal Matrix4x4 place;
            /// <summary>What moves in this copy of the part, or null for the parked one.</summary>
            internal ICollection<Transform> moved;
        }

        private class Point
        {
            internal Matrix4x4 toHere;
            internal HashSet<Transform> above;
            internal List<(bool cargo, WeaponMount mount, Vector3[] triangles, Matrix4x4 place)> pylons;
            internal TriangleGrid grid;
            internal TriangleGrid[] pylonGrids;
        }

        private class Touch
        {
            internal readonly List<HashSet<Vector3Int>> places = new List<HashSet<Vector3Int>>();
            internal float gap;
        }

        private readonly Craft craft;
        private readonly bool inside;
        private readonly List<Point> points = new List<Point>();
        private readonly Dictionary<Store, Touch> known = new Dictionary<Store, Touch>();
        private readonly Dictionary<Store, Shape> shapes;

        // ---- on the main thread, where the game's objects can be used ----

        internal static Craft ReadCraft(AircraftDefinition definition)
        {
            Transform root = definition.unitPrefab.transform;
            HashSet<Renderer> pylons = new HashSet<Renderer>();
            foreach (HardpointSet set in definition.unitPrefab.GetComponentInChildren<WeaponManager>(true).hardpointSets)
                foreach (Hardpoint hardpoint in (set?.hardpoints ?? new List<Hardpoint>()).Where(h=>h!=null))
                {
                    pylons.UnionWith(PylonsOf(hardpoint).Select(p => p.renderer));
                    if (hardpoint.Plug != null)
                        pylons.Add(hardpoint.Plug);
                }
            Craft craft = new Craft();
            void Add(Mesh mesh, Matrix4x4 place, ICollection<Transform> moved) => craft.parts.Add(new Part
            {
                triangles = MeshReader.Triangles(mesh), low = mesh.bounds.min, high = mesh.bounds.max, place = place, moved = moved
            });
            foreach ((Mesh mesh, Matrix4x4 place) in Fitting.Parts(root, root.worldToLocalMatrix, pylons))
                Add(mesh, place, null);
            foreach (Moving.Pose pose in Moving.Poses(root))
            {
                HashSet<Renderer> done = new HashSet<Renderer>();
                foreach (Transform moved in pose.moved.Keys)
                    foreach ((Mesh mesh, Renderer renderer, Transform holder, Matrix4x4 place) in Fitting.Visible(root, moved, pylons))
                        if (done.Add(renderer))
                            Add(mesh, root.worldToLocalMatrix * pose.Place(holder, root) * place, pose.moved.Keys);
            }
            return craft;
        }

        internal static Shape ReadShape(Store store)
        {
            List<Vector3> all = new List<Vector3>();
            foreach ((Mesh mesh, Matrix4x4 place) in store.parts)
                all.AddRange(Boxes.Move(MeshReader.Triangles(mesh), place));
            return new Shape(all.ToArray(), store.low, store.high);
        }

        private static readonly Type PylonType = AccessTools.Inner(typeof(Hardpoint), "HardpointPylon");

        internal static IEnumerable<(bool cargo, WeaponMount mount, Renderer renderer)> PylonsOf(Hardpoint hardpoint)
        {
            if (!(AccessTools.Field(typeof(Hardpoint), "pylonOptions").GetValue(hardpoint) is IEnumerable options))
                yield break;
            foreach (object option in options)
                if (option != null && AccessTools.Field(PylonType, "renderer").GetValue(option) is Renderer renderer && renderer != null)
                    yield return ((bool)AccessTools.Field(PylonType, "cargo").GetValue(option),
                        AccessTools.Field(PylonType, "mount").GetValue(option) as WeaponMount, renderer);
        }

        internal ClipCheck(Slot slot, Craft craft, Dictionary<Store, Shape> shapes)
        {
            this.craft = craft;
            this.shapes = shapes;
            inside = slot.inside;
            Transform root = slot.craft.unitPrefab.transform;
            foreach (Hardpoint hardpoint in slot.set.hardpoints)
            {
                Point point = new Point
                {
                    toHere = hardpoint.transform.worldToLocalMatrix * root.localToWorldMatrix,
                    above = new HashSet<Transform>(hardpoint.transform.GetComponentsInParent<Transform>(true)),
                    pylons = new List<(bool, WeaponMount, Vector3[], Matrix4x4)>()
                };
                foreach ((bool cargo, WeaponMount mount, Renderer renderer) in PylonsOf(hardpoint))
                {
                    Mesh mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    point.pylons.Add((cargo, mount, mesh == null ? Array.Empty<Vector3>() : MeshReader.Triangles(mesh),
                        hardpoint.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix));
                }
                points.Add(point);
            }
        }

        // ---- on any thread ----

        /// <summary>Sorts the aircraft around this slot into grids big enough for all these weapons.</summary>
        internal void Prepare(IEnumerable<Store> stores)
        {
            List<Store> all = stores.ToList();
            Vector3 low = Fitting.Low(all) - Vector3.one * Margin, high = Fitting.High(all) + Vector3.one * Margin;
            foreach (Point point in points)
            {
                // A weapon on a moving part moves along with it.
                IEnumerable<Vector3[]> Around() => craft.parts.Where(p => p.moved == null || !p.moved.Any(point.above.Contains))
                    .Select(p => (part: p, place: point.toHere * p.place)).Where(p => Boxes.Touch(p.place, p.part.low, p.part.high, low, high))
                    .Select(p => Boxes.Move(p.part.triangles, p.place));
                point.grid = new TriangleGrid(Around(), low, high);
                point.pylonGrids = point.pylons.Select(p => new TriangleGrid(new[] { Boxes.Move(p.triangles, p.place) }, low, high)).ToArray();
            }
        }

        /// <summary>Why a weapon doesn't fit, going by the weapons in the guide, or null if it does.</summary>
        internal string Reject(Store store, List<Store> guide)
        {
            Touch touch = Of(store);
            for (int i = 0; i < points.Count; i++)
            {
                int extra = touch.places[i].Count(place => !guide.Any(g => Near(Of(g).places[i], place)));
                if (extra > NewTouches)
                    return "clips " + extra;
            }
            if (!inside && touch.gap > guide.Max(g => Of(g).gap) + ExtraGap)
                return $"gap {touch.gap:F2}";
            // A single example with a mount of its own says nothing about what would hold another weapon there.
            if (!inside && touch.gap >= GapLimit && guide.Count < Fitting.EnoughToJudge)
                return "hangs free";
            return null;
        }

        private static bool Near(HashSet<Vector3Int> places, Vector3Int place)
        {
            if (places.Count == 0)
                return false;
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (places.Contains(new Vector3Int(place.x + x, place.y + y, place.z + z)))
                            return true;
            return false;
        }

        private Touch Of(Store store)
        {
            if (known.TryGetValue(store, out Touch touch))
                return touch;
            touch = new Touch();
            Vector3[] shape = shapes[store].triangles;
            int step = shapes[store].Step;
            foreach (Point point in points)
            {
                TriangleGrid[] around = { point.grid, Pylon(point, store.mount) };
                HashSet<Vector3Int> places = new HashSet<Vector3Int>();
                float gap = GapLimit;
                foreach (TriangleGrid grid in around)
                {
                    if (grid == null || grid.Empty)
                        continue;
                    for (int i = 0; i + 2 < shape.Length; i += step)
                    {
                        grid.Crossings(shape[i], shape[i + 1], places);
                        grid.Crossings(shape[i + 1], shape[i + 2], places);
                        grid.Crossings(shape[i + 2], shape[i], places);
                    }
                    grid.CrossingsInto(shapes[store].Grid, places);
                    if (inside)
                        continue;
                    // Only the top can be what holds it.
                    for (int i = 0; i < shape.Length && gap > 0.005f && places.Count == 0; i++)
                        if (shape[i].y > store.high.y - 0.15f)
                            gap = Mathf.Min(gap, grid.Distance(shape[i], gap));
                }
                touch.places.Add(places);
                touch.gap = Mathf.Max(touch.gap, places.Count > 0 ? 0 : gap);
            }
            return known[store] = touch;
        }

        // The game shows the first pylon that is meant for the weapon.
        private static TriangleGrid Pylon(Point point, WeaponMount mount)
        {
            int shown = point.pylons.FindIndex(p => !p.cargo && (ReferenceEquals(p.mount, null) || ReferenceEquals(p.mount, mount)));
            return shown < 0 ? null : point.pylonGrids[shown];
        }
    }
}
