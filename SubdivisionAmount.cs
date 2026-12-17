using System;

namespace Narazaka.VRChat.MeshSubdivider
{
    public enum SubdivisionMode
    {
        None = 0,
        Levels = 1,
        TargetEdgeLength = 2,
    }

    [Serializable]
    public class SubdivisionAmount
    {
        public const int MinLevels = 1;
        public const int MaxLevelsForLevels = 3;
        public const int MinMaxLevels = 1;
        public const int MaxMaxLevels = 5;

        public SubdivisionMode mode;
        public int levels = 1;
        public float targetEdgeLength = 0.01f;
        public int maxLevels = 3;
    }
}
