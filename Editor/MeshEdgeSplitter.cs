using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public sealed class SplitResult
    {
        public Mesh Mesh;
        public int OriginalVertexCount;
        public Vector2Int[] NewVertexParents;
    }

    public static class MeshEdgeSplitter
    {
        const int UVChannelCount = 8;
        const int VRChatMaxBoneInfluence = 4;
        const int MaxUInt16VertexCount = 65535;
        public const string SubdividedSuffix = "_subdivided";

        public static SplitResult Split(Mesh source, ICollection<Edge> edgesToSplit)
        {
            var splitEdges = new HashSet<Edge>(edgesToSplit);
            var vertexCount = source.vertexCount;
            var positions = new List<Vector3>(source.vertices);
            var parents = new List<Vector2Int>();
            var midpoints = new Dictionary<Edge, int>();

            int Midpoint(int a, int b)
            {
                if (a == b) return -1;
                var edge = new Edge(a, b);
                if (!splitEdges.Contains(edge)) return -1;
                if (!midpoints.TryGetValue(edge, out var index))
                {
                    index = vertexCount + parents.Count;
                    midpoints.Add(edge, index);
                    parents.Add(new Vector2Int(edge.A, edge.B));
                    positions.Add((positions[edge.A] + positions[edge.B]) * 0.5f);
                }
                return index;
            }

            var subMeshCount = source.subMeshCount;
            var subMeshIndices = new int[subMeshCount][];
            var topologies = new MeshTopology[subMeshCount];
            var v = new int[3];
            var m = new int[3];
            for (var s = 0; s < subMeshCount; s++)
            {
                topologies[s] = source.GetTopology(s);
                var indices = source.GetIndices(s);
                if (topologies[s] != MeshTopology.Triangles)
                {
                    subMeshIndices[s] = indices;
                    continue;
                }
                var output = new List<int>(indices.Length);
                for (var i = 0; i < indices.Length; i += 3)
                {
                    v[0] = indices[i];
                    v[1] = indices[i + 1];
                    v[2] = indices[i + 2];
                    var count = 0;
                    for (var k = 0; k < 3; k++)
                    {
                        m[k] = Midpoint(v[k], v[(k + 1) % 3]);
                        if (m[k] >= 0) count++;
                    }
                    switch (count)
                    {
                        case 0:
                            output.AddRange(v);
                            break;
                        case 1:
                        {
                            var k = Array.FindIndex(m, x => x >= 0);
                            int a = v[k], b = v[(k + 1) % 3], c = v[(k + 2) % 3], mab = m[k];
                            output.AddRange(new[] { a, mab, c, mab, b, c });
                            break;
                        }
                        case 2:
                        {
                            var k = Array.FindIndex(m, x => x < 0);
                            int c = v[k], a = v[(k + 1) % 3], b = v[(k + 2) % 3];
                            int m1 = m[(k + 1) % 3], m2 = m[(k + 2) % 3];
                            output.AddRange(new[] { m1, b, m2 });
                            if ((positions[a] - positions[m2]).sqrMagnitude <= (positions[m1] - positions[c]).sqrMagnitude)
                            {
                                output.AddRange(new[] { a, m1, m2, a, m2, c });
                            }
                            else
                            {
                                output.AddRange(new[] { a, m1, c, m1, m2, c });
                            }
                            break;
                        }
                        default:
                        {
                            int a = v[0], b = v[1], c = v[2], mab = m[0], mbc = m[1], mca = m[2];
                            output.AddRange(new[] { a, mab, mca, mab, b, mbc, mca, mbc, c, mab, mbc, mca });
                            break;
                        }
                    }
                }
                subMeshIndices[s] = output.ToArray();
            }

            var mesh = new Mesh
            {
                name = source.name + SubdividedSuffix,
                indexFormat = positions.Count > MaxUInt16VertexCount ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(positions);

            if (source.HasVertexAttribute(VertexAttribute.Normal))
            {
                mesh.normals = Extend(source.normals, parents, (a, b) =>
                {
                    var n = (a + b).normalized;
                    return n == Vector3.zero ? a : n;
                });
            }
            if (source.HasVertexAttribute(VertexAttribute.Tangent))
            {
                mesh.tangents = Extend(source.tangents, parents, (a, b) =>
                {
                    Vector3 d = ((Vector3)a + (Vector3)b).normalized;
                    if (d == Vector3.zero) d = a;
                    return new Vector4(d.x, d.y, d.z, a.w);
                });
            }
            if (source.HasVertexAttribute(VertexAttribute.Color))
            {
                if (source.GetVertexAttributeFormat(VertexAttribute.Color) == VertexAttributeFormat.UNorm8)
                {
                    mesh.colors32 = Extend(source.colors32, parents, (a, b) => new Color32(Average(a.r, b.r), Average(a.g, b.g), Average(a.b, b.b), Average(a.a, b.a)));
                }
                else
                {
                    mesh.colors = Extend(source.colors, parents, (a, b) => (a + b) * 0.5f);
                }
            }
            var uvs = new List<Vector4>();
            for (var channel = 0; channel < UVChannelCount; channel++)
            {
                var attribute = VertexAttribute.TexCoord0 + channel;
                if (!source.HasVertexAttribute(attribute)) continue;
                source.GetUVs(channel, uvs);
                var extended = Extend(uvs.ToArray(), parents, (a, b) => (a + b) * 0.5f);
                switch (source.GetVertexAttributeDimension(attribute))
                {
                    case 1:
                    case 2:
                        mesh.SetUVs(channel, extended.Select(uv => (Vector2)uv).ToArray());
                        break;
                    case 3:
                        mesh.SetUVs(channel, extended.Select(uv => (Vector3)uv).ToArray());
                        break;
                    default:
                        mesh.SetUVs(channel, extended);
                        break;
                }
            }

            mesh.subMeshCount = subMeshCount;
            for (var s = 0; s < subMeshCount; s++)
            {
                mesh.SetIndices(subMeshIndices[s], topologies[s], s);
            }

            CopyBoneWeights(source, mesh, parents);
            mesh.bindposes = source.bindposes;
            CopyBlendShapes(source, mesh, parents);

            return new SplitResult
            {
                Mesh = mesh,
                OriginalVertexCount = vertexCount,
                NewVertexParents = parents.ToArray(),
            };
        }

        public static List<int> CollectTriangleIndices(Mesh mesh)
        {
            var result = new List<int>();
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) == MeshTopology.Triangles) result.AddRange(mesh.GetIndices(s));
            }
            return result;
        }

        static byte Average(byte a, byte b)
        {
            return (byte)((a + b + 1) / 2);
        }

        static T[] Extend<T>(T[] values, List<Vector2Int> parents, Func<T, T, T> midpoint)
        {
            var result = new T[values.Length + parents.Count];
            Array.Copy(values, result, values.Length);
            for (var j = 0; j < parents.Count; j++)
            {
                result[values.Length + j] = midpoint(values[parents[j].x], values[parents[j].y]);
            }
            return result;
        }

        static void CopyBoneWeights(Mesh source, Mesh mesh, List<Vector2Int> parents)
        {
            var sourceBonesPerVertex = source.GetBonesPerVertex();
            if (sourceBonesPerVertex.Length == 0) return;
            var bonesPerVertex = new List<byte>(sourceBonesPerVertex.ToArray());
            var weights = new List<BoneWeight1>(source.GetAllBoneWeights().ToArray());

            var starts = new int[bonesPerVertex.Count];
            var maxInfluence = 0;
            for (int i = 0, offset = 0; i < bonesPerVertex.Count; offset += bonesPerVertex[i], i++)
            {
                starts[i] = offset;
                maxInfluence = Math.Max(maxInfluence, bonesPerVertex[i]);
            }

            // 中点は両端の頂点の影響を合わせ持つ。元メッシュの最大影響数で切ると、VRChat で使える 4 本に収まる影響まで落ちてポーズ時の形が変わる。
            // そのため VRChat の上限である 4 本までは残し、元メッシュがそれより多く持つ場合はその本数まで残す。
            var keepCount = Math.Max(maxInfluence, VRChatMaxBoneInfluence);
            var merged = new Dictionary<int, float>();
            foreach (var parent in parents)
            {
                merged.Clear();
                foreach (var vertex in new[] { parent.x, parent.y })
                {
                    for (var i = 0; i < bonesPerVertex[vertex]; i++)
                    {
                        var w = weights[starts[vertex] + i];
                        merged.TryGetValue(w.boneIndex, out var sum);
                        merged[w.boneIndex] = sum + w.weight * 0.5f;
                    }
                }
                var kept = merged.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(keepCount).ToList();
                var total = kept.Sum(kv => kv.Value);
                foreach (var kv in kept)
                {
                    weights.Add(new BoneWeight1 { boneIndex = kv.Key, weight = total > 0f ? kv.Value / total : kv.Value });
                }
                bonesPerVertex.Add((byte)kept.Count);
            }

            using (var nativeBonesPerVertex = new NativeArray<byte>(bonesPerVertex.ToArray(), Allocator.Temp))
            using (var nativeWeights = new NativeArray<BoneWeight1>(weights.ToArray(), Allocator.Temp))
            {
                mesh.SetBoneWeights(nativeBonesPerVertex, nativeWeights);
            }
        }

        static void CopyBlendShapes(Mesh source, Mesh mesh, List<Vector2Int> parents)
        {
            var vertexCount = source.vertexCount;
            var deltaVertices = new Vector3[vertexCount];
            var deltaNormals = new Vector3[vertexCount];
            var deltaTangents = new Vector3[vertexCount];
            Func<Vector3, Vector3, Vector3> average = (a, b) => (a + b) * 0.5f;
            for (var shape = 0; shape < source.blendShapeCount; shape++)
            {
                var name = source.GetBlendShapeName(shape);
                for (var frame = 0; frame < source.GetBlendShapeFrameCount(shape); frame++)
                {
                    source.GetBlendShapeFrameVertices(shape, frame, deltaVertices, deltaNormals, deltaTangents);
                    mesh.AddBlendShapeFrame(
                        name,
                        source.GetBlendShapeFrameWeight(shape, frame),
                        Extend(deltaVertices, parents, average),
                        Extend(deltaNormals, parents, average),
                        Extend(deltaTangents, parents, average));
                }
            }
        }
    }
}
