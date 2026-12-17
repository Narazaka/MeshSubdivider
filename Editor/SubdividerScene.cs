using System;
using System.Collections.Generic;
using nadena.dev.ndmf.runtime;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public static class SubdividerScene
    {
        public static Transform FindScopeRoot(Component component)
        {
            var avatar = RuntimeUtil.FindAvatarInParents(component.transform);
            return avatar != null ? avatar : component.transform.root;
        }

        public static List<Renderer> GetTargetRenderers(MeshSubdivider subdivider)
        {
            var result = new List<Renderer>();
            var candidates = new List<Renderer>(subdivider.renderers);
            candidates.Insert(0, subdivider.GetComponent<Renderer>());
            foreach (var renderer in candidates)
            {
                if (renderer == null) continue;
                if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) continue;
                if (GetMesh(renderer) == null) continue;
                if (result.Contains(renderer)) continue;
                result.Add(renderer);
            }
            return result;
        }

        public static List<SubdivisionRule> CollectRules(MeshSubdivider subdivider)
        {
            var rules = new List<SubdivisionRule>();
            if (subdivider.amount.mode != SubdivisionMode.None) rules.Add(SubdivisionRule.Everywhere(subdivider.amount));
            foreach (var volume in FindScopeRoot(subdivider).GetComponentsInChildren<SubdivideVolume>(true))
            {
                if (!volume.enabled || !volume.gameObject.activeInHierarchy) continue;
                rules.Add(SubdivisionRule.Volume(volume.shape, volume.transform.worldToLocalMatrix, volume.amount));
            }
            return rules;
        }

        public static Mesh GetMesh(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            var filter = renderer.GetComponent<MeshFilter>();
            return filter != null ? filter.sharedMesh : null;
        }

        public static void SetMesh(Renderer renderer, Mesh mesh)
        {
            if (renderer is SkinnedMeshRenderer skinned)
            {
                skinned.sharedMesh = mesh;
                return;
            }
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter != null) filter.sharedMesh = mesh;
        }

        public static Object GetMeshOwner(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer) return renderer;
            return renderer.GetComponent<MeshFilter>();
        }

        public static Vector3[] GetJudgePositions(Renderer renderer, Mesh mesh)
        {
            var positions = renderer is SkinnedMeshRenderer skinned ? BakePositions(skinned, mesh) : WithReadable(mesh, m => m.vertices);
            var localToWorld = renderer.transform.localToWorldMatrix;
            for (var i = 0; i < positions.Length; i++) positions[i] = localToWorld.MultiplyPoint3x4(positions[i]);
            return positions;
        }

        static Vector3[] BakePositions(SkinnedMeshRenderer skinned, Mesh mesh)
        {
            var current = skinned.sharedMesh;
            var baked = new Mesh();
            try
            {
                if (current != mesh) skinned.sharedMesh = mesh;
                skinned.BakeMesh(baked, true);
                return baked.vertices;
            }
            finally
            {
                if (current != mesh) skinned.sharedMesh = current;
                Object.DestroyImmediate(baked);
            }
        }

        public static Mesh SubdivideRenderer(Renderer renderer, Mesh source, IReadOnlyList<SubdivisionRule> rules)
        {
            if (source == null) return null;
            var judgePositions = GetJudgePositions(renderer, source);
            var result = WithReadable(source, readable => Subdivider.Subdivide(readable, judgePositions, rules));
            if (result != null) result.name = source.name + MeshEdgeSplitter.SubdividedSuffix;
            return result;
        }

        public static T WithReadable<T>(Mesh mesh, Func<Mesh, T> action)
        {
            if (mesh.isReadable) return action(mesh);
            var readable = Object.Instantiate(mesh);
            try
            {
                if (!readable.isReadable)
                {
                    var serialized = new SerializedObject(readable);
                    serialized.FindProperty("m_IsReadable").boolValue = true;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                return action(readable);
            }
            finally
            {
                Object.DestroyImmediate(readable);
            }
        }

        public static SubdividedMeshRecord FindRecord(MeshSubdivider subdivider, Renderer renderer)
        {
            foreach (var record in subdivider.records)
            {
                if (record != null && record.renderer == renderer) return record;
            }
            return null;
        }

        public static bool IsExported(MeshSubdivider subdivider, Renderer renderer)
        {
            var record = FindRecord(subdivider, renderer);
            return record != null && record.subdividedMesh != null && GetMesh(renderer) == record.subdividedMesh;
        }

        public static Mesh GetSourceMesh(MeshSubdivider subdivider, Renderer renderer)
        {
            if (IsExported(subdivider, renderer))
            {
                var original = FindRecord(subdivider, renderer).originalMesh;
                if (original != null) return original;
            }
            return GetMesh(renderer);
        }
    }
}
