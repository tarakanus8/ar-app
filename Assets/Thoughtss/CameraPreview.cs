using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Thoughtss
{
    internal sealed class CameraPreview : RawImage
    {
        private Matrix4x4 display;
        private Matrix4x4 pendingDisplay;
        private Texture2D image;
        private XRCpuImage.AsyncConversion conversion;
        private Vector2Int dimensions;
        private bool converting;
        private bool showing;
        private float nextFrame;

        public void ReadFrame(ARCameraManager camera, ARCameraFrameEventArgs frame)
        {
            if (converting)
            {
                var state = conversion.status;
                if (state == XRCpuImage.AsyncConversionStatus.Processing)
                    return;

                if (state == XRCpuImage.AsyncConversionStatus.Ready)
                {
                    if (image == null || image.width != dimensions.x || image.height != dimensions.y)
                    {
                        if (image != null)
                            Destroy(image);

                        image = new Texture2D(dimensions.x, dimensions.y, TextureFormat.RGBA32, false)
                        {
                            wrapMode = TextureWrapMode.Clamp,
                            filterMode = FilterMode.Bilinear
                        };
                        texture = image;
                    }

                    image.LoadRawTextureData(conversion.GetData<byte>());
                    image.Apply(false);
                    display = pendingDisplay;
                    FrameNumber++;
                    SetVerticesDirty();
                    if (!showing)
                    {
                        showing = true;
                        color = Color.white;
                    }
                }

                conversion.Dispose();
                converting = false;
            }

            if (!frame.displayMatrix.HasValue || Time.unscaledTime < nextFrame)
                return;

            nextFrame = Time.unscaledTime + 1f / 30f;
            if (!camera.TryAcquireLatestCpuImage(out var cpuImage))
                return;

            using (cpuImage)
            {
                float scale = Mathf.Min(1f, 720f / Mathf.Max(cpuImage.width, cpuImage.height));
                dimensions = new Vector2Int(
                    Mathf.Max(2, Mathf.FloorToInt(cpuImage.width * scale) & ~1),
                    Mathf.Max(2, Mathf.FloorToInt(cpuImage.height * scale) & ~1));
                pendingDisplay = frame.displayMatrix.Value.transpose;
                conversion = cpuImage.ConvertAsync(new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt(0, 0, cpuImage.width, cpuImage.height),
                    outputDimensions = dimensions,
                    outputFormat = TextureFormat.RGBA32,
                    transformation = XRCpuImage.Transformation.None
                });
                converting = true;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            base.OnPopulateMesh(vertices);
            if (!HasFrame)
                return;

            Rect viewport = VisibleViewport();
            var vertex = default(UIVertex);
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                vertex.uv0 = display * new Vector4(
                    viewport.xMin + vertex.uv0.x * viewport.width,
                    viewport.yMin + vertex.uv0.y * viewport.height, 1f, 0f);
                vertices.SetUIVertex(vertex, i);
            }
        }

        private Rect VisibleViewport()
        {
            Rect bounds = rectTransform.rect;
            return HasFrame && bounds.width > 0f && bounds.height > 0f
                ? AspectFillCrop(display, image.width, image.height, bounds.width / bounds.height)
                : new Rect(0f, 0f, 1f, 1f);
        }

        internal static Rect AspectFillCrop(Matrix4x4 display, int imageWidth, int imageHeight, float aspect)
        {
            float horizontal = new Vector2(display.m00 * imageWidth, display.m10 * imageHeight).magnitude;
            float vertical = new Vector2(display.m01 * imageWidth, display.m11 * imageHeight).magnitude;
            if (!(horizontal > 0f && vertical > 0f && aspect > 0f))
                return new Rect(0f, 0f, 1f, 1f);

            float mappedAspect = horizontal / vertical;
            float width = Mathf.Min(1f, aspect / mappedAspect);
            float height = Mathf.Min(1f, mappedAspect / aspect);
            return new Rect((1f - width) * .5f, (1f - height) * .5f, width, height);
        }

        public StickerQuad ProjectToPreview(StickerQuad viewport)
        {
            Rect bounds = rectTransform.rect;
            Rect visible = VisibleViewport();
            return new StickerQuad(Map(viewport.BottomLeft), Map(viewport.BottomRight),
                Map(viewport.TopLeft), Map(viewport.TopRight));

            Vector3 Map(Vector3 point) => new Vector3(
                Mathf.LerpUnclamped(bounds.xMin, bounds.xMax, (point.x - visible.xMin) / visible.width),
                Mathf.LerpUnclamped(bounds.yMin, bounds.yMax, (point.y - visible.yMin) / visible.height),
                point.z);
        }

        public bool HasFrame => showing && image != null;

        public int FrameNumber { get; private set; }

        public void CopyFace(float[] m, int width, int height, sbyte[] rgba)
        {
            var pixels = image.GetRawTextureData<Color32>();
            int w = image.width, h = image.height;
            Vector4 row = display * new Vector4(m[2] / width, 1f - m[3] / height, 1f, 0f);
            Vector4 dx = display * new Vector4(m[0] / width, -m[1] / height, 0f, 0f);
            Vector4 dy = display * new Vector4(-m[1] / width, -m[0] / height, 0f, 0f);
            int k = 0;
            for (int y = 0; y < 112; y++, row += dy)
            {
                Vector4 uv = row;
                for (int x = 0; x < 112; x++, uv += dx)
                {
                    float u = Mathf.Clamp(uv.x * w - .5f, 0f, w - 1);
                    float v = Mathf.Clamp(uv.y * h - .5f, 0f, h - 1);
                    int left = (int)u, top = (int)v, right = Mathf.Min(w - 1, left + 1);
                    int a = top * w, b = Mathf.Min(h - 1, top + 1) * w;
                    var first = Color32.Lerp(pixels[a + left], pixels[a + right], u - left);
                    var next = Color32.Lerp(pixels[b + left], pixels[b + right], u - left);
                    var color = Color32.Lerp(first, next, v - top);
                    rgba[k++] = unchecked((sbyte)color.r);
                    rgba[k++] = unchecked((sbyte)color.g);
                    rgba[k++] = unchecked((sbyte)color.b);
                    rgba[k++] = -1;
                }
            }
        }

        public byte[] CapturePng()
        {
            if (!HasFrame)
                return null;

            const int outputWidth = 720;
            int outputHeight = Mathf.RoundToInt(outputWidth * rectTransform.rect.height / rectTransform.rect.width);
            var pixels = image.GetPixels32();
            var photoPixels = new Color32[outputWidth * outputHeight];
            Rect viewport = VisibleViewport();
            Vector4 row = display * new Vector4(viewport.xMin, viewport.yMin, 1f, 0f);
            Vector4 stepX = display * new Vector4(viewport.width / outputWidth, 0f, 0f, 0f);
            Vector4 stepY = display * new Vector4(0f, viewport.height / outputHeight, 0f, 0f);
            row += (stepX + stepY) * .5f;

            for (int y = 0; y < outputHeight; y++)
            {
                Vector4 uv = row;
                int outputRow = y * outputWidth;
                for (int x = 0; x < outputWidth; x++)
                {
                    int inputX = Mathf.Clamp((int)(uv.x * image.width), 0, image.width - 1);
                    int inputY = Mathf.Clamp((int)(uv.y * image.height), 0, image.height - 1);
                    photoPixels[outputRow + x] = pixels[inputY * image.width + inputX];
                    uv += stepX;
                }
                row += stepY;
            }

            var photo = new Texture2D(outputWidth, outputHeight, TextureFormat.RGB24, false);
            try
            {
                photo.SetPixels32(photoPixels);
                return photo.EncodeToPNG();
            }
            finally
            {
                Destroy(photo);
            }
        }

        public float[] PhotoCorners(StickerQuad local)
        {
            Rect bounds = rectTransform.rect;
            var corners = new float[8];
            Copy(0, local.TopLeft);
            Copy(2, local.TopRight);
            Copy(4, local.BottomRight);
            Copy(6, local.BottomLeft);
            return corners;

            void Copy(int index, Vector3 point)
            {
                corners[index] = (point.x - bounds.xMin) / bounds.width;
                corners[index + 1] = (bounds.yMax - point.y) / bounds.height;
            }
        }

        public void ResetFrame()
        {
            if (converting)
                conversion.Dispose();

            converting = false;
            showing = false;
            nextFrame = 0f;
            color = Color.clear;
        }

        protected override void OnDestroy()
        {
            ResetFrame();
            if (image != null)
                Destroy(image);
            base.OnDestroy();
        }
    }
}
