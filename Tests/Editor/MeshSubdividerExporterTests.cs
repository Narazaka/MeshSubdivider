using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor.Tests
{
    public class MeshSubdividerExporterTests
    {
        const string TestFolder = "Assets/__MeshSubdividerTests";
        const string SourcePath = TestFolder + "/source.asset";

        GameObject _root;
        MeshSubdivider _subdivider;
        MeshRenderer _renderer;
        Mesh _source;

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(TestFolder)) AssetDatabase.CreateFolder("Assets", "__MeshSubdividerTests");
            AssetDatabase.CreateAsset(TestMeshes.Grid(2, 2f), SourcePath);
            _source = AssetDatabase.LoadAssetAtPath<Mesh>(SourcePath);
            _root = new GameObject("root");
            _subdivider = _root.AddComponent<MeshSubdivider>();
            _subdivider.saveFolder = TestFolder;
            _subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.Levels, levels = 1 };
            _root.AddComponent<MeshFilter>().sharedMesh = _source;
            _renderer = _root.AddComponent<MeshRenderer>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (AssetDatabase.IsValidFolder(TestFolder)) AssetDatabase.DeleteAsset(TestFolder);
        }

        Mesh Current => _root.GetComponent<MeshFilter>().sharedMesh;

        static int TriangleCount(Mesh mesh) => MeshEdgeSplitter.CollectTriangleIndices(mesh).Count / 3;

        static List<string> AssetsInFolder() =>
            AssetDatabase.FindAssets("t:Mesh", new[] { TestFolder }).Select(AssetDatabase.GUIDToAssetPath).ToList();

        [Test]
        public void Export_AssignsSavedMeshAndRecords()
        {
            MeshSubdividerExporter.Export(_subdivider);

            Assert.AreNotEqual(_source, Current);
            Assert.AreEqual(TestFolder, System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(Current)).Replace('\\', '/'));
            Assert.AreEqual(32, TriangleCount(Current));
            Assert.AreEqual(1, _subdivider.records.Count);
            Assert.AreEqual(_source, _subdivider.records[0].originalMesh);
            Assert.AreEqual(Current, _subdivider.records[0].subdividedMesh);
            Assert.IsTrue(SubdividerScene.IsExported(_subdivider, _renderer));
        }

        [Test]
        public void Reexport_OverwritesSameAsset_FromOriginal()
        {
            MeshSubdividerExporter.Export(_subdivider);
            var path = AssetDatabase.GetAssetPath(Current);
            var guid = AssetDatabase.AssetPathToGUID(path);

            _subdivider.amount.levels = 2;
            MeshSubdividerExporter.Export(_subdivider);

            Assert.AreEqual(path, AssetDatabase.GetAssetPath(Current));
            Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(Current)));
            Assert.AreEqual(2, AssetsInFolder().Count);
            Assert.AreEqual(128, TriangleCount(Current));
            Assert.AreEqual(1, _subdivider.records.Count);
        }

        [Test]
        public void Reexport_Undo_RestoresPreviousAssetContents()
        {
            MeshSubdividerExporter.Export(_subdivider);
            var saved = Current;
            _subdivider.amount.levels = 2;
            Undo.IncrementCurrentGroup();
            MeshSubdividerExporter.Export(_subdivider);
            Assert.AreEqual(128, TriangleCount(saved));

            Undo.PerformUndo();

            Assert.AreEqual(saved, Current);
            Assert.AreEqual(saved, _subdivider.records[0].subdividedMesh);
            Assert.AreEqual(32, TriangleCount(saved));
        }

        [Test]
        public void Reexport_ToAnotherFolder_DoesNotTouchOriginalAsset()
        {
            MeshSubdividerExporter.Export(_subdivider);
            var firstPath = AssetDatabase.GetAssetPath(Current);
            var first = Current;
            var otherFolder = TestFolder + "/other";

            _subdivider.saveFolder = otherFolder;
            _subdivider.amount.levels = 2;
            MeshSubdividerExporter.Export(_subdivider);

            Assert.AreEqual(32, TriangleCount(first));
            Assert.AreEqual(firstPath, AssetDatabase.GetAssetPath(first));
            Assert.AreNotEqual(first, Current);
            Assert.AreEqual(otherFolder, System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(Current)).Replace('\\', '/'));
            Assert.AreEqual(128, TriangleCount(Current));
            Assert.AreEqual(1, _subdivider.records.Count);
            Assert.AreEqual(Current, _subdivider.records[0].subdividedMesh);
            Assert.AreEqual(_source, _subdivider.records[0].originalMesh);
        }

        [Test]
        public void Revert_RestoresOriginal_KeepsRecordAndAsset()
        {
            MeshSubdividerExporter.Export(_subdivider);
            var path = AssetDatabase.GetAssetPath(Current);

            MeshSubdividerExporter.Revert(_subdivider);

            Assert.AreEqual(_source, Current);
            Assert.AreEqual(1, _subdivider.records.Count);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Mesh>(path));
            Assert.IsFalse(SubdividerScene.IsExported(_subdivider, _renderer));
        }

        [Test]
        public void Export_NothingToSplit_CreatesNoRecord()
        {
            _subdivider.amount = new SubdivisionAmount { mode = SubdivisionMode.None };

            MeshSubdividerExporter.Export(_subdivider);

            Assert.AreEqual(0, _subdivider.records.Count);
            Assert.AreEqual(new[] { SourcePath }, AssetsInFolder().ToArray());
            Assert.AreEqual(_source, Current);
        }

        [Test]
        public void Export_CanBeUndone()
        {
            Undo.IncrementCurrentGroup();
            MeshSubdividerExporter.Export(_subdivider);
            Assert.AreNotEqual(_source, Current);

            Undo.PerformUndo();

            Assert.AreEqual(_source, Current);
            Assert.AreEqual(0, _subdivider.records.Count);
        }

        [Test]
        public void ResolveSaveFolder_RejectsOutsideAssets_AndDefaultsByRootName()
        {
            _subdivider.saveFolder = "Packages/foo";
            Assert.Throws<ArgumentException>(() => MeshSubdividerExporter.ResolveSaveFolder(_subdivider));

            _subdivider.saveFolder = "";
            _root.name = "My:Avatar";
            Assert.AreEqual("Assets/MeshSubdivider/My_Avatar", MeshSubdividerExporter.ResolveSaveFolder(_subdivider));
        }
    }
}
