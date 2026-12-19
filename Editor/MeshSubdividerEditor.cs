using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    [CustomEditor(typeof(MeshSubdivider))]
    public class MeshSubdividerEditor : UnityEditor.Editor
    {
        const string AddVolumeUndoName = "範囲を追加";
        const string NoChangeText = "変化なし";
        const float NewVolumeSize = 0.2f;

        SerializedProperty renderersProperty;
        SerializedProperty amount;
        SerializedProperty saveFolder;
        readonly Dictionary<Renderer, string> estimates = new Dictionary<Renderer, string>();

        void OnEnable()
        {
            renderersProperty = serializedObject.FindProperty(nameof(MeshSubdivider.renderers));
            amount = serializedObject.FindProperty(nameof(MeshSubdivider.amount));
            saveFolder = serializedObject.FindProperty(nameof(MeshSubdivider.saveFolder));
        }

        public override void OnInspectorGUI()
        {
            var subdivider = (MeshSubdivider)target;

            // NDMF の PublishedValue は同じ値の代入でも通知するので、変わったときだけ代入する。
            EditorGUI.BeginChangeCheck();
            var previewEnabled = EditorGUILayout.Toggle("プレビュー", MeshSubdividerPreview.Enabled);
            if (EditorGUI.EndChangeCheck()) MeshSubdividerPreview.Enabled = previewEnabled;

            serializedObject.UpdateIfRequiredOrScript();
            var own = SubdividerScene.GetTargetRenderers(subdivider).Find(r => r.gameObject == subdivider.gameObject);
            if (own != null)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField("このオブジェクトのメッシュ", own, typeof(Renderer), true);
                }
            }
            EditorGUILayout.PropertyField(renderersProperty, new GUIContent("対象メッシュ"));
            EditorGUILayout.LabelField("全体の細分量");
            using (new EditorGUI.IndentLevelScope())
            {
                AmountGUI.Draw(amount, true);
            }
            EditorGUILayout.PropertyField(saveFolder, new GUIContent("保存先フォルダ"));
            if (string.IsNullOrEmpty(saveFolder.stringValue))
            {
                EditorGUILayout.LabelField(
                    "空欄: " + MeshSubdividerExporter.DefaultFolder + "/<ルート名>",
                    EditorStyles.miniLabel);
            }
            serializedObject.ApplyModifiedProperties();

            if (GUILayout.Button("範囲を追加"))
            {
                estimates.Clear();
                AddVolume(subdivider);
                GUIUtility.ExitGUI();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("書き出し")) Run(() => MeshSubdividerExporter.Export(subdivider));
                if (GUILayout.Button("元に戻す")) Run(() => MeshSubdividerExporter.Revert(subdivider));
            }

            EditorGUILayout.Space();
            var renderers = SubdividerScene.GetTargetRenderers(subdivider);
            foreach (var renderer in renderers)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.ObjectField(renderer, typeof(Renderer), true);
                    }
                    var exported = SubdividerScene.IsExported(subdivider, renderer);
                    GUILayout.Label(exported ? "書き出し済み（ビルド時は何もしない）" : "未書き出し（ビルド時に細分化）", GUILayout.Width(220));
                }
                if (estimates.TryGetValue(renderer, out var estimate))
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        EditorGUILayout.LabelField(estimate, WrappedMiniLabel);
                    }
                }
            }

            if (GUILayout.Button("見積もり"))
            {
                Estimate(subdivider, renderers);
                GUIUtility.ExitGUI();
            }
        }

        static GUIStyle wrappedMiniLabel;

        static GUIStyle WrappedMiniLabel
        {
            get
            {
                if (wrappedMiniLabel == null) wrappedMiniLabel = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
                return wrappedMiniLabel;
            }
        }

        void Run(Action action)
        {
            estimates.Clear();
            try
            {
                action();
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog(MeshSubdividerExporter.Title, e.Message, "OK");
            }
            GUIUtility.ExitGUI();
        }

        static void AddVolume(MeshSubdivider subdivider)
        {
            var go = new GameObject("SubdivideVolume");
            Undo.RegisterCreatedObjectUndo(go, AddVolumeUndoName);
            go.transform.SetParent(subdivider.transform, false);
            var lossy = subdivider.transform.lossyScale;
            go.transform.localScale = new Vector3(Fit(lossy.x), Fit(lossy.y), Fit(lossy.z));
            go.AddComponent<SubdivideVolume>();
            Selection.activeGameObject = go;
        }

        static float Fit(float parentScale)
        {
            return parentScale == 0f ? 1f : NewVolumeSize / parentScale;
        }

        void Estimate(MeshSubdivider subdivider, List<Renderer> renderers)
        {
            estimates.Clear();
            var rules = SubdividerScene.CollectRules(subdivider);
            try
            {
                for (var i = 0; i < renderers.Count; i++)
                {
                    var renderer = renderers[i];
                    EditorUtility.DisplayProgressBar(MeshSubdividerExporter.Title, renderer.name, (float)i / renderers.Count);
                    estimates[renderer] = EstimateRenderer(subdivider, renderer, rules);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        static string EstimateRenderer(MeshSubdivider subdivider, Renderer renderer, IReadOnlyList<SubdivisionRule> rules)
        {
            var current = SubdividerScene.GetMesh(renderer);
            var vertexAfter = NoChangeText;
            var triangleAfter = NoChangeText;
            var result = SubdividerScene.SubdivideRenderer(renderer, SubdividerScene.GetSourceMesh(subdivider, renderer), rules);
            if (result != null)
            {
                vertexAfter = result.vertexCount.ToString();
                triangleAfter = TriangleCount(result).ToString();
                UnityEngine.Object.DestroyImmediate(result);
            }

            var positions = SubdividerScene.GetJudgePositions(renderer, current);
            var indices = SubdividerScene.WithReadable(current, MeshEdgeSplitter.CollectTriangleIndices);
            SplitJudge.EdgeLengthStats(positions, indices, out var average, out var max);
            return $"頂点 {current.vertexCount} → {vertexAfter} / 三角形 {TriangleCount(current)} → {triangleAfter} / 辺の長さ 平均 {average:0.0000} m・最大 {max:0.0000} m";
        }

        static int TriangleCount(Mesh mesh)
        {
            var count = 0;
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) == MeshTopology.Triangles) count += (int)mesh.GetIndexCount(s) / 3;
            }
            return count;
        }
    }
}
