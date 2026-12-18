using UnityEngine;

namespace Thoughtss
{
    internal readonly struct StickerQuad
    {
        public readonly Vector3 BottomLeft, BottomRight, TopLeft, TopRight;

        public StickerQuad(Vector3 bottomLeft, Vector3 bottomRight, Vector3 topLeft, Vector3 topRight)
        {
            BottomLeft = bottomLeft;
            BottomRight = bottomRight;
            TopLeft = topLeft;
            TopRight = topRight;
        }

        public float SignedArea
        {
            get
            {
                Vector3 side = BottomRight - BottomLeft;
                Vector3 rise = TopLeft - BottomLeft;
                return side.x * rise.y - side.y * rise.x;
            }
        }

        public Vector2 Point(float x, float y)
        {
            Vector3 bottom = Vector3.LerpUnclamped(Homogeneous(BottomLeft), Homogeneous(BottomRight), x);
            Vector3 top = Vector3.LerpUnclamped(Homogeneous(TopLeft), Homogeneous(TopRight), x);
            Vector3 position = Vector3.LerpUnclamped(bottom, top, y);
            return new Vector2(position.x, position.y) / position.z;
        }

        private static Vector3 Homogeneous(Vector3 point) =>
            new Vector3(point.x * point.z, point.y * point.z, point.z);
    }
}
