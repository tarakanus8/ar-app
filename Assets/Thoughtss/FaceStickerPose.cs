using UnityEngine;

namespace Thoughtss
{
    internal sealed class FaceStickerPose
    {
        private const float Gap = .025f;
        private const float Width = .16f;
        private const float Height = Width * ThoughtBubble.Height / ThoughtBubble.Width;

        private bool hasPose;
        private bool flipHorizontal;
        private Quaternion orientation;
        private Vector3 forehead;

        public void Reset() => hasPose = false;

        public bool TryProject(Camera camera, Transform face, Vector3 foreheadVertex, float elapsed,
            out StickerQuad quad)
        {
            Vector3 target = face.TransformPoint(foreheadVertex);
            if (!hasPose)
            {
                forehead = target;
                orientation = face.rotation;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-Mathf.Max(0, elapsed) * 24f);
                forehead = Vector3.Lerp(forehead, target, blend);
                orientation = Quaternion.Slerp(orientation, face.rotation, blend);
            }

            Vector3 up = orientation * Vector3.up;
            Vector3 half = orientation * Vector3.right * (Width * .5f);
            Vector3 bottom = forehead + up * Gap;
            Vector3 top = bottom + up * Height;
            Vector3 bottomLeft = camera.WorldToViewportPoint(bottom - half);
            Vector3 bottomRight = camera.WorldToViewportPoint(bottom + half);
            Vector3 topLeft = camera.WorldToViewportPoint(top - half);
            Vector3 topRight = camera.WorldToViewportPoint(top + half);

            quad = new StickerQuad(bottomLeft, bottomRight, topLeft, topRight);
            if (!(bottomLeft.z > camera.nearClipPlane && bottomRight.z > camera.nearClipPlane &&
                topLeft.z > camera.nearClipPlane && topRight.z > camera.nearClipPlane))
                return false;

            float area = quad.SignedArea;
            const float minimumArea = .0001f;
            if (!hasPose)
            {
                if (Mathf.Abs(area) <= minimumArea)
                    return false;

                flipHorizontal = area < 0;
                hasPose = true;
            }

            if (flipHorizontal)
                quad = new StickerQuad(bottomRight, bottomLeft, topRight, topLeft);
            return quad.SignedArea > minimumArea;
        }
    }
}
