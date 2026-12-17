using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public static class MeshSubdividerExporter
    {
        public const string DefaultFolder = "Assets/MeshSubdivider";
        const string AssetsRoot = "Assets";
        public const string Title = "メッシュ細分化";
        const string ExportUndoName = "メッシュ細分化の書き出し";
        const string RevertUndoName = "メッシュ細分化を元に戻す";

        static string Sanitize(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Replace(':', '_');
        }

        public static string ResolveSaveFolder(MeshSubdivider subdivider)
        {
            var folder = subdivider.saveFolder == null ? "" : subdivider.saveFolder.Trim().Replace('\\', '/').TrimEnd('/');
            if (folder.Length == 0) return DefaultFolder + "/" + Sanitize(SubdividerScene.FindScopeRoot(subdivider).name);
            var invalid = folder != AssetsRoot && !folder.StartsWith(AssetsRoot + "/", StringComparison.Ordinal);
            if (invalid || folder.Contains("..")) throw new ArgumentException("保存先は Assets フォルダ内のパスで指定してください: " + subdivider.saveFolder);
            return folder;
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        public static void Export(MeshSubdivider subdivider)
        {
            var folder = ResolveSaveFolder(subdivider);
            var rules = SubdividerScene.CollectRules(subdivider);
            var renderers = SubdividerScene.GetTargetRenderers(subdivider);

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(ExportUndoName);
            var group = Undo.GetCurrentGroup();
            var recorded = false;
            void RecordSubdivider()
            {
                if (recorded) return;
                Undo.RecordObject(subdivider, ExportUndoName);
                recorded = true;
            }

            var failed = new List<string>();
            try
            {
                for (var i = 0; i < renderers.Count; i++)
                {
                    var renderer = renderers[i];
                    EditorUtility.DisplayProgressBar(Title, renderer.name, (float)i / renderers.Count);
                    try
                    {
                        ExportRenderer(subdivider, renderer, rules, folder, RecordSubdivider);
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e, renderer);
                        failed.Add(renderer.name);
                    }
                }
                if (subdivider.records.Exists(r => r == null || r.renderer == null))
                {
                    RecordSubdivider();
                    subdivider.records.RemoveAll(r => r == null || r.renderer == null);
                }
            }
            finally
            {
                AssetDatabase.SaveAssets();
                EditorUtility.ClearProgressBar();
                Undo.CollapseUndoOperations(group);
            }
            if (failed.Count > 0)
            {
                throw new InvalidOperationException($"{failed.Count} 個のレンダラーの書き出しに失敗しました: {string.Join(", ", failed)}");
            }
        }

        static bool IsSavedIn(Mesh mesh, string folder)
        {
            if (mesh == null || !AssetDatabase.Contains(mesh)) return false;
            return Path.GetDirectoryName(AssetDatabase.GetAssetPath(mesh)).Replace('\\', '/') == folder;
        }

        static void ExportRenderer(MeshSubdivider subdivider, Renderer renderer, IReadOnlyList<SubdivisionRule> rules, string folder, Action recordSubdivider)
        {
            var source = SubdividerScene.GetSourceMesh(subdivider, renderer);
            if (source == null) return;
            var newMesh = SubdividerScene.SubdivideRenderer(renderer, source, rules);
            if (newMesh == null)
            {
                if (SubdividerScene.IsExported(subdivider, renderer))
                {
                    Undo.RecordObject(SubdividerScene.GetMeshOwner(renderer), ExportUndoName);
                    SubdividerScene.SetMesh(renderer, source);
                }
                return;
            }

            recordSubdivider();
            var record = SubdividerScene.FindRecord(subdivider, renderer);
            Mesh saved;
            if (record != null && record.originalMesh == source && IsSavedIn(record.subdividedMesh, folder))
            {
                Undo.RegisterCompleteObjectUndo(record.subdividedMesh, ExportUndoName);
                EditorUtility.CopySerialized(newMesh, record.subdividedMesh);
                EditorUtility.SetDirty(record.subdividedMesh);
                UnityEngine.Object.DestroyImmediate(newMesh);
                saved = record.subdividedMesh;
            }
            else
            {
                EnsureFolder(folder);
                AssetDatabase.CreateAsset(newMesh, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{Sanitize(newMesh.name)}.asset"));
                saved = newMesh;
            }

            Undo.RecordObject(SubdividerScene.GetMeshOwner(renderer), ExportUndoName);
            SubdividerScene.SetMesh(renderer, saved);
            if (record == null)
            {
                record = new SubdividedMeshRecord { renderer = renderer };
                subdivider.records.Add(record);
            }
            record.originalMesh = source;
            record.subdividedMesh = saved;
        }

        public static void Revert(MeshSubdivider subdivider)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(RevertUndoName);
            var group = Undo.GetCurrentGroup();
            foreach (var renderer in SubdividerScene.GetTargetRenderers(subdivider))
            {
                if (!SubdividerScene.IsExported(subdivider, renderer)) continue;
                var original = SubdividerScene.FindRecord(subdivider, renderer).originalMesh;
                if (original == null) continue;
                Undo.RecordObject(SubdividerScene.GetMeshOwner(renderer), RevertUndoName);
                SubdividerScene.SetMesh(renderer, original);
            }
            Undo.CollapseUndoOperations(group);
        }
    }
}
