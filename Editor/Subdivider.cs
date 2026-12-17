using System;
using System.Collections.Generic;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public static class Subdivider
    {
        public static Mesh Subdivide(Mesh readableSource, Vector3[] judgePositions, IReadOnlyList<SubdivisionRule> rules)
        {
            if (judgePositions.Length != readableSource.vertexCount)
            {
                throw new ArgumentException("judgePositions の長さが頂点数と一致しません。", nameof(judgePositions));
            }

            var current = readableSource;
            var judge = new List<Vector3>(judgePositions);
            var passes = SplitJudge.MaxPasses(rules);
            for (var pass = 1; pass <= passes; pass++)
            {
                UnifySeams(current.vertices, judge);
                var edges = SplitJudge.SelectEdges(judge, MeshEdgeSplitter.CollectTriangleIndices(current), rules, pass);
                if (edges.Count == 0) break;

                var result = MeshEdgeSplitter.Split(current, edges);
                foreach (var parents in result.NewVertexParents)
                {
                    judge.Add((judge[parents.x] + judge[parents.y]) * 0.5f);
                }
                if (current != readableSource) UnityEngine.Object.DestroyImmediate(current);
                current = result.Mesh;
            }
            return current == readableSource ? null : current;
        }

        static void UnifySeams(Vector3[] positions, List<Vector3> judge)
        {
            var first = new Dictionary<Vector3, int>();
            for (var v = 0; v < positions.Length; v++)
            {
                if (first.TryGetValue(positions[v], out var representative)) judge[v] = judge[representative];
                else first.Add(positions[v], v);
            }
        }
    }
}
