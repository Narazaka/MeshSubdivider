using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    [CustomEditor(typeof(SubdivideVolume))]
    [CanEditMultipleObjects]
    public class SubdivideVolumeEditor : UnityEditor.Editor
    {
        static readonly Color VolumeColor = new Color(1f, 0.55f, 0.1f);
        const float LineAlpha = 0.7f;
        const float FaceAlpha = 0.15f;

        static readonly string[] ShapeNames = { "箱", "球" };
        static readonly int[] ShapeValues = { (int)VolumeShape.Box, (int)VolumeShape.Sphere };

        public override void OnInspectorGUI()
        {
            serializedObject.UpdateIfRequiredOrScript();
            AmountGUI.Popup("形", serializedObject.FindProperty(nameof(SubdivideVolume.shape)), ShapeNames, ShapeValues);
            EditorGUILayout.LabelField("細分量");
            using (new EditorGUI.IndentLevelScope())
            {
                AmountGUI.Draw(serializedObject.FindProperty(nameof(SubdivideVolume.amount)), false);
            }
            serializedObject.ApplyModifiedProperties();
        }

        [DrawGizmo(GizmoType.InSelectionHierarchy)]
        static void DrawGizmo(SubdivideVolume volume, GizmoType gizmoType)
        {
            if (!volume.enabled || !volume.gameObject.activeInHierarchy) return;
            var color = VolumeColor;
            var sphere = volume.shape == VolumeShape.Sphere;
            var matrix = volume.transform.localToWorldMatrix;

            var material = FaceMaterial;
            color.a = FaceAlpha;
            material.SetColor("_Color", color);
            material.SetPass(0);
            Graphics.DrawMeshNow(sphere ? SphereMesh : CubeMesh, matrix);

            color.a = LineAlpha;
            var oldZTest = Handles.zTest;
            using (new Handles.DrawingScope(color, matrix))
            {
                Handles.zTest = CompareFunction.LessEqual;
                if (sphere)
                {
                    Handles.DrawWireDisc(Vector3.zero, Vector3.right, 0.5f);
                    Handles.DrawWireDisc(Vector3.zero, Vector3.up, 0.5f);
                    Handles.DrawWireDisc(Vector3.zero, Vector3.forward, 0.5f);
                }
                else Handles.DrawWireCube(Vector3.zero, Vector3.one);
            }
            Handles.zTest = oldZTest;
        }

        static Material faceMaterial;
        static Mesh cubeMesh;
        static Mesh sphereMesh;

        static Mesh CubeMesh
        {
            get
            {
                if (cubeMesh == null) cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                return cubeMesh;
            }
        }

        static Mesh SphereMesh
        {
            get
            {
                if (sphereMesh == null) sphereMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                return sphereMesh;
            }
        }

        static Material FaceMaterial
        {
            get
            {
                if (faceMaterial == null)
                {
                    faceMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                    faceMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    faceMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    faceMaterial.SetInt("_Cull", (int)CullMode.Off);
                    faceMaterial.SetInt("_ZWrite", 0);
                    faceMaterial.SetInt("_ZTest", (int)CompareFunction.LessEqual);
                }
                return faceMaterial;
            }
        }
    }
}
