using System.Collections.Generic;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor.Tests
{
    public static class TestMeshes
    {
        public static Mesh Triangle()
        {
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0) };
            mesh.triangles = new[] { 0, 1, 2 };
            return mesh;
        }

        public static Mesh Grid(int cells, float size)
        {
            var row = cells + 1;
            var vertices = new Vector3[row * row];
            for (var y = 0; y < row; y++)
            {
                for (var x = 0; x < row; x++)
                {
                    vertices[y * row + x] = new Vector3(x * size / cells, y * size / cells, 0);
                }
            }
            var triangles = new int[cells * cells * 6];
            var t = 0;
            for (var y = 0; y < cells; y++)
            {
                for (var x = 0; x < cells; x++)
                {
                    var v00 = y * row + x;
                    var v10 = v00 + 1;
                    var v01 = v00 + row;
                    var v11 = v01 + 1;
                    triangles[t++] = v00;
                    triangles[t++] = v10;
                    triangles[t++] = v11;
                    triangles[t++] = v00;
                    triangles[t++] = v11;
                    triangles[t++] = v01;
                }
            }
            var mesh = new Mesh();
            mesh.indexFormat = vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            return mesh;
        }

        public static Mesh SeamQuad()
        {
            var mesh = new Mesh();
            mesh.vertices = new[]
            {
                new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0),
                new Vector3(0, 0, 0), new Vector3(1, 1, 0),
            };
            mesh.triangles = new[] { 0, 1, 2, 4, 5, 3 };
            return mesh;
        }

        public static float TotalArea(Mesh m)
        {
            var vertices = m.vertices;
            var indices = MeshEdgeSplitter.CollectTriangleIndices(m);
            var area = 0f;
            for (var i = 0; i < indices.Count; i += 3)
            {
                var a = vertices[indices[i]];
                area += Vector3.Cross(vertices[indices[i + 1]] - a, vertices[indices[i + 2]] - a).magnitude * 0.5f;
            }
            return area;
        }

        public static List<Edge> TriangleEdges(Mesh m)
        {
            var indices = MeshEdgeSplitter.CollectTriangleIndices(m);
            var edges = new HashSet<Edge>();
            for (var i = 0; i < indices.Count; i += 3)
            {
                edges.Add(new Edge(indices[i], indices[i + 1]));
                edges.Add(new Edge(indices[i + 1], indices[i + 2]));
                edges.Add(new Edge(indices[i + 2], indices[i]));
            }
            return new List<Edge>(edges);
        }
    }
}
