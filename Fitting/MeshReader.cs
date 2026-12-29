// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ULRML.Fit
{
    /// <summary>The triangles of a mesh, three points each. Most of the game's meshes only exist on the graphics card, so they are copied back from there.</summary>
    internal static class MeshReader
    {
        private static readonly Dictionary<Mesh, Vector3[]> Known = new Dictionary<Mesh, Vector3[]>();

        internal static bool Possible => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        internal static void Forget() => Known.Clear();

        internal static Vector3[] Triangles(Mesh mesh)
        {
            if (Known.TryGetValue(mesh, out Vector3[] triangles))
                return triangles;
            try
            {
                triangles = Read(mesh);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't read the shape of {mesh.name}: {e.Message}");
                triangles = Array.Empty<Vector3>();
            }
            return Known[mesh] = triangles;
        }

        private static Vector3[] Read(Mesh mesh)
        {
            Vector3[] points = mesh.isReadable ? mesh.vertices : Points(mesh);
            byte[] raw = null;
            bool wide = mesh.indexFormat == IndexFormat.UInt32;
            if (!mesh.isReadable)
                using (GraphicsBuffer buffer = mesh.GetIndexBuffer())
                    buffer.GetData(raw = new byte[buffer.count * buffer.stride]);

            List<Vector3> result = new List<Vector3>();
            for (int part = 0; part < mesh.subMeshCount; part++)
            {
                SubMeshDescriptor sub = mesh.GetSubMesh(part);
                if (sub.topology != MeshTopology.Triangles)
                    continue;
                if (raw == null)
                {
                    foreach (int index in mesh.GetTriangles(part))
                        result.Add(points[index]);
                    continue;
                }
                for (int i = sub.indexStart; i < sub.indexStart + sub.indexCount; i++)
                    result.Add(points[sub.baseVertex + (wide ? BitConverter.ToInt32(raw, i * 4) : BitConverter.ToUInt16(raw, i * 2))]);
            }
            return result.ToArray();
        }

        private static Vector3[] Points(Mesh mesh)
        {
            VertexAttributeFormat format = mesh.GetVertexAttributeFormat(VertexAttribute.Position);
            int offset = mesh.GetVertexAttributeOffset(VertexAttribute.Position);
            Vector3[] points = new Vector3[mesh.vertexCount];
            using (GraphicsBuffer buffer = mesh.GetVertexBuffer(mesh.GetVertexAttributeStream(VertexAttribute.Position)))
            {
                byte[] raw = new byte[buffer.count * buffer.stride];
                buffer.GetData(raw);
                for (int i = 0; i < points.Length; i++)
                {
                    int at = i * buffer.stride + offset;
                    if (format == VertexAttributeFormat.Float32)
                        points[i] = new Vector3(BitConverter.ToSingle(raw, at), BitConverter.ToSingle(raw, at + 4), BitConverter.ToSingle(raw, at + 8));
                    else if (format == VertexAttributeFormat.Float16)
                        points[i] = new Vector3(Half(raw, at), Half(raw, at + 2), Half(raw, at + 4));
                    else
                        throw new NotSupportedException("vertex format " + format);
                }
            }
            return points;
        }

        private static float Half(byte[] raw, int at) => Mathf.HalfToFloat(BitConverter.ToUInt16(raw, at));
    }
}
