using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Narazaka.VRChat.MeshSubdivider.Editor.Tests
{
    public class SubdividerSceneTests
    {
        const string TestFolder = "Assets/__MeshSubdividerTests";

        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in _created)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            _created.Clear();
            if (AssetDatabase.IsValidFolder(TestFolder)) AssetDatabase.DeleteAsset(TestFolder);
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

        Mesh Grid() => Track(TestMeshes.Grid(4, 4f));

        static MeshRenderer AddMeshRenderer(GameObject go, Mesh mesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return go.AddComponent<MeshRenderer>();
        }

        static SubdivisionAmount Levels(int n) => new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = n };

        static SubdivisionRule[] BoxAt(Vector3 center) =>
            new[] { SubdivisionRule.Volume(VolumeShape.Box, Matrix4x4.TRS(center, Quaternion.identity, Vector3.one).inverse, Levels(1)) };

        SubdivideVolume AddVolume(string name, Transform parent)
        {
            return Go(name, parent).AddComponent<SubdivideVolume>();
        }

        [Test]
        public void GetTargetRenderers_OwnAndListedRenderers()
        {
            var root = Go("root");
            var subdivider = root.AddComponent<MeshSubdivider>();
            var own = AddMeshRenderer(root, Grid());
            var listed = AddMeshRenderer(Go("listed", root.transform), Grid());
            var e = Go("inactive", root.transform);
            e.SetActive(false);
            var inactive = e.AddComponent<SkinnedMeshRenderer>();
            inactive.sharedMesh = Grid();
            var noMesh = AddMeshRenderer(Go("noMesh", root.transform), null);
            AddMeshRenderer(Go("notListed", root.transform), Grid());
            subdivider.renderers.Add(listed);
            subdivider.renderers.Add(own);
            subdivider.renderers.Add(null);
            subdivider.renderers.Add(noMesh);
            subdivider.renderers.Add(inactive);
            subdivider.renderers.Add(listed);

            Assert.That(SubdividerScene.GetTargetRenderers(subdivider), Is.EqualTo(new Renderer[] { own, listed, inactive }));
        }

        [Test]
        public void GetTargetRenderers_ChildNotListed_IsNotTarget()
        {
            var root = Go("root");
            var subdivider = root.AddComponent<MeshSubdivider>();
            AddMeshRenderer(Go("child", root.transform), Grid());

            Assert.That(SubdividerScene.GetTargetRenderers(subdivider), Is.Empty);
        }

        [Test]
        public void CollectRules_UsesVolumesAnywhereUnderScopeRoot()
        {
            var top = Go("top");
            var x = Go("x", top.transform).AddComponent<MeshSubdivider>();
            AddMeshRenderer(Go("mesh", x.transform), Grid());
            AddVolume("v", Go("y", top.transform).transform);

            Assert.That(SubdividerScene.CollectRules(x).Count, Is.EqualTo(1));
        }

        [Test]
        public void CollectRules_IgnoresDisabledAndInactiveVolumes_AndGlobalNone()
        {
            var root = Go("root");
            var subdivider = root.AddComponent<MeshSubdivider>();
            AddVolume("enabled", root.transform);
            AddVolume("disabled", root.transform).enabled = false;
            var inactiveParent = Go("inactive", root.transform);
            inactiveParent.SetActive(false);
            AddVolume("underInactive", inactiveParent.transform);

            Assert.That(SubdividerScene.CollectRules(subdivider).Count, Is.EqualTo(1));

            subdivider.amount = Levels(1);
            Assert.That(SubdividerScene.CollectRules(subdivider).Count, Is.EqualTo(2));
        }

        [Test]
        public void SubdivideRenderer_MeshRenderer_UsesWorldTransform()
        {
            var go = Go("mesh");
            go.transform.position = new Vector3(10, 0, 0);
            go.transform.localScale = Vector3.one * 2f;
            var mesh = Grid();
            var renderer = AddMeshRenderer(go, mesh);

            Assert.That(Track(SubdividerScene.SubdivideRenderer(renderer, mesh, BoxAt(new Vector3(14, 4, 0)))), Is.Not.Null);
            Assert.That(Track(SubdividerScene.SubdivideRenderer(renderer, mesh, BoxAt(new Vector3(2, 2, 0)))), Is.Null);
        }

        [Test]
        public void GetJudgePositions_SkinnedScaled_MatchesWorld()
        {
            var go = Go("skinned");
            SetTransform(go);
            var mesh = Grid();
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;

            AssertWorldPositions(SubdividerScene.GetJudgePositions(smr, mesh), mesh.vertices, go.transform);
        }

        [Test]
        public void SubdivideRenderer_Skinned_UsesCurrentBlendShape()
        {
            var mesh = Grid();
            var deltas = new Vector3[mesh.vertexCount];
            deltas[12] = new Vector3(10, 0, 0);
            mesh.AddBlendShapeFrame("move", 100f, deltas, null, null);
            var smr = Go("skinned").AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            var rules = BoxAt(new Vector3(12, 2, 0));

            smr.SetBlendShapeWeight(0, 100f);
            Assert.That(Track(SubdividerScene.SubdivideRenderer(smr, mesh, rules)), Is.Not.Null);
            smr.SetBlendShapeWeight(0, 0f);
            Assert.That(Track(SubdividerScene.SubdivideRenderer(smr, mesh, rules)), Is.Null);
        }

        [Test]
        public void GetJudgePositions_OtherMesh_RestoresRendererMesh()
        {
            var mesh1 = Grid();
            var mesh2 = Track(TestMeshes.Grid(2, 2f));
            var smr = Go("skinned").AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh1;

            var positions = SubdividerScene.GetJudgePositions(smr, mesh2);

            Assert.That(positions.Length, Is.EqualTo(mesh2.vertexCount));
            Assert.That(smr.sharedMesh, Is.SameAs(mesh1));
        }

        [Test]
        public void SubdivideRenderer_DoesNotModifySource()
        {
            var mesh = Grid();
            var renderer = AddMeshRenderer(Go("mesh"), mesh);
            var vertexCount = mesh.vertexCount;
            var triangles = mesh.triangles;

            var result = Track(SubdividerScene.SubdivideRenderer(renderer, mesh, BoxAt(new Vector3(2, 2, 0))));

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Not.SameAs(mesh));
            Assert.That(result.name, Is.EqualTo(mesh.name + "_subdivided"));
            Assert.That(mesh.vertexCount, Is.EqualTo(vertexCount));
            Assert.That(mesh.triangles, Is.EqualTo(triangles));
        }

        static Mesh CreateNonReadableAsset()
        {
            AssetDatabase.CreateFolder("Assets", "__MeshSubdividerTests");
            var path = TestFolder + "/grid.asset";
            AssetDatabase.CreateAsset(TestMeshes.Grid(2, 2f), path);
            var serialized = new SerializedObject(AssetDatabase.LoadAssetAtPath<Mesh>(path));
            serialized.FindProperty("m_IsReadable").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (asset.isReadable) Assert.Inconclusive("メッシュアセットを読み取り不可にできませんでした。");
            return asset;
        }

        static void SetTransform(GameObject go)
        {
            go.transform.position = new Vector3(1, 2, 3);
            go.transform.localScale = Vector3.one * 2f;
            go.transform.rotation = Quaternion.Euler(0, 90, 0);
        }

        static void AssertWorldPositions(Vector3[] actual, Vector3[] local, Transform transform)
        {
            Assert.That(actual.Length, Is.EqualTo(local.Length));
            for (var i = 0; i < local.Length; i++)
            {
                Assert.That(Vector3.Distance(actual[i], transform.TransformPoint(local[i])), Is.LessThan(1e-4f), $"vertex {i}");
            }
        }

        [Test]
        public void GetJudgePositions_SkinnedWithBone_MatchesBoneTimesBindpose()
        {
            var go = Go("skinned");
            SetTransform(go);
            var bone = Go("bone");
            bone.transform.position = new Vector3(5, 0, 0);
            var mesh = Grid();
            var weights = new BoneWeight[mesh.vertexCount];
            for (var i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            mesh.boneWeights = weights;
            var bindpose = bone.transform.worldToLocalMatrix * go.transform.localToWorldMatrix;
            mesh.bindposes = new[] { bindpose };
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.bones = new[] { bone.transform };
            smr.rootBone = bone.transform;
            smr.sharedMesh = mesh;
            bone.transform.position = new Vector3(5, 10, 0);
            bone.transform.rotation = Quaternion.Euler(0, 0, 30);

            var positions = SubdividerScene.GetJudgePositions(smr, mesh);

            var skin = bone.transform.localToWorldMatrix * bindpose;
            var vertices = mesh.vertices;
            Assert.That(positions.Length, Is.EqualTo(vertices.Length));
            for (var i = 0; i < vertices.Length; i++)
            {
                Assert.That(Vector3.Distance(positions[i], skin.MultiplyPoint3x4(vertices[i])), Is.LessThan(1e-4f), $"vertex {i}");
            }
        }

        [Test]
        public void GetJudgePositions_OtherMesh_PreservesWeightsAndBounds()
        {
            var mesh1 = Grid();
            mesh1.AddBlendShapeFrame("move", 100f, new Vector3[mesh1.vertexCount], null, null);
            var mesh2 = Track(TestMeshes.Grid(2, 2f));
            var smr = Go("skinned").AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh1;
            smr.SetBlendShapeWeight(0, 100f);
            var bounds = new Bounds(new Vector3(1, 2, 3), new Vector3(4, 5, 6));
            smr.localBounds = bounds;

            SubdividerScene.GetJudgePositions(smr, mesh2);

            Assert.That(smr.sharedMesh, Is.SameAs(mesh1));
            Assert.That(smr.GetBlendShapeWeight(0), Is.EqualTo(100f));
            Assert.That(smr.localBounds.center, Is.EqualTo(bounds.center));
            Assert.That(smr.localBounds.size, Is.EqualTo(bounds.size));
        }

        [Test]
        public void GetJudgePositions_NonReadable_SkinnedAndMeshRenderer()
        {
            var asset = CreateNonReadableAsset();
            var local = Track(TestMeshes.Grid(2, 2f)).vertices;
            var skinnedGo = Go("skinned");
            SetTransform(skinnedGo);
            var smr = skinnedGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = asset;
            var meshGo = Go("mesh");
            SetTransform(meshGo);
            var renderer = AddMeshRenderer(meshGo, asset);

            AssertWorldPositions(SubdividerScene.GetJudgePositions(smr, asset), local, skinnedGo.transform);
            AssertWorldPositions(SubdividerScene.GetJudgePositions(renderer, asset), local, meshGo.transform);
            Assert.That(SubdividerScene.WithReadable(asset, MeshEdgeSplitter.CollectTriangleIndices).Count, Is.EqualTo(8 * 3));
            Assert.That(asset.isReadable, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void SubdivideRenderer_Skinned_InactiveRenderer()
        {
            var go = Go("skinned");
            go.transform.position = new Vector3(10, 0, 0);
            go.transform.localScale = Vector3.one * 2f;
            var mesh = Grid();
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            go.SetActive(false);

            AssertWorldPositions(SubdividerScene.GetJudgePositions(smr, mesh), mesh.vertices, go.transform);
            Assert.That(Track(SubdividerScene.SubdivideRenderer(smr, mesh, BoxAt(new Vector3(14, 4, 0)))), Is.Not.Null);
            Assert.That(Track(SubdividerScene.SubdivideRenderer(smr, mesh, BoxAt(new Vector3(2, 2, 0)))), Is.Null);
        }

        [Test]
        public void SubdivideRenderer_NonReadableMeshAsset()
        {
            var asset = CreateNonReadableAsset();
            var renderer = AddMeshRenderer(Go("mesh"), asset);
            var rules = new[] { SubdivisionRule.Everywhere(Levels(1)) };
            var result = Track(SubdividerScene.SubdivideRenderer(renderer, asset, rules));

            Assert.That(result, Is.Not.Null);
            Assert.That(result.triangles.Length / 3, Is.EqualTo(32));
            Assert.That(asset.isReadable, Is.False);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
