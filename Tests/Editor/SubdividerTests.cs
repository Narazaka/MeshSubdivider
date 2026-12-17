using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor.Tests
{
    public class SubdividerTests
    {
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
            if (mesh != null) _created.Add(mesh);
            return mesh;
        }

        static SubdivisionAmount Levels(int n) => new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = n };

        static SubdivisionAmount Target(float length, int max) =>
            new SubdivisionAmount { mode = SubdivisionMode.TargetEdgeLength, targetEdgeLength = length, maxLevels = max };

        static SubdivisionRule BoxAt(Vector3 center, Vector3 scale, SubdivisionAmount amount, float zRotation = 0f) =>
            SubdivisionRule.Volume(VolumeShape.Box, Matrix4x4.TRS(center, Quaternion.Euler(0, 0, zRotation), scale).inverse, amount);

        static int TriangleCount(Mesh mesh) => MeshEdgeSplitter.CollectTriangleIndices(mesh).Count / 3;

        static HashSet<Edge> EdgesTouching(Mesh mesh, params int[] vertices) =>
            new HashSet<Edge>(TestMeshes.TriangleEdges(mesh).Where(e => vertices.Contains(e.A) || vertices.Contains(e.B)));

        static HashSet<Edge> Select(Mesh mesh, int pass, params SubdivisionRule[] rules) =>
            SplitJudge.SelectEdges(mesh.vertices, MeshEdgeSplitter.CollectTriangleIndices(mesh), rules, pass);

        Mesh Grid() => Track(TestMeshes.Grid(4, 4f));

        [Test]
        public void Levels_Box_SplitsOnlyEdgesTouchingInsideVertices()
        {
            var mesh = Grid();
            var rule = BoxAt(new Vector3(2, 2, 0), Vector3.one * 1.2f, Levels(1));
            Assert.That(Select(mesh, 1, rule), Is.EquivalentTo(EdgesTouching(mesh, 12)));
        }

        [Test]
        public void Levels_RotatedScaledBox()
        {
            var mesh = Grid();
            var rule = BoxAt(new Vector3(2, 2, 0), new Vector3(3.2f, 0.4f, 1), Levels(1), 45f);
            Assert.That(Select(mesh, 1, rule), Is.EquivalentTo(EdgesTouching(mesh, 6, 12, 18)));
        }

        [Test]
        public void Levels_Sphere()
        {
            var mesh = Grid();
            var rule = SubdivisionRule.Volume(VolumeShape.Sphere, Matrix4x4.TRS(new Vector3(2, 2, 0), Quaternion.identity, Vector3.one * 2.2f).inverse, Levels(1));
            Assert.That(Select(mesh, 1, rule), Is.EquivalentTo(EdgesTouching(mesh, 12, 7, 11, 13, 17)));
        }

        [Test]
        public void Levels_PassBeyondLevels_SelectsNothing()
        {
            var mesh = Grid();
            var rule = BoxAt(new Vector3(2, 2, 0), Vector3.one * 1.2f, Levels(1));
            Assert.That(Select(mesh, 2, rule), Is.Empty);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void GlobalLevels_MultipliesTrianglesBy4PowN(int n)
        {
            var mesh = Grid();
            var result = Track(Subdivider.Subdivide(mesh, mesh.vertices, new[] { SubdivisionRule.Everywhere(Levels(n)) }));
            Assert.That(TriangleCount(result), Is.EqualTo(32 * (int)Mathf.Pow(4, n)));
        }

        [Test]
        public void Target_FinishesBeforeMax_AllAffectedEdgesWithinTarget()
        {
            var mesh = Track(TestMeshes.Triangle());
            var result = Track(Subdivider.Subdivide(mesh, mesh.vertices, new[] { SubdivisionRule.Everywhere(Target(0.3f, 5)) }));
            SplitJudge.EdgeLengthStats(result.vertices, MeshEdgeSplitter.CollectTriangleIndices(result), out _, out var max);
            Assert.That(max, Is.LessThanOrEqualTo(0.3f + 1e-5f));
        }

        [Test]
        public void Target_OnlyShortEdges_ReturnsNull()
        {
            var mesh = Grid();
            Assert.That(Subdivider.Subdivide(mesh, mesh.vertices, new[] { SubdivisionRule.Everywhere(Target(2f, 3)) }), Is.Null);
        }

        [Test]
        public void Target_StopsAtMaxLevels()
        {
            var mesh = Track(TestMeshes.Triangle());
            var result = Track(Subdivider.Subdivide(mesh, mesh.vertices, new[] { SubdivisionRule.Everywhere(Target(0.0001f, 2)) }));
            Assert.That(TriangleCount(result), Is.EqualTo(16));
        }

        [Test]
        public void Overlap_FinerWins()
        {
            var mesh = Grid();
            var center = new Vector3(2, 2, 0);
            var a = BoxAt(center, Vector3.one * 1.2f, Levels(1));
            var b = BoxAt(center, Vector3.one * 1.2f, Levels(2));
            int Count(params SubdivisionRule[] rules) => TriangleCount(Track(Subdivider.Subdivide(mesh, mesh.vertices, rules)));

            Assert.That(Count(a, b), Is.EqualTo(Count(b)));
            Assert.That(Count(b), Is.GreaterThan(Count(a)));
            Assert.That(Count(SubdivisionRule.Everywhere(Levels(1)), b), Is.GreaterThan(Count(SubdivisionRule.Everywhere(Levels(1)))));
        }

        [Test]
        public void SecondPass_UsesMidpointJudgePositions()
        {
            var mesh = Grid();
            var offset = new Vector3(100, 0, 0);
            var shifted = mesh.vertices.Select(v => v + offset).ToArray();
            var shiftedRule = BoxAt(new Vector3(102, 2, 0), Vector3.one * 1.2f, Levels(2));
            var plainRule = BoxAt(new Vector3(2, 2, 0), Vector3.one * 1.2f, Levels(2));
            var oneLevel = BoxAt(new Vector3(2, 2, 0), Vector3.one * 1.2f, Levels(1));

            var result = Track(Subdivider.Subdivide(mesh, shifted, new[] { shiftedRule }));
            var expected = Track(Subdivider.Subdivide(mesh, mesh.vertices, new[] { plainRule }));
            var single = Track(Subdivider.Subdivide(mesh, mesh.vertices, new[] { oneLevel }));

            Assert.That(result, Is.Not.Null);
            Assert.That(TriangleCount(result), Is.EqualTo(TriangleCount(expected)));
            Assert.That(TriangleCount(result), Is.GreaterThan(TriangleCount(single)));
        }

        [Test]
        public void Seam_DuplicatesWithSlightlyDifferentJudgePositions_BothSidesSplit()
        {
            var mesh = Track(TestMeshes.SeamQuad());
            var judge = mesh.vertices;
            judge[4].x += 1e-4f;
            var rule = BoxAt(new Vector3(-0.5f + 5e-5f, 0, 0), Vector3.one, Levels(1));

            var result = Track(Subdivider.Subdivide(mesh, judge, new[] { rule }));

            Assert.That(result.vertices.Count(v => v == new Vector3(0.5f, 0.5f, 0)), Is.EqualTo(2));
        }

        [Test]
        public void DegenerateRules_AreIgnored()
        {
            var mesh = Grid();
            var rules = new[]
            {
                BoxAt(new Vector3(2, 2, 0), Vector3.zero, Levels(1)),
                SubdivisionRule.Volume(VolumeShape.Box, Matrix4x4.identity, new SubdivisionAmount { mode = SubdivisionMode.None }),
                SubdivisionRule.Everywhere(Target(0f, 3)),
                SubdivisionRule.Everywhere(Target(float.NaN, 3)),
            };
            Assert.That(Subdivider.Subdivide(mesh, mesh.vertices, rules), Is.Null);
            Assert.That(SplitJudge.MaxPasses(rules), Is.EqualTo(0));
        }

        [Test]
        public void EdgeLengthStats_Grid()
        {
            var mesh = Track(TestMeshes.Grid(1, 1f));
            SplitJudge.EdgeLengthStats(mesh.vertices, MeshEdgeSplitter.CollectTriangleIndices(mesh), out var average, out var max);
            Assert.That(max, Is.EqualTo(Mathf.Sqrt(2f)).Within(1e-5f));
            Assert.That(average, Is.EqualTo((4f + Mathf.Sqrt(2f)) / 5f).Within(1e-5f));
        }
    }
}
