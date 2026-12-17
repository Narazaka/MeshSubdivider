using System.Collections.Generic;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor.Tests
{
    public class MeshSubdividerPluginTests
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

        static void Execute(GameObject root)
        {
            MeshSubdividerPlugin.Execute(new BuildContext(root, null, true));
        }

        [Test]
        public void Execute_SubdividesAndRemovesComponents()
        {
            var root = Go("root");
            var subdivider = root.AddComponent<MeshSubdivider>();
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var original = Track(TestMeshes.Grid(2, 2f));
            var a = Go("a", root.transform);
            var filter = a.AddComponent<MeshFilter>();
            filter.sharedMesh = original;
            subdivider.renderers.Add(a.AddComponent<MeshRenderer>());
            Go("v", root.transform).AddComponent<SubdivideVolume>();

            Execute(root);

            var result = filter.sharedMesh;
            Track(result);
            Assert.That(result, Is.Not.SameAs(original));
            Assert.That(result.triangles.Length / 3, Is.EqualTo(32));
            Assert.That(original.triangles.Length / 3, Is.EqualTo(8));
            Assert.That(root.GetComponentsInChildren<MeshSubdivider>(true), Is.Empty);
            Assert.That(root.GetComponentsInChildren<SubdivideVolume>(true), Is.Empty);
        }

        [Test]
        public void Execute_ExportedRenderer_IsLeftAlone()
        {
            var root = Go("root");
            var subdivider = root.AddComponent<MeshSubdivider>();
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var original = Track(TestMeshes.Grid(2, 2f));
            var exported = Track(TestMeshes.Grid(3, 2f));
            var a = Go("a", root.transform);
            var filter = a.AddComponent<MeshFilter>();
            filter.sharedMesh = exported;
            var renderer = a.AddComponent<MeshRenderer>();
            subdivider.renderers.Add(renderer);
            subdivider.records.Add(new SubdividedMeshRecord { renderer = renderer, originalMesh = original, subdividedMesh = exported });

            Execute(root);

            Assert.That(filter.sharedMesh, Is.SameAs(exported));
        }

        [Test]
        public void Execute_ExportedRendererReplacedByEarlierPlugin_IsLeftAlone()
        {
            var root = Go("root");
            var subdivider = root.AddComponent<MeshSubdivider>();
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var original = Track(TestMeshes.Grid(2, 2f));
            var exported = Track(TestMeshes.Grid(3, 2f));
            var clone = Track(Object.Instantiate(exported));
            var a = Go("a", root.transform);
            var filter = a.AddComponent<MeshFilter>();
            filter.sharedMesh = clone;
            var renderer = a.AddComponent<MeshRenderer>();
            subdivider.renderers.Add(renderer);
            subdivider.records.Add(new SubdividedMeshRecord { renderer = renderer, originalMesh = original, subdividedMesh = exported });
            var context = new BuildContext(root, null, true);
            using (new ObjectRegistryScope(context.ObjectRegistry))
            {
                ObjectRegistry.RegisterReplacedObject(exported, clone);
            }

            MeshSubdividerPlugin.Execute(context);

            Assert.That(filter.sharedMesh, Is.SameAs(clone));
            Assert.That(clone.triangles.Length / 3, Is.EqualTo(18));
        }

        [Test]
        public void Execute_RendererOutsideAvatar_IsNotModified()
        {
            var root = Go("root");
            var subdivider = root.AddComponent<MeshSubdivider>();
            subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var original = Track(TestMeshes.Grid(2, 2f));
            var outside = Go("outside");
            var filter = outside.AddComponent<MeshFilter>();
            filter.sharedMesh = original;
            subdivider.renderers.Add(outside.AddComponent<MeshRenderer>());

            Execute(root);

            Assert.That(filter.sharedMesh, Is.SameAs(original));
        }

        [Test]
        public void Execute_RendererTargetedByTwoSubdividers_IsSubdividedOnce()
        {
            var root = Go("root");
            var first = root.AddComponent<MeshSubdivider>();
            var second = Go("second", root.transform).AddComponent<MeshSubdivider>();
            first.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            second.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            var a = Go("a", root.transform);
            var filter = a.AddComponent<MeshFilter>();
            filter.sharedMesh = Track(TestMeshes.Grid(2, 2f));
            var renderer = a.AddComponent<MeshRenderer>();
            first.renderers.Add(renderer);
            second.renderers.Add(renderer);

            Execute(root);

            Track(filter.sharedMesh);
            Assert.That(filter.sharedMesh.triangles.Length / 3, Is.EqualTo(32));
        }

        [Test]
        public void Execute_VolumesWithoutSubdivider_AreRemoved()
        {
            var root = Go("root");
            Go("v", root.transform).AddComponent<SubdivideVolume>();

            Assert.DoesNotThrow(() => Execute(root));

            Assert.That(root.GetComponentsInChildren<SubdivideVolume>(true), Is.Empty);
        }
    }
}
