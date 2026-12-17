using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Narazaka.VRChat.MeshSubdivider.Editor.Tests
{
    public class MeshEdgeSplitterTests
    {
        const float Tolerance = 1e-5f;

        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in _created)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            _created.Clear();
        }

        Mesh Track(Mesh mesh)
        {
            _created.Add(mesh);
            return mesh;
        }

        SplitResult Split(Mesh mesh, ICollection<Edge> edges)
        {
            var result = MeshEdgeSplitter.Split(mesh, edges);
            Track(result.Mesh);
            return result;
        }

        static List<Edge> PartialGridEdges()
        {
            return new List<Edge> { new Edge(0, 1), new Edge(1, 4), new Edge(0, 4), new Edge(4, 5) };
        }

        static void AssertVector(Vector4 expected, Vector4 actual)
        {
            Assert.That(Vector4.Distance(expected, actual), Is.LessThan(Tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void AllEdgesSplit_SingleTriangle_Gives6Vertices4Triangles()
        {
            var mesh = Track(TestMeshes.Triangle());
            var result = Split(mesh, TestMeshes.TriangleEdges(mesh));

            Assert.AreEqual(6, result.Mesh.vertexCount);
            Assert.AreEqual(12, MeshEdgeSplitter.CollectTriangleIndices(result.Mesh).Count);
            Assert.AreEqual(3, result.OriginalVertexCount);
            Assert.AreEqual(3, result.NewVertexParents.Length);
        }

        [Test]
        public void PartialSplit_NoTJunction()
        {
            var mesh = Track(TestMeshes.Grid(2, 2f));
            var result = Split(mesh, PartialGridEdges());

            var splitEdges = new HashSet<Edge>(result.NewVertexParents.Select(p => new Edge(p.x, p.y)));
            Assert.AreEqual(4, splitEdges.Count);
            foreach (var edge in TestMeshes.TriangleEdges(result.Mesh))
            {
                Assert.IsFalse(splitEdges.Contains(edge), $"split edge {edge} remains");
            }

            var used = new HashSet<int>(MeshEdgeSplitter.CollectTriangleIndices(result.Mesh));
            for (var j = 0; j < result.NewVertexParents.Length; j++)
            {
                Assert.IsTrue(used.Contains(result.OriginalVertexCount + j), $"new vertex {j} unused");
            }
        }

        [Test]
        public void Area_IsPreserved()
        {
            var mesh = Track(TestMeshes.Grid(2, 2f));
            var result = Split(mesh, PartialGridEdges());

            Assert.AreEqual(TestMeshes.TotalArea(mesh), TestMeshes.TotalArea(result.Mesh), Tolerance);
        }

        [Test]
        public void Winding_IsPreserved()
        {
            var mesh = Track(TestMeshes.Grid(2, 2f));
            var result = Split(mesh, PartialGridEdges());

            var vertices = result.Mesh.vertices;
            var indices = MeshEdgeSplitter.CollectTriangleIndices(result.Mesh);
            for (var i = 0; i < indices.Count; i += 3)
            {
                var a = vertices[indices[i]];
                var b = vertices[indices[i + 1]];
                var c = vertices[indices[i + 2]];
                Assert.That(Vector3.Cross(b - a, c - a).z, Is.GreaterThan(0f), $"triangle {i / 3}");
            }
        }

        [Test]
        public void OriginalVertices_AreUnchanged()
        {
            var mesh = Track(TestMeshes.Grid(2, 2f));
            var vertices = mesh.vertices;
            mesh.normals = vertices.Select(v => new Vector3(v.x - 1, v.y - 1, 1).normalized).ToArray();
            mesh.uv = vertices.Select(v => new Vector2(v.x / 2, v.y / 2)).ToArray();
            var result = Split(mesh, PartialGridEdges());

            var n = result.OriginalVertexCount;
            Assert.AreEqual(mesh.vertexCount, n);
            Assert.AreEqual(n + result.NewVertexParents.Length, result.Mesh.vertexCount);
            var outVertices = result.Mesh.vertices;
            var outNormals = result.Mesh.normals;
            var outUv = result.Mesh.uv;
            var normals = mesh.normals;
            var uv = mesh.uv;
            for (var i = 0; i < n; i++)
            {
                Assert.IsTrue(vertices[i].Equals(outVertices[i]), $"position {i}");
                Assert.IsTrue(normals[i].Equals(outNormals[i]), $"normal {i}");
                Assert.IsTrue(uv[i].Equals(outUv[i]), $"uv {i}");
            }
            for (var j = 0; j < result.NewVertexParents.Length; j++)
            {
                var p = result.NewVertexParents[j];
                AssertVector((vertices[p.x] + vertices[p.y]) * 0.5f, outVertices[n + j]);
            }
        }

        [Test]
        public void Attributes_AreAveraged()
        {
            var mesh = Track(TestMeshes.Triangle());
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(0, 1) });
            mesh.SetUVs(1, new List<Vector3> { new Vector3(1, 2, 3), new Vector3(3, 4, 5), new Vector3(0, 0, 0) });
            mesh.SetUVs(3, new List<Vector4> { new Vector4(1, 2, 3, 4), new Vector4(5, 6, 7, 8), new Vector4(0, 0, 0, 0) });
            mesh.colors = new[] { new Color(1, 0, 0, 1), new Color(0, 1, 0, 0.5f), new Color(0, 0, 1, 1) };
            mesh.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(0, 1, 0, -1), new Vector4(1, 0, 0, -1) };
            mesh.normals = new[] { new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(0, 0, 1) };
            var dv50 = new[] { new Vector3(0.1f, 0, 0), new Vector3(0.3f, 0.2f, 0), Vector3.zero };
            var dn50 = new[] { new Vector3(0, 0.1f, 0), new Vector3(0, 0.3f, 0), Vector3.zero };
            var dt50 = new[] { new Vector3(0, 0, 0.2f), new Vector3(0, 0, 0.4f), Vector3.zero };
            var dv100 = new[] { new Vector3(0.2f, 0, 0), new Vector3(0.6f, 0.4f, 0), Vector3.zero };
            var dn100 = new[] { new Vector3(0, 0.2f, 0), new Vector3(0, 0.6f, 0), Vector3.zero };
            var dt100 = new[] { new Vector3(0, 0, 0.4f), new Vector3(0, 0, 0.8f), Vector3.zero };
            mesh.AddBlendShapeFrame("s", 50, dv50, dn50, dt50);
            mesh.AddBlendShapeFrame("s", 100, dv100, dn100, dt100);

            var result = Split(mesh, new[] { new Edge(0, 1) });
            var outMesh = result.Mesh;

            Assert.AreEqual(4, outMesh.vertexCount);
            Assert.AreEqual(new Vector2Int(0, 1), result.NewVertexParents[0]);
            const int nv = 3;

            var uv0 = new List<Vector2>();
            outMesh.GetUVs(0, uv0);
            AssertVector(new Vector2(0.5f, 0.25f), uv0[nv]);
            var uv1 = new List<Vector3>();
            outMesh.GetUVs(1, uv1);
            AssertVector(new Vector3(2, 3, 4), uv1[nv]);
            var uv3 = new List<Vector4>();
            outMesh.GetUVs(3, uv3);
            AssertVector(new Vector4(3, 4, 5, 6), uv3[nv]);
            Assert.AreEqual(2, outMesh.GetVertexAttributeDimension(VertexAttribute.TexCoord0));
            Assert.AreEqual(3, outMesh.GetVertexAttributeDimension(VertexAttribute.TexCoord1));
            Assert.AreEqual(4, outMesh.GetVertexAttributeDimension(VertexAttribute.TexCoord3));
            Assert.IsFalse(outMesh.HasVertexAttribute(VertexAttribute.TexCoord2));

            var color = outMesh.colors[nv];
            AssertVector(new Vector4(0.5f, 0.5f, 0, 0.75f), new Vector4(color.r, color.g, color.b, color.a));
            AssertVector(new Vector3(0.5f, 0, 0), outMesh.vertices[nv]);

            var normal = outMesh.normals[nv];
            AssertVector(new Vector3(1, 0, 1).normalized, normal);
            Assert.AreEqual(1f, normal.magnitude, Tolerance);
            var tangent = outMesh.tangents[nv];
            AssertVector(new Vector3(1, 1, 0).normalized, (Vector3)tangent);
            Assert.AreEqual(-1f, tangent.w);

            Assert.AreEqual(1, outMesh.blendShapeCount);
            Assert.AreEqual("s", outMesh.GetBlendShapeName(0));
            Assert.AreEqual(2, outMesh.GetBlendShapeFrameCount(0));
            Assert.AreEqual(50f, outMesh.GetBlendShapeFrameWeight(0, 0));
            Assert.AreEqual(100f, outMesh.GetBlendShapeFrameWeight(0, 1));
            var expected = new[] { (dv50, dn50, dt50), (dv100, dn100, dt100) };
            for (var f = 0; f < 2; f++)
            {
                var dv = new Vector3[4];
                var dn = new Vector3[4];
                var dt = new Vector3[4];
                outMesh.GetBlendShapeFrameVertices(0, f, dv, dn, dt);
                AssertVector((expected[f].Item1[0] + expected[f].Item1[1]) * 0.5f, dv[nv]);
                AssertVector((expected[f].Item2[0] + expected[f].Item2[1]) * 0.5f, dn[nv]);
                AssertVector((expected[f].Item3[0] + expected[f].Item3[1]) * 0.5f, dt[nv]);
            }
        }

        [Test]
        public void Colors32_KeepUNorm8Format()
        {
            var mesh = Track(TestMeshes.Triangle());
            mesh.colors32 = new[] { new Color32(255, 0, 0, 255), new Color32(0, 255, 0, 255), new Color32(0, 0, 255, 255) };
            var result = Split(mesh, new[] { new Edge(0, 1) });

            Assert.AreEqual(VertexAttributeFormat.UNorm8, result.Mesh.GetVertexAttributeFormat(VertexAttribute.Color));
        }

        [Test]
        public void BoneWeights_KeepsUpToFourInfluencesSortedAndNormalized()
        {
            var mesh = Track(TestMeshes.Triangle());
            var bindposes = new[] { Matrix4x4.identity, Matrix4x4.Translate(new Vector3(1, 0, 0)), Matrix4x4.Translate(new Vector3(0, 1, 0)) };
            mesh.bindposes = bindposes;
            var bonesPerVertex = new NativeArray<byte>(new byte[] { 2, 2, 1 }, Allocator.Temp);
            var weights = new NativeArray<BoneWeight1>(new[]
            {
                new BoneWeight1 { boneIndex = 0, weight = 0.6f },
                new BoneWeight1 { boneIndex = 1, weight = 0.4f },
                new BoneWeight1 { boneIndex = 2, weight = 0.7f },
                new BoneWeight1 { boneIndex = 1, weight = 0.3f },
                new BoneWeight1 { boneIndex = 0, weight = 1f },
            }, Allocator.Temp);
            mesh.SetBoneWeights(bonesPerVertex, weights);
            bonesPerVertex.Dispose();
            weights.Dispose();

            var result = Split(mesh, new[] { new Edge(0, 1) });
            var outMesh = result.Mesh;

            var outBonesPerVertex = outMesh.GetBonesPerVertex();
            var outWeights = outMesh.GetAllBoneWeights();
            Assert.AreEqual(4, outBonesPerVertex.Length);
            Assert.AreEqual(3, outBonesPerVertex[3]);
            var offset = outBonesPerVertex[0] + outBonesPerVertex[1] + outBonesPerVertex[2];
            var w0 = outWeights[offset];
            var w1 = outWeights[offset + 1];
            var w2 = outWeights[offset + 2];
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, new[] { w0.boneIndex, w1.boneIndex });
            Assert.AreEqual(0, w2.boneIndex);
            Assert.AreEqual(0.35f, w0.weight, Tolerance);
            Assert.AreEqual(0.35f, w1.weight, Tolerance);
            Assert.AreEqual(0.3f, w2.weight, Tolerance);
            Assert.AreEqual(1f, w0.weight + w1.weight + w2.weight, Tolerance);
            Assert.GreaterOrEqual(w1.weight, w2.weight);
            CollectionAssert.AreEqual(bindposes, outMesh.bindposes);
        }

        [Test]
        public void BoneWeights_SingleInfluenceMesh_MidpointKeepsBothBones()
        {
            var mesh = Track(TestMeshes.Triangle());
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity };
            var bonesPerVertex = new NativeArray<byte>(new byte[] { 1, 1, 1 }, Allocator.Temp);
            var weights = new NativeArray<BoneWeight1>(new[]
            {
                new BoneWeight1 { boneIndex = 0, weight = 1f },
                new BoneWeight1 { boneIndex = 1, weight = 1f },
                new BoneWeight1 { boneIndex = 0, weight = 1f },
            }, Allocator.Temp);
            mesh.SetBoneWeights(bonesPerVertex, weights);
            bonesPerVertex.Dispose();
            weights.Dispose();

            var outMesh = Split(mesh, new[] { new Edge(0, 1) }).Mesh;

            var outBonesPerVertex = outMesh.GetBonesPerVertex();
            var outWeights = outMesh.GetAllBoneWeights();
            Assert.AreEqual(2, outBonesPerVertex[3]);
            var offset = outBonesPerVertex[0] + outBonesPerVertex[1] + outBonesPerVertex[2];
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, new[] { outWeights[offset].boneIndex, outWeights[offset + 1].boneIndex });
            Assert.AreEqual(0.5f, outWeights[offset].weight, Tolerance);
            Assert.AreEqual(0.5f, outWeights[offset + 1].weight, Tolerance);
        }

        [Test]
        public void BoneWeights_FiveInfluenceMesh_MidpointKeepsAtMostFive()
        {
            var mesh = Track(TestMeshes.Triangle());
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity };
            var bonesPerVertex = new NativeArray<byte>(new byte[] { 5, 1, 1 }, Allocator.Temp);
            var weights = new NativeArray<BoneWeight1>(new[]
            {
                new BoneWeight1 { boneIndex = 0, weight = 0.2f },
                new BoneWeight1 { boneIndex = 1, weight = 0.2f },
                new BoneWeight1 { boneIndex = 2, weight = 0.2f },
                new BoneWeight1 { boneIndex = 3, weight = 0.2f },
                new BoneWeight1 { boneIndex = 4, weight = 0.2f },
                new BoneWeight1 { boneIndex = 5, weight = 1f },
                new BoneWeight1 { boneIndex = 0, weight = 1f },
            }, Allocator.Temp);
            mesh.SetBoneWeights(bonesPerVertex, weights);
            bonesPerVertex.Dispose();
            weights.Dispose();

            var outMesh = Split(mesh, new[] { new Edge(0, 1) }).Mesh;

            var outBonesPerVertex = outMesh.GetBonesPerVertex();
            var outWeights = outMesh.GetAllBoneWeights();
            Assert.AreEqual(5, outBonesPerVertex[3]);
            var offset = outBonesPerVertex[0] + outBonesPerVertex[1] + outBonesPerVertex[2];
            var sum = 0f;
            for (var i = 0; i < 5; i++)
            {
                sum += outWeights[offset + i].weight;
                if (i > 0) Assert.GreaterOrEqual(outWeights[offset + i - 1].weight, outWeights[offset + i].weight);
            }
            Assert.AreEqual(1f, sum, Tolerance);
            Assert.AreEqual(5, outWeights[offset].boneIndex);
        }

        [Test]
        public void BoneWeights_TiesAtCutoff_DoNotDependOnEdgeDirection()
        {
            var mesh = Track(new Mesh());
            mesh.vertices = new[]
            {
                new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0),
                new Vector3(1, 0, 0), new Vector3(0, 0, 0), new Vector3(0, 1, 0),
            };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5 };
            mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.identity };
            var bonesPerVertex = new NativeArray<byte>(new byte[] { 3, 3, 1, 3, 3, 1 }, Allocator.Temp);
            var weights = new NativeArray<BoneWeight1>(new[]
            {
                new BoneWeight1 { boneIndex = 0, weight = 0.4f },
                new BoneWeight1 { boneIndex = 1, weight = 0.3f },
                new BoneWeight1 { boneIndex = 2, weight = 0.3f },
                new BoneWeight1 { boneIndex = 3, weight = 0.4f },
                new BoneWeight1 { boneIndex = 4, weight = 0.3f },
                new BoneWeight1 { boneIndex = 5, weight = 0.3f },
                new BoneWeight1 { boneIndex = 0, weight = 1f },
                new BoneWeight1 { boneIndex = 3, weight = 0.4f },
                new BoneWeight1 { boneIndex = 4, weight = 0.3f },
                new BoneWeight1 { boneIndex = 5, weight = 0.3f },
                new BoneWeight1 { boneIndex = 0, weight = 0.4f },
                new BoneWeight1 { boneIndex = 1, weight = 0.3f },
                new BoneWeight1 { boneIndex = 2, weight = 0.3f },
                new BoneWeight1 { boneIndex = 0, weight = 1f },
            }, Allocator.Temp);
            mesh.SetBoneWeights(bonesPerVertex, weights);
            bonesPerVertex.Dispose();
            weights.Dispose();

            var result = Split(mesh, new[] { new Edge(0, 1), new Edge(3, 4) });
            var outMesh = result.Mesh;

            Assert.AreEqual(2, result.NewVertexParents.Length);
            var outBonesPerVertex = outMesh.GetBonesPerVertex();
            var outWeights = outMesh.GetAllBoneWeights();
            Assert.AreEqual(4, outBonesPerVertex[6]);
            Assert.AreEqual(4, outBonesPerVertex[7]);
            var offset = 0;
            for (var i = 0; i < 6; i++) offset += outBonesPerVertex[i];
            for (var k = 0; k < 4; k++)
            {
                Assert.AreEqual(outWeights[offset + k].boneIndex, outWeights[offset + 4 + k].boneIndex, $"bone {k}");
                Assert.AreEqual(outWeights[offset + k].weight, outWeights[offset + 4 + k].weight, Tolerance, $"weight {k}");
            }
            CollectionAssert.AreEqual(new[] { 0, 3, 1, 2 }, new[] { outWeights[offset].boneIndex, outWeights[offset + 1].boneIndex, outWeights[offset + 2].boneIndex, outWeights[offset + 3].boneIndex });
        }

        [Test]
        public void Colors32_MidpointRoundsUpAndIgnoresOrder()
        {
            var mesh = Track(TestMeshes.Triangle());
            mesh.colors32 = new[] { new Color32(0, 1, 254, 255), new Color32(1, 0, 255, 254), new Color32(0, 0, 0, 0) };
            var result = Split(mesh, new[] { new Edge(0, 1) });

            Assert.AreEqual(new Color32(1, 1, 255, 255), result.Mesh.colors32[3]);
        }

        [Test]
        public void Seam_DuplicatedVertices_MidpointsCoincide()
        {
            var mesh = Track(TestMeshes.SeamQuad());
            var result = Split(mesh, new[] { new Edge(0, 2), new Edge(4, 5) });

            Assert.AreEqual(2, result.NewVertexParents.Length);
            var vertices = result.Mesh.vertices;
            Assert.IsTrue(vertices[6].Equals(vertices[7]), $"{vertices[6]} != {vertices[7]}");
        }

        [Test]
        public void Submeshes_ArePreserved()
        {
            var mesh = Track(TestMeshes.Grid(2, 2f));
            var triangles = mesh.triangles;
            var half = triangles.Length / 2;
            var lines = new[] { 0, 1, 1, 2, 2, 5 };
            mesh.subMeshCount = 3;
            mesh.SetTriangles(triangles.Take(half).ToArray(), 0);
            mesh.SetTriangles(triangles.Skip(half).ToArray(), 1);
            mesh.SetIndices(lines, MeshTopology.Lines, 2);

            var result = Split(mesh, TestMeshes.TriangleEdges(mesh));
            var outMesh = result.Mesh;

            Assert.AreEqual(3, outMesh.subMeshCount);
            Assert.AreEqual(half * 4, outMesh.GetIndices(0).Length);
            Assert.AreEqual((triangles.Length - half) * 4, outMesh.GetIndices(1).Length);
            Assert.AreEqual(MeshTopology.Lines, outMesh.GetTopology(2));
            CollectionAssert.AreEqual(lines, outMesh.GetIndices(2));
        }

        [Test]
        public void LargeResult_Uses32BitIndices()
        {
            var mesh = Track(TestMeshes.Grid(130, 1f));
            var result = Split(mesh, TestMeshes.TriangleEdges(mesh));

            Assert.AreEqual(IndexFormat.UInt32, result.Mesh.indexFormat);
            Assert.Greater(result.Mesh.vertexCount, 65535);
            Assert.AreEqual(MeshEdgeSplitter.CollectTriangleIndices(mesh).Count * 4, MeshEdgeSplitter.CollectTriangleIndices(result.Mesh).Count);
        }
    }
}
