using nadena.dev.ndmf;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider
{
    public enum VolumeShape
    {
        Box = 0,
        Sphere = 1,
    }

    [AddComponentMenu("Mesh Subdivider/Subdivide Volume")]
    public class SubdivideVolume : MonoBehaviour, INDMFEditorOnly
    {
        public VolumeShape shape = VolumeShape.Box;
        public SubdivisionAmount amount = new SubdivisionAmount { mode = SubdivisionMode.Levels };

        void OnEnable() { }
    }
}
