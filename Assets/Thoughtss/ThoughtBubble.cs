using UnityEngine;

namespace Thoughtss
{
    internal static class ThoughtBubble
    {
        public const int Width = 424;
        public const int Height = 154;

        public static Texture2D CreateTexture(Color fill)
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[Width * Height];
            var outline = new Color32(105, 75, 141, 255);
            for (int row = 0; row < Height; row++)
            for (int column = 0; column < Width; column++)
            {
                float x = column + .5f;
                float y = Height - row - .5f;
                float distance = Vector2.Distance(new Vector2(x, y),
                    new Vector2(Mathf.Clamp(x, 67, 357), 68)) - 66f;
                distance = Mathf.Min(distance, Vector2.Distance(new Vector2(x, y), new Vector2(214, 142)) - 6f);
                distance = Mathf.Min(distance, Vector2.Distance(new Vector2(x, y), new Vector2(203, 150)) - 3.5f);
                Color color = Color.Lerp(outline, fill, Mathf.Clamp01(-distance - 2f));
                color.a = Mathf.Clamp01(.5f - distance);
                pixels[row * Width + column] = color;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
