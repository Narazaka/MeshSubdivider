using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using nadena.dev.ndmf.preview;
using nadena.dev.ndmf.runtime;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public class MeshSubdividerPreview : IRenderFilter
    {
        static readonly TogglablePreviewNode EnableNode = TogglablePreviewNode.Create(
            () => "Mesh Subdivider",
            qualifiedName: "net.narazaka.vrchat.mesh-subdivider/Preview",
            initialState: true);

        public static bool Enabled
        {
            get => EnableNode.IsEnabled.Value;
            set => EnableNode.IsEnabled.Value = value;
        }

        public IEnumerable<TogglablePreviewNode> GetPreviewControlNodes()
        {
            yield return EnableNode;
        }

        public bool IsEnabled(ComputeContext context) => context.Observe(EnableNode.IsEnabled);

        public ImmutableList<RenderGroup> GetTargetGroups(ComputeContext context)
        {
            return context.GetAvatarRoots()
                .SelectMany(root => CollectTargets(context, root).Keys)
                .Select(RenderGroup.For)
                .ToImmutableList();
        }

        public Task<IRenderFilterNode> Instantiate(RenderGroup group, IEnumerable<(Renderer, Renderer)> proxyPairs, ComputeContext context)
        {
            Mesh result = null;
            foreach (var (original, proxy) in proxyPairs)
            {
                if (proxy == null) continue;
                var avatar = RuntimeUtil.FindAvatarInParents(original.transform);
                if (avatar == null || !CollectTargets(context, avatar.gameObject).TryGetValue(original, out var rules)) continue;
                var source = SubdividerScene.GetMesh(proxy);
                if (source == null) continue;
                // 代理のスキンドメッシュは位置と回転だけを元からコピーしスケールを持たない。ボーンは元と同じなので、
                // 代理で頂点を計算するとビルド時の元のレンダラーと同じワールド座標になる。MeshRenderer の代理は元の Transform の値をコピーしないので元を使う。
                var judge = proxy is SkinnedMeshRenderer ? proxy : original;
                result = SubdividerScene.SubdivideRenderer(judge, source, rules);
            }
            return Task.FromResult<IRenderFilterNode>(new Node(result));
        }

        public static Dictionary<Renderer, List<SubdivisionRule>> CollectTargets(ComputeContext context, GameObject root)
        {
            var targets = new Dictionary<Renderer, List<SubdivisionRule>>();
            var processed = new HashSet<Renderer>();
            foreach (var subdivider in context.GetComponentsInChildren<MeshSubdivider>(root, true))
            {
                var rules = ObserveRules(context, root, subdivider);
                foreach (var renderer in ObserveTargetRenderers(context, subdivider))
                {
                    if (!renderer.transform.IsChildOf(root.transform)) continue;
                    if (!processed.Add(renderer)) continue;
                    if (SubdividerScene.IsExported(subdivider, renderer)) continue;
                    ObserveRendererPose(context, renderer);
                    if (rules.Count == 0) continue;
                    targets.Add(renderer, rules);
                }
            }
            return targets;
        }

        static List<SubdivisionRule> ObserveRules(ComputeContext context, GameObject root, MeshSubdivider subdivider)
        {
            context.Observe(subdivider, s => (s.amount.mode, s.amount.levels, s.amount.targetEdgeLength, s.amount.maxLevels));
            foreach (var volume in context.GetComponentsInChildren<SubdivideVolume>(root, true))
            {
                context.Observe(volume, v => (v.shape, v.amount.mode, v.amount.levels, v.amount.targetEdgeLength, v.amount.maxLevels));
                context.ActiveAndEnabled(volume);
                context.ObserveTransformPosition(volume.transform);
            }
            return SubdividerScene.CollectRules(subdivider);
        }

        static List<Renderer> ObserveTargetRenderers(ComputeContext context, MeshSubdivider subdivider)
        {
            context.Observe(subdivider, s => s.renderers.ToArray(), (a, b) => a.SequenceEqual(b));
            context.Observe(subdivider, s => s.records.Select(r => r == null ? default : (r.renderer, r.originalMesh, r.subdividedMesh)).ToArray(), (a, b) => a.SequenceEqual(b));
            context.GetComponent<Renderer>(subdivider.gameObject);
            foreach (var renderer in subdivider.renderers)
            {
                if (renderer != null) context.Observe(renderer, SubdividerScene.GetMesh);
            }
            return SubdividerScene.GetTargetRenderers(subdivider);
        }

        static void ObserveRendererPose(ComputeContext context, Renderer renderer)
        {
            context.ObserveTransformPosition(renderer.transform);
            if (!(renderer is SkinnedMeshRenderer skinned)) return;
            foreach (var bone in skinned.bones)
            {
                if (bone != null) context.ObserveTransformPosition(bone);
            }
            if (skinned.rootBone != null) context.ObserveTransformPosition(skinned.rootBone);
            context.Observe(skinned, s => Enumerable.Range(0, s.sharedMesh != null ? s.sharedMesh.blendShapeCount : 0).Select(s.GetBlendShapeWeight).ToArray(), (a, b) => a.SequenceEqual(b));
        }

        class Node : IRenderFilterNode
        {
            readonly Mesh _mesh;

            public Node(Mesh mesh)
            {
                _mesh = mesh;
            }

            public RenderAspects WhatChanged => RenderAspects.Mesh;

            public void OnFrame(Renderer original, Renderer proxy)
            {
                if (_mesh == null || proxy == null) return;
                SubdividerScene.SetMesh(proxy, _mesh);
            }

            public void Dispose()
            {
                if (_mesh != null) Object.DestroyImmediate(_mesh);
            }
        }
    }
}
