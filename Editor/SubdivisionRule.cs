using System;
using UnityEngine;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public sealed class SubdivisionRule
    {
        readonly bool _everywhere;
        readonly VolumeShape _shape;
        readonly Matrix4x4 _worldToLocal;

        public SubdivisionMode Mode { get; }
        public int Levels { get; }
        public float TargetEdgeLength { get; }
        public int MaxLevels { get; }
        public bool IsValid { get; }

        SubdivisionRule(bool everywhere, VolumeShape shape, Matrix4x4 worldToLocal, SubdivisionAmount amount)
        {
            _everywhere = everywhere;
            _shape = shape;
            _worldToLocal = worldToLocal;
            Mode = amount.mode;
            Levels = Mathf.Clamp(amount.levels, SubdivisionAmount.MinLevels, SubdivisionAmount.MaxLevelsForLevels);
            TargetEdgeLength = amount.targetEdgeLength;
            MaxLevels = Mathf.Clamp(amount.maxLevels, SubdivisionAmount.MinMaxLevels, SubdivisionAmount.MaxMaxLevels);
            IsValid = Mode != SubdivisionMode.None
                && (Mode != SubdivisionMode.TargetEdgeLength || TargetEdgeLength > 0f)
                && (everywhere || IsFinite(worldToLocal));
        }

        public static SubdivisionRule Everywhere(SubdivisionAmount amount)
        {
            return new SubdivisionRule(true, VolumeShape.Box, Matrix4x4.identity, amount);
        }

        public static SubdivisionRule Volume(VolumeShape shape, Matrix4x4 worldToLocal, SubdivisionAmount amount)
        {
            return new SubdivisionRule(false, shape, worldToLocal, amount);
        }

        public bool Contains(Vector3 worldPosition)
        {
            if (_everywhere) return true;
            var p = _worldToLocal.MultiplyPoint3x4(worldPosition);
            if (_shape == VolumeShape.Sphere) return p.sqrMagnitude <= 0.25f;
            return Math.Abs(p.x) <= 0.5f && Math.Abs(p.y) <= 0.5f && Math.Abs(p.z) <= 0.5f;
        }

        static bool IsFinite(Matrix4x4 m)
        {
            if (m.determinant == 0f) return false;
            for (var i = 0; i < 16; i++)
            {
                if (float.IsNaN(m[i]) || float.IsInfinity(m[i])) return false;
            }
            return true;
        }
    }
}
