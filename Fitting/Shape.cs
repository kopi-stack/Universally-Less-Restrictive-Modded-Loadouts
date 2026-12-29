// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>The shape of a weapon mount, as it hangs from its hardpoint.</summary>
    internal class Shape
    {
        private const int MostTriangles = 1500;

        internal readonly Vector3[] triangles;
        internal readonly Vector3 low, high;
        private readonly Lazy<TriangleGrid> grid;

        internal TriangleGrid Grid => grid.Value;
        /// <summary>Very detailed shapes don't need every triangle looked at.</summary>
        internal int Step => Mathf.Max(1, triangles.Length / 3 / MostTriangles) * 3;

        internal Shape(Vector3[] triangles, Vector3 low, Vector3 high)
        {
            this.triangles = triangles;
            this.low = low;
            this.high = high;
            grid = new Lazy<TriangleGrid>(() => new TriangleGrid(new[] { triangles }, low, high));
        }

        /// <summary>In how many 10 cm places two weapons go through each other. The matrix leads from this one's hardpoint to the other's.</summary>
        internal int Clash(Shape other, Matrix4x4 toOther)
        {
            int places = Crossings(other, toOther);
            // Two of the same thing in exactly the same spot have nothing crossing: every surface lies on its twin.
            return other == this ? Mathf.Max(places, Crossings(other, Matrix4x4.Translate(new Vector3(0.013f, 0.007f, 0.011f)) * toOther)) : places;
        }

        private int Crossings(Shape other, Matrix4x4 toOther)
        {
            if (!Boxes.Touch(toOther, low, high, other.low, other.high) || !Boxes.Touch(toOther.inverse, other.low, other.high, low, high))
                return 0;
            HashSet<Vector3Int> places = new HashSet<Vector3Int>();
            Edges(this, other, toOther, places);
            HashSet<Vector3Int> back = new HashSet<Vector3Int>();
            Edges(other, this, toOther.inverse, back);
            return Mathf.Max(places.Count, back.Count);
        }

        private static void Edges(Shape from, Shape into, Matrix4x4 place, HashSet<Vector3Int> places)
        {
            for (int i = 0; i + 2 < from.triangles.Length; i += from.Step)
            {
                Vector3 a = place.MultiplyPoint3x4(from.triangles[i]), b = place.MultiplyPoint3x4(from.triangles[i + 1]),
                    c = place.MultiplyPoint3x4(from.triangles[i + 2]);
                Vector3 low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
                if (low.x > into.high.x || low.y > into.high.y || low.z > into.high.z || high.x < into.low.x || high.y < into.low.y || high.z < into.low.z)
                    continue;
                into.Grid.Crossings(a, b, places);
                into.Grid.Crossings(b, c, places);
                into.Grid.Crossings(c, a, places);
            }
        }
    }

    internal static class Boxes
    {
        internal static Vector3[] Move(Vector3[] points, Matrix4x4 place)
        {
            Vector3[] moved = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
                moved[i] = place.MultiplyPoint3x4(points[i]);
            return moved;
        }

        /// <summary>Whether a box, moved by a matrix, comes near another one.</summary>
        internal static bool Touch(Matrix4x4 place, Vector3 low, Vector3 high, Vector3 otherLow, Vector3 otherHigh)
        {
            Vector3 middle = place.MultiplyPoint3x4((low + high) / 2), half = (high - low) / 2;
            for (int axis = 0; axis < 3; axis++)
            {
                float reach = Mathf.Abs(place[axis, 0]) * half.x + Mathf.Abs(place[axis, 1]) * half.y + Mathf.Abs(place[axis, 2]) * half.z;
                if (middle[axis] + reach < otherLow[axis] || middle[axis] - reach > otherHigh[axis])
                    return false;
            }
            return true;
        }
    }
}
