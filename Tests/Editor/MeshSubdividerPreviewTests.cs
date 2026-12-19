using System.Collections.Generic;
using nadena.dev.ndmf.preview;
using nadena.dev.ndmf.runtime.components;
using NUnit.Framework;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor.Tests
{
    public class MeshSubdividerPreviewTests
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

        T Track<T>(T obj) where T : Object
        {
            if (obj != null) _created.Add(obj);
            return obj;
        }

        GameObject Go(string name, Transform parent = null)
        {
            var go = Track(new GameObject(name));
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        MeshSubdivider CreateAvatar(out GameObject root)
        {
            root = Go("root");
            root.AddComponent<NDMFAvatarRoot>();
            var subdivider = root.AddComponent<MeshSubdivider>();
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.None };
            return subdivider;
        }

        MeshRenderer AddMeshRenderer(GameObject go, Mesh mesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return go.AddComponent<MeshRenderer>();
        }

        void AddVolume(Transform parent, Vector3 position, float size)
        {
            var volume = Go("volume", parent);
            volume.transform.position = position;
            volume.transform.localScale = Vector3.one * size;
            volume.AddComponent<SubdivideVolume>().amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
        }

        static bool IsTarget(GameObject root, Renderer renderer)
        {
            return MeshSubdividerPreview.CollectTargets(ComputeContext.NullContext, root).ContainsKey(renderer);
        }

        [Test]
        public void GetTargetGroups_IncludesListedRenderer()
        {
            var subdivider = CreateAvatar(out var root);
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var renderer = AddMeshRenderer(Go("mesh", root.transform), Track(TestMeshes.Grid(2, 2f)));
            subdivider.renderers.Add(renderer);

            Assert.That(IsTarget(root, renderer), Is.True);
        }

        [Test]
        public void GetTargetGroups_ExcludesExportedRenderer()
        {
            var subdivider = CreateAvatar(out var root);
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var original = Track(TestMeshes.Grid(2, 2f));
            var exported = Track(TestMeshes.Grid(3, 2f));
            var renderer = AddMeshRenderer(Go("mesh", root.transform), exported);
            subdivider.renderers.Add(renderer);
            subdivider.records.Add(new SubdividedMeshRecord { renderer = renderer, originalMesh = original, subdividedMesh = exported });

            Assert.That(IsTarget(root, renderer), Is.False);
        }

        static void AssertSameMesh(Mesh expected, Mesh actual)
        {
            Assert.That(expected, Is.Not.Null);
            Assert.That(actual, Is.Not.Null);
            Assert.That(actual.vertexCount, Is.EqualTo(expected.vertexCount));
            var expectedVertices = expected.vertices;
            var actualVertices = actual.vertices;
            for (var i = 0; i < expectedVertices.Length; i++)
            {
                Assert.That(Vector3.Distance(expectedVertices[i], actualVertices[i]), Is.LessThan(1e-4f), $"vertex {i}");
            }
        }

        [Test]
        public void Instantiate_MeshRenderer_MatchesBuildResult()
        {
            var subdivider = CreateAvatar(out var root);
            var parent = Go("parent", root.transform);
            parent.transform.position = new Vector3(10, 0, 0);
            parent.transform.localScale = Vector3.one * 2f;
            var mesh = Track(TestMeshes.Grid(4, 4f));
            var original = AddMeshRenderer(Go("mesh", parent.transform), mesh);
            subdivider.renderers.Add(original);
            AddVolume(root.transform, new Vector3(10, 0, 0), 5f);
            var proxy = AddMeshRenderer(Go("proxy"), mesh);
            var expected = Track(SubdividerScene.SubdivideRenderer(original, mesh, SubdividerScene.CollectRules(subdivider)));

            var filter = new MeshSubdividerPreview();
            var group = RenderGroup.For(original);
            using (var node = filter.Instantiate(group, new[] { ((Renderer)original, (Renderer)proxy) }, ComputeContext.NullContext).Result)
            {
                node.OnFrame(original, proxy);
                AssertSameMesh(expected, SubdividerScene.GetMesh(proxy));
                Assert.That(SubdividerScene.GetMesh(original), Is.SameAs(mesh));
            }
        }

        [Test]
        public void Instantiate_SkinnedUnderScaledParent_MatchesBuildResult()
        {
            var subdivider = CreateAvatar(out var root);
            var parent = Go("parent", root.transform);
            parent.transform.position = new Vector3(10, 0, 0);
            parent.transform.localScale = Vector3.one * 2f;
            parent.transform.rotation = Quaternion.Euler(0, 30, 0);
            var bone = Go("bone", root.transform);
            bone.transform.position = new Vector3(3, 1, 0);
            var smrGo = Go("skinned", parent.transform);
            var mesh = Track(TestMeshes.Grid(4, 4f));
            var weights = new BoneWeight[mesh.vertexCount];
            for (var i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            mesh.boneWeights = weights;
            mesh.bindposes = new[] { bone.transform.worldToLocalMatrix * smrGo.transform.localToWorldMatrix };
            var original = smrGo.AddComponent<SkinnedMeshRenderer>();
            original.bones = new[] { bone.transform };
            original.rootBone = bone.transform;
            original.sharedMesh = mesh;
            subdivider.renderers.Add(original);
            AddVolume(root.transform, new Vector3(10, 0, 0), 5f);

            var proxyGo = Go("proxy");
            proxyGo.transform.position = smrGo.transform.position;
            proxyGo.transform.rotation = smrGo.transform.rotation;
            var proxy = proxyGo.AddComponent<SkinnedMeshRenderer>();
            proxy.bones = original.bones;
            proxy.rootBone = original.rootBone;
            proxy.sharedMesh = mesh;
            bone.transform.position = new Vector3(4, 2, 1);
            var expected = Track(SubdividerScene.SubdivideRenderer(original, mesh, SubdividerScene.CollectRules(subdivider)));

            var filter = new MeshSubdividerPreview();
            var group = RenderGroup.For(original);
            using (var node = filter.Instantiate(group, new[] { ((Renderer)original, (Renderer)proxy) }, ComputeContext.NullContext).Result)
            {
                node.OnFrame(original, proxy);
                AssertSameMesh(expected, proxy.sharedMesh);
                Assert.That(original.sharedMesh, Is.SameAs(mesh));
            }
        }

        [Test]
        public void Refresh_WithoutUpstreamChange_RequestsRebuild()
        {
            var subdivider = CreateAvatar(out var root);
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var mesh = Track(TestMeshes.Grid(2, 2f));
            var original = AddMeshRenderer(Go("mesh", root.transform), mesh);
            subdivider.renderers.Add(original);
            var proxy = AddMeshRenderer(Go("proxy"), mesh);
            var pairs = new[] { ((Renderer)original, (Renderer)proxy) };

            using (var node = new MeshSubdividerPreview().Instantiate(RenderGroup.For(original), pairs, ComputeContext.NullContext).Result)
            {
                Assert.That(node.Refresh(pairs, ComputeContext.NullContext, (RenderAspects)0).Result, Is.Null);
            }
        }

        [Test]
        public void Dispose_DestroysCreatedMesh()
        {
            var subdivider = CreateAvatar(out var root);
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var mesh = Track(TestMeshes.Grid(2, 2f));
            var original = AddMeshRenderer(Go("mesh", root.transform), mesh);
            subdivider.renderers.Add(original);
            var proxy = AddMeshRenderer(Go("proxy"), mesh);

            var node = new MeshSubdividerPreview()
                .Instantiate(RenderGroup.For(original), new[] { ((Renderer)original, (Renderer)proxy) }, ComputeContext.NullContext).Result;
            node.OnFrame(original, proxy);
            var created = SubdividerScene.GetMesh(proxy);
            Assert.That(created, Is.Not.SameAs(mesh));
            node.Dispose();

            Assert.That(created == null, Is.True);
        }
    }
}
