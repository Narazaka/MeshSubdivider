using System;

namespace Narazaka.VRChat.MeshSubdivider.Editor
{
    public readonly struct Edge : IEquatable<Edge>
    {
        public readonly int A;
        public readonly int B;

        public Edge(int a, int b)
        {
            A = Math.Min(a, b);
            B = Math.Max(a, b);
        }

        public bool Equals(Edge other) => A == other.A && B == other.B;

        public override bool Equals(object obj) => obj is Edge other && Equals(other);

        public override int GetHashCode() => unchecked(A * 397) ^ B;

        public override string ToString() => $"({A}, {B})";
    }
}
