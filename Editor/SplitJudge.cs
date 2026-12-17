using System;
using System.Collections.Generic;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public static class SplitJudge
    {
        public static HashSet<Edge> SelectEdges(IReadOnlyList<Vector3> judgePositions, IReadOnlyList<int> triangles, IReadOnlyList<SubdivisionRule> rules, int pass)
        {
            var vertexCount = judgePositions.Count;
            var levelHit = new bool[vertexCount];
            var minTarget = new float[vertexCount];
            for (var v = 0; v < vertexCount; v++) minTarget[v] = float.PositiveInfinity;

            foreach (var rule in rules)
            {
                if (!rule.IsValid) continue;
                var isLevels = rule.Mode == SubdivisionMode.Levels;
                if ((isLevels ? rule.Levels : rule.MaxLevels) < pass) continue;
                for (var v = 0; v < vertexCount; v++)
                {
                    if (!rule.Contains(judgePositions[v])) continue;
                    if (isLevels) levelHit[v] = true;
                    else minTarget[v] = Math.Min(minTarget[v], rule.TargetEdgeLength);
                }
            }

            var result = new HashSet<Edge>();
            for (var i = 0; i + 2 < triangles.Count; i += 3)
            {
                for (var k = 0; k < 3; k++)
                {
                    var a = triangles[i + k];
                    var b = triangles[i + (k + 1) % 3];
                    if (a == b) continue;
                    if (levelHit[a] || levelHit[b]
                        || Math.Min(minTarget[a], minTarget[b]) < (judgePositions[a] - judgePositions[b]).magnitude)
                    {
                        result.Add(new Edge(a, b));
                    }
                }
            }
            return result;
        }

        public static int MaxPasses(IReadOnlyList<SubdivisionRule> rules)
        {
            var max = 0;
            foreach (var rule in rules)
            {
                if (!rule.IsValid) continue;
                max = Math.Max(max, rule.Mode == SubdivisionMode.Levels ? rule.Levels : rule.MaxLevels);
            }
            return max;
        }

        public static void EdgeLengthStats(IReadOnlyList<Vector3> positions, IReadOnlyList<int> triangles, out float average, out float max)
        {
            var edges = new HashSet<Edge>();
            for (var i = 0; i + 2 < triangles.Count; i += 3)
            {
                for (var k = 0; k < 3; k++)
                {
                    var a = triangles[i + k];
                    var b = triangles[i + (k + 1) % 3];
                    if (a != b) edges.Add(new Edge(a, b));
                }
            }
            var sum = 0f;
            max = 0f;
            foreach (var edge in edges)
            {
                var length = (positions[edge.A] - positions[edge.B]).magnitude;
                sum += length;
                max = Math.Max(max, length);
            }
            average = edges.Count == 0 ? 0f : sum / edges.Count;
        }
    }
}
