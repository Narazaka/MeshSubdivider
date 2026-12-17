using System;
using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider
{
    [Serializable]
    public class SubdividedMeshRecord
    {
        public Renderer renderer;
        public Mesh originalMesh;
        public Mesh subdividedMesh;
    }

    [AddComponentMenu("Mesh Subdivider/Mesh Subdivider")]
    public class MeshSubdivider : MonoBehaviour, INDMFEditorOnly
    {
        public List<Renderer> renderers = new List<Renderer>();
        public SubdivisionAmount amount = new SubdivisionAmount();
        public string saveFolder = "";
        public List<SubdividedMeshRecord> records = new List<SubdividedMeshRecord>();
    }
}
