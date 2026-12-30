using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using Object = UnityEngine.Object;

namespace WebsiteMOTD
{
    /// <summary>
    /// A page's picture as a texture of the game's that stays the same one while the pictures change.
    ///
    /// WebView2 draws on the graphics card, and its pictures come over in textures that both can read, a few of them in
    /// turn. Each new one is drawn into <see cref="Texture"/>, so nobody else has to know about the turns, and so that
    /// it can have smaller versions of itself for far away. No pixel goes through the processor, unless the game draws
    /// with something else than Direct3D 11. Steam's browser only has them in memory.
    /// </summary>
    internal sealed class WebPicture
    {
        private readonly bool forTheWorld;
        private readonly Texture2D[] shared = new Texture2D[8];
        private int set;
        private Texture last;               // what Texture was drawn from

        private Texture2D bytes;            // for pictures that come in memory
        private bool isTaken, hasGaps;
        private long number;

        /// <param name="forTheWorld">It hangs somewhere in the rink: it gets smaller versions for looking at it from
        /// far away, and has its top row first, as the screens there expect. In a window it is the right way up.</param>
        public WebPicture(bool forTheWorld) { this.forTheWorld = forTheWorld; }

        /// <summary>Null until the first picture has come.</summary>
        public RenderTexture Texture { get; private set; }

        /// <summary>Counts the pictures.</summary>
        public int Count { get; private set; }

        /// <summary>Looks for a newer picture. True if there is one, or if <see cref="Texture"/> is another one now.</summary>
        public bool Update(int page)
        {
            if (Native.Motd_Take(page, out var frame) != 0) return Draw(Shared(frame));
            if (Native.Motd_AsBytes(page) != 0 && Read(page)) return Draw(bytes);
            return Restore();
        }

        /// <summary>
        /// A picture in memory that is only there for this moment: four bytes a pixel, its top row first. There is
        /// nothing in it where the page has no background, which is white in any other browser.
        /// </summary>
        public unsafe void Take(IntPtr pixels, int width, int height)
        {
            if (pixels == IntPtr.Zero || width <= 0 || height <= 0) return;
            var room = Room(width, height);
            UnsafeUtility.MemCpy(NativeArrayUnsafeUtility.GetUnsafePtr(room), (void*)pixels, room.Length);
            isTaken = hasGaps = true;
        }

        /// <summary>For pictures from <see cref="Take"/>. True if there was one, or if <see cref="Texture"/> is another one now.</summary>
        public bool Update()
        {
            if (!isTaken) return Restore();
            isTaken = false;
            bytes.Apply(false);
            return Draw(bytes);
        }

        /// <summary>
        /// The card forgets such textures now and then, as when the game goes full screen. A page that stands still
        /// would stay black.
        /// </summary>
        private bool Restore() => Texture && !Texture.IsCreated() && last && Draw(last);

        public void Destroy()
        {
            Forget();
            if (bytes) Object.Destroy(bytes);
            if (Texture) Object.Destroy(Texture);
            bytes = null;
            Texture = null;
            isTaken = false;
        }

        private void Forget()
        {
            for (int i = 0; i < shared.Length; i++)
            {
                if (shared[i]) Object.Destroy(shared[i]);
                shared[i] = null;
            }
            last = null;
        }

        private Texture2D Shared(in Native.Frame frame)
        {
            if (frame.Set != set)
            {
                Forget();
                set = frame.Set;
            }
            ref var texture = ref shared[frame.Slot];
            if (!texture)
            {
                texture = Texture2D.CreateExternalTexture(frame.Width, frame.Height, TextureFormat.BGRA32, false, false, frame.View);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
            }
            return texture;
        }

        /// <summary>The memory of the texture for such pictures. What is written there needs no other way to the card.</summary>
        private NativeArray<byte> Room(int width, int height)
        {
            if (!bytes || bytes.width != width || bytes.height != height)
            {
                if (bytes) Object.Destroy(bytes);
                bytes = new Texture2D(width, height, TextureFormat.BGRA32, false, QualitySettings.activeColorSpace != ColorSpace.Linear)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
            }
            return bytes.GetRawTextureData<byte>();
        }

        private unsafe bool Read(int page)
        {
            // Asks first how much there is: the page may have been made bigger.
            if (Native.Motd_Read(page, IntPtr.Zero, 0, number, out int width, out int height, out _) <= 0) return false;
            var room = Room(width, height);
            int read = Native.Motd_Read(page, (IntPtr)NativeArrayUnsafeUtility.GetUnsafePtr(room), room.Length, number, out _, out _, out long now);
            if (read != room.Length) return false;      // another size again in this very moment
            number = now;
            bytes.Apply(false);
            return true;
        }

        private bool Draw(Texture from)
        {
            if (!Texture || Texture.width != from.width || Texture.height != from.height)
            {
                if (Texture) Object.Destroy(Texture);
                Texture = new RenderTexture(from.width, from.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "MOTD Page",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = forTheWorld,
                    autoGenerateMips = false,
                    filterMode = forTheWorld ? FilterMode.Trilinear : FilterMode.Bilinear,
                    anisoLevel = forTheWorld ? 8 : 0,
                };
            }
            var before = RenderTexture.active;
            if (!hasGaps || !DrawOnWhite(from))
            {
                if (forTheWorld) Graphics.Blit(from, Texture);
                else Graphics.Blit(from, Texture, new Vector2(1f, -1f), new Vector2(0f, 1f));
            }
            if (forTheWorld) Texture.GenerateMips();
            RenderTexture.active = before;
            last = from;
            Count++;
            return true;
        }

        private static Material blending;

        private bool DrawOnWhite(Texture from)
        {
            if (!blending)
            {
                var shader = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
                if (!shader) return false;
                blending = new Material(shader) { name = "MOTD Page", hideFlags = HideFlags.HideAndDontSave };
            }
            blending.mainTexture = from;
            RenderTexture.active = Texture;
            GL.Clear(false, true, Color.white);
            GL.PushMatrix();
            GL.LoadOrtho();
            blending.SetPass(0);
            float below = forTheWorld ? 0f : 1f, above = 1f - below;
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);
            GL.TexCoord2(0f, below); GL.Vertex3(0f, 0f, 0f);
            GL.TexCoord2(0f, above); GL.Vertex3(0f, 1f, 0f);
            GL.TexCoord2(1f, above); GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(1f, below); GL.Vertex3(1f, 0f, 0f);
            GL.End();
            GL.PopMatrix();
            return true;
        }
    }
}
