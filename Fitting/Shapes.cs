// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System.Collections.Generic;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>Triangles sorted into a grid of boxes, so that only nearby ones have to be looked at.</summary>
    internal class TriangleGrid
    {
        internal const float Box = 0.15f;

        private readonly Vector3[] points;
        /// <summary>The first and last corner of the box around each triangle.</summary>
        private readonly Vector3[] lows, highs;
        private readonly int[][] boxes;
        private readonly Vector3 low, high;
        private readonly int nx, ny, nz;

        internal bool Empty => points.Length == 0;

        internal TriangleGrid(IEnumerable<Vector3[]> shapes, Vector3 low, Vector3 high)
        {
            this.low = low;
            this.high = high;
            nx = Mathf.Max(1, Mathf.CeilToInt((high.x - low.x) / Box));
            ny = Mathf.Max(1, Mathf.CeilToInt((high.y - low.y) / Box));
            nz = Mathf.Max(1, Mathf.CeilToInt((high.z - low.z) / Box));
            List<Vector3> corners = new List<Vector3>(), from = new List<Vector3>(), to = new List<Vector3>();
            if(nx>1024 || ny>1024 || nz>1024 || (long)nx*ny*nz>1000000)
                throw new System.InvalidOperationException("Shape exceeds the fitting grid budget.");
            List<int>[] sorted = new List<int>[nx * ny * nz];
            foreach (Vector3[] shape in shapes)
                for (int i = 0; i + 2 < shape.Length; i += 3)
                {
                    Vector3 a = shape[i], b = shape[i + 1], c = shape[i + 2];
                    Vector3 least = Vector3.Min(a, Vector3.Min(b, c)), most = Vector3.Max(a, Vector3.Max(b, c));
                    if (most.x < low.x || most.y < low.y || most.z < low.z || least.x > high.x || least.y > high.y || least.z > high.z)
                        continue;
                    int id = corners.Count;
                    corners.Add(a);
                    corners.Add(b);
                    corners.Add(c);
                    from.Add(least);
                    to.Add(most);
                    int x1 = X(most.x), y1 = Y(most.y), z1 = Z(most.z);
                    for (int x = X(least.x); x <= x1; x++)
                        for (int y = Y(least.y); y <= y1; y++)
                            for (int z = Z(least.z); z <= z1; z++)
                            {
                                int box = (x * ny + y) * nz + z;
                                (sorted[box] ?? (sorted[box] = new List<int>())).Add(id);
                            }
                }
            points = corners.ToArray();
            lows = from.ToArray();
            highs = to.ToArray();
            boxes = new int[sorted.Length][];
            for (int i = 0; i < sorted.Length; i++)
                boxes[i] = sorted[i]?.ToArray();
        }

        private int X(float x) => At(x - low.x, nx);
        private int Y(float y) => At(y - low.y, ny);
        private int Z(float z) => At(z - low.z, nz);

        private static int At(float distance, int count)
        {
            int box = (int)(distance / Box);
            return box < 0 ? 0 : box >= count ? count - 1 : box;
        }

        /// <summary>Adds the places where a line goes through one of the triangles.</summary>
        internal void Crossings(Vector3 from, Vector3 to, HashSet<Vector3Int> found)
        {
            float lx = from.x < to.x ? from.x : to.x, hx = from.x < to.x ? to.x : from.x, ly = from.y < to.y ? from.y : to.y,
                hy = from.y < to.y ? to.y : from.y, lz = from.z < to.z ? from.z : to.z, hz = from.z < to.z ? to.z : from.z;
            if (hx < low.x || hy < low.y || hz < low.z || lx > high.x || ly > high.y || lz > high.z)
                return;
            int x1 = X(hx), y0 = Y(ly), y1 = Y(hy), z0 = Z(lz), z1 = Z(hz);
            float dx = to.x - from.x, dy = to.y - from.y, dz = to.z - from.z;
            for (int x = X(lx); x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                    {
                        int[] ids = boxes[(x * ny + y) * nz + z];
                        if (ids == null)
                            continue;
                        foreach (int id in ids)
                        {
                            Vector3 least = lows[id / 3], most = highs[id / 3];
                            if (hx < least.x || lx > most.x || hy < least.y || ly > most.y || hz < least.z || lz > most.z)
                                continue;
                            Vector3 a = points[id], b = points[id + 1], c = points[id + 2];
                            float abx = b.x - a.x, aby = b.y - a.y, abz = b.z - a.z, acx = c.x - a.x, acy = c.y - a.y, acz = c.z - a.z;
                            float px = dy * acz - dz * acy, py = dz * acx - dx * acz, pz = dx * acy - dy * acx;
                            float det = abx * px + aby * py + abz * pz;
                            if (det > -1e-12f && det < 1e-12f)
                                continue;
                            float sx = from.x - a.x, sy = from.y - a.y, sz = from.z - a.z;
                            float u = (sx * px + sy * py + sz * pz) / det;
                            if (u < 0 || u > 1)
                                continue;
                            float qx = sy * abz - sz * aby, qy = sz * abx - sx * abz, qz = sx * aby - sy * abx;
                            float v = (dx * qx + dy * qy + dz * qz) / det;
                            if (v < 0 || u + v > 1)
                                continue;
                            float t = (acx * qx + acy * qy + acz * qz) / det;
                            if (t >= 0 && t <= 1)
                                found.Add(Place(new Vector3(from.x + dx * t, from.y + dy * t, from.z + dz * t)));
                        }
                    }
        }

        /// <summary>
        /// Adds the places where an edge of one of these triangles goes through the other shape. A thin strut can pass through the
        /// middle of a missile without any edge of the missile touching it.
        /// </summary>
        internal void CrossingsInto(TriangleGrid other, HashSet<Vector3Int> found)
        {
            Vector3 least = other.low, most = other.high;
            for (int i = 0; i < lows.Length; i++)
            {
                Vector3 from = lows[i], to = highs[i];
                if (to.x < least.x || from.x > most.x || to.y < least.y || from.y > most.y || to.z < least.z || from.z > most.z)
                    continue;
                other.Crossings(points[i * 3], points[i * 3 + 1], found);
                other.Crossings(points[i * 3 + 1], points[i * 3 + 2], found);
                other.Crossings(points[i * 3 + 2], points[i * 3], found);
            }
        }

        /// <summary>Distance to the nearest triangle, or the limit if there is none that close.</summary>
        internal float Distance(Vector3 point, float limit)
        {
            float best = limit * limit;
            int x1 = X(point.x + limit), y1 = Y(point.y + limit), z1 = Z(point.z + limit);
            for (int x = X(point.x - limit); x <= x1; x++)
                for (int y = Y(point.y - limit); y <= y1; y++)
                    for (int z = Z(point.z - limit); z <= z1; z++)
                        if (boxes[(x * ny + y) * nz + z] is int[] ids)
                            foreach (int id in ids)
                                best = Mathf.Min(best, (Nearest(point, points[id], points[id + 1], points[id + 2]) - point).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        internal const float PlaceSize = 0.1f;

        internal static Vector3Int Place(Vector3 point) => Vector3Int.FloorToInt(point / PlaceSize);

        private static Vector3 Nearest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0)
                return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3)
                return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0)
                return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6)
                return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0)
                return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
                return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
            float sum = 1 / (va + vb + vc);
            return a + ab * (vb * sum) + ac * (vc * sum);
        }
    }
}
