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
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("nadena.dev.modular-avatar")
                .AfterPlugin("nadena.dev.modular-avatar.late-transform-stages")
                .Run("Subdivide meshes", Execute);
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
