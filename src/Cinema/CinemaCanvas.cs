using UnityEngine;
using UnityEngine.Rendering;

namespace WebsiteMOTD
{
    /// <summary>
    /// A picture that is put together on the graphics card, one square after the other: other pictures, photos, letters
    /// and plain colour. The photo booth's strips are made on one, and so is what its glass shows. All places are in dots,
    /// from the upper left corner. How each is drawn is in the second pass of Photo.shader.
    /// </summary>
    internal sealed class CinemaCanvas
    {
        private static readonly int Drawn = Shader.PropertyToID("_Picture"), Part = Shader.PropertyToID("_Part"), Tint = Shader.PropertyToID("_Tint"),
            Size = Shader.PropertyToID("_Canvas"), Place = Shader.PropertyToID("_Rect"), Tone = Shader.PropertyToID("_Tone"), Seed = Shader.PropertyToID("_Seed");
        private const int Pass = 1;
        private const float Gap = 0.05f, Space = 0.3f;      // between two letters, and between two words, for letters of height 1

        /// <summary>All of a picture, and the same as in a mirror.</summary>
        public static readonly Rect All = new Rect(0f, 0f, 1f, 1f), Mirrored = new Rect(1f, 0f, -1f, 1f);

        public readonly RenderTexture Sheet;
        private readonly CommandBuffer orders = new CommandBuffer { name = "MOTD canvas" };
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Mesh square;
        private readonly Material paint;

        /// <param name="square">A piece of 1 x 1 with a picture on it, and <paramref name="paint"/> is made of Photo.shader.</param>
        public CinemaCanvas(string name, int width, int height, Mesh square, Material paint)
        {
            Sheet = MakeSheet(name, width, height);
            this.square = square;
            this.paint = paint;
        }

        /// <summary>For a picture that is seen from near and from far.</summary>
        public static RenderTexture MakeSheet(string name, int width, int height) => new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "MOTD " + name, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 8,
        };

        /// <summary>What is on it already stays, until something is drawn over it.</summary>
        public void Begin()
        {
            orders.Clear();
            orders.SetRenderTarget(Sheet);
        }

        public void End()
        {
            var before = RenderTexture.active;
            Graphics.ExecuteCommandBuffer(orders);
            RenderTexture.active = before;
            Sheet.GenerateMips();
        }

        public void Remove()
        {
            orders.Release();
            Sheet.Release();
            Object.Destroy(Sheet);
        }

        public void Picture(Texture picture, Rect at, Rect part, Color tint, float corner = 0f) => Put(picture, at, part, tint, new Vector4(0f, 0f, 0f, corner), 0f);

        public void Plain(Rect at, Color color, float corner = 0f) => Put(Texture2D.whiteTexture, at, All, color, new Vector4(2f, 0f, 0f, corner), 0f);

        /// <summary>As paper keeps it. grey, brown: how much of its colours is gone, and how much of a brown there is instead.</summary>
        public void Photo(Texture photo, Rect at, Rect part, float grey, float brown, float seed, float corner = 0f) => Put(photo, at, part, Color.white, new Vector4(3f, grey, brown, corner), seed);

        /// <summary>
        /// A line of text as in <see cref="CinemaLetters"/>, which stands on y + height. align: 0 begins at x, 0.5 has its
        /// middle there, 1 ends there. What is wider than most gets smaller.
        /// </summary>
        public void Write(string text, float x, float y, float height, Color color, float align = 0f, float most = float.MaxValue)
        {
            var letters = CinemaBundle.Letters ? CinemaBundle.Letters.GetTexture("_Letters") : null;
            if (!letters || string.IsNullOrEmpty(text)) return;
            float wide = Width(text), size = Mathf.Min(height, most / wide), foot = y + (height + size) / 2f;
            x -= wide * size * align;
            foreach (char c in text)
            {
                if (CinemaLetters.Has(c, out var glyph))
                    Put(letters, new Rect(x + glyph.Lead * size, foot - (glyph.Drop + glyph.Height) * size, glyph.Width * size, glyph.Height * size), glyph.Uv, color, new Vector4(1f, 0f, 0f, 0f), 0f);
                x += Advance(c) * size;
            }
        }

        /// <summary>How wide a line gets, for letters of height 1.</summary>
        public static float Width(string text)
        {
            float wide = -Gap;
            foreach (char c in text) wide += Advance(c);
            return wide;
        }

        private static float Advance(char c) => (CinemaLetters.Has(c, out var glyph) ? glyph.Advance : Space) + Gap;

        private void Put(Texture picture, Rect at, Rect part, Color tint, Vector4 tone, float seed)
        {
            var linear = tint.linear;
            block.SetTexture(Drawn, picture);
            block.SetVector(Part, new Vector4(part.x, part.y, part.width, part.height));
            block.SetVector(Tint, new Vector4(linear.r, linear.g, linear.b, tint.a));
            block.SetVector(Size, new Vector4(Sheet.width, Sheet.height, 0f, 0f));
            block.SetVector(Place, new Vector4(at.x, at.y, at.width, at.height));
            block.SetVector(Tone, tone);
            block.SetVector(Seed, new Vector4(seed, 0f, 0f, 0f));
            orders.DrawMesh(square, Matrix4x4.identity, paint, 0, Pass, block);
        }
    }
}
