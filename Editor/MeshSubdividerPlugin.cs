using System;
using System.Collections.Generic;
using nadena.dev.ndmf;
using Narazaka.VRChat.MeshSubdivider.Editor;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: ExportsPlugin(typeof(MeshSubdividerPlugin))]

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public class MeshSubdividerPlugin : Plugin<MeshSubdividerPlugin>
    {
        public override string QualifiedName => "net.narazaka.vrchat.mesh-subdivider";

        public override string DisplayName => "Mesh Subdivider";

        protected override void Configure()
        {
            // 細分化後のメッシュにシェイプキーが転写されるよう、BlendShape Transfer より先に実行する。
            // BlendShape Transfer は Modular Avatar より先に動くので、その有無で順序が変わらないよう Modular Avatar も明示する。
            InPhase(BuildPhase.Transforming)
                .BeforePlugin("jp.zunta.blendshape-transfer")
                .BeforePlugin("nadena.dev.modular-avatar")
                .Run("Subdivide meshes", Execute)
                .PreviewingWith(new MeshSubdividerPreview());
        }

        static bool IsExported(IObjectRegistry registry, MeshSubdivider subdivider, Renderer renderer)
        {
            if (SubdividerScene.IsExported(subdivider, renderer)) return true;
            var record = SubdividerScene.FindRecord(subdivider, renderer);
            var current = SubdividerScene.GetMesh(renderer);
            if (record == null || record.subdividedMesh == null || current == null) return false;
            var recorded = registry.GetReference(record.subdividedMesh, false);
            return recorded != null && recorded.Equals(registry.GetReference(current, false));
        }

        public static void Execute(BuildContext context)
        {
            var root = context.AvatarRootObject;
            var subdividers = root.GetComponentsInChildren<MeshSubdivider>(true);
            var jobs = new List<(MeshSubdivider subdivider, List<SubdivisionRule> rules, List<Renderer> renderers)>();
            foreach (var subdivider in subdividers)
            {
                jobs.Add((subdivider, SubdividerScene.CollectRules(subdivider), SubdividerScene.GetTargetRenderers(subdivider)));
            }

            var registry = (IObjectRegistry)context.ObjectRegistry;
            var processed = new HashSet<Renderer>();
            foreach (var (subdivider, rules, renderers) in jobs)
            {
                foreach (var renderer in renderers)
                {
                    if (!renderer.transform.IsChildOf(root.transform)) continue;
                    if (!processed.Add(renderer)) continue;
                    if (IsExported(registry, subdivider, renderer)) continue;
                    using (ErrorReport.WithContextObject(renderer))
                    {
                        try
                        {
                            var original = SubdividerScene.GetMesh(renderer);
                            var result = SubdividerScene.SubdivideRenderer(renderer, original, rules);
                            if (result == null) continue;
                            registry.RegisterReplacedObject(original, result);
                            SubdividerScene.SetMesh(renderer, result);
                        }
                        catch (Exception e)
                        {
                            ErrorReport.ReportException(e);
                        }
                    }
                }
            }

            foreach (var subdivider in subdividers) Object.DestroyImmediate(subdivider);
            foreach (var volume in root.GetComponentsInChildren<SubdivideVolume>(true)) Object.DestroyImmediate(volume);
        }
    }
}
