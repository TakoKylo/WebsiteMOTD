using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>
    /// The files with everything the cinema is made of: the model with its light, and its pictures and sounds.
    /// tools\cinema makes them. They are only open while the cinema is.
    /// </summary>
    internal static class CinemaBundle
    {
        // The model comes first. It wants its pictures from the others, which have to be open by then; the last has the sounds as well.
        private static readonly string[] Files = { "palace.bundle", "prints.bundle", "pictures.bundle" };
        private static readonly List<AssetBundleCreateRequest> opened = new List<AssetBundleCreateRequest>();
        private static readonly List<AssetBundleRequest> reading = new List<AssetBundleRequest>();
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        /// <summary>The whole building. Null until it is loaded, or if the file isn't any good.</summary>
        public static GameObject Model { get; private set; }

        /// <summary>The letters on the marquee: what they are made of, and where each is in the picture of them.</summary>
        public static Material Letters { get; private set; }
        public static string Glyphs { get; private set; }

        /// <summary>The light in the air, for players (see <see cref="CinemaLight"/>).</summary>
        public static byte[] Air { get; private set; }

        public static AudioClip Clip(string name) => clips.TryGetValue(name, out var clip) ? clip : null;

        /// <summary>All of a set, which have the beginning of their names in common.</summary>
        public static AudioClip[] Clips(string beginning) => clips.Values.Where(clip => clip.name.StartsWith(beginning, StringComparison.Ordinal)).OrderBy(clip => clip.name, StringComparer.Ordinal).ToArray();

        /// <summary>In the background, over a few frames.</summary>
        public static IEnumerator Load()
        {
            if (Model) yield break;
            var paths = Files.Select(file => PuckCompat.ResolveModPath("cinema", file)).ToArray();
            foreach (string path in paths)
            {
                if (IsWhole(path)) continue;
                Plugin.LogError("Cinema: a file is missing or damaged: " + path);
                yield break;
            }
            foreach (string path in paths) opened.Add(AssetBundle.LoadFromFileAsync(path));
            for (int i = 0; i < Files.Length; i++)
            {
                yield return opened[i];
                if (opened.Count == 0) yield break;     // called off
                if (opened[i].assetBundle) continue;
                Plugin.LogError("Cinema: the game could not open " + paths[i]);
                yield break;
            }
            reading.Add(opened[0].assetBundle.LoadAllAssetsAsync());
            reading.Add(opened[Files.Length - 1].assetBundle.LoadAllAssetsAsync<AudioClip>());
            for (int i = 0; i < 2; i++)
            {
                yield return reading[i];
                if (reading.Count == 0) yield break;
            }
            foreach (var asset in reading.SelectMany(request => request.allAssets))
            {
                if (asset is GameObject model) Model = model;
                else if (asset is Material material) Letters = material;
                else if (asset is AudioClip clip) clips[clip.name] = clip;
                else if (asset is TextAsset text)
                {
                    if (text.name == "glyphs") Glyphs = text.text;
                    else if (text.name == "air") Air = text.bytes;
                }
            }
            reading.Clear();
            if (!Model) Plugin.LogError("Cinema: there is no model in " + paths[0]);
            if (clips.Count == 0) Plugin.LogError("Cinema: there are no sounds in " + paths[Files.Length - 1]);
        }

        public static void Unload()
        {
            Model = null;
            Letters = null;
            Glyphs = null;
            Air = null;
            clips.Clear();
            // What is still being loaded can't be called off, only waited for. Left alone, it could not be opened again.
            foreach (var request in reading) _ = request.allAssets;
            reading.Clear();
            foreach (var request in opened)
            {
                var bundle = request.assetBundle;
                if (bundle) bundle.Unload(true);
            }
            opened.Clear();
        }

        /// <summary>
        /// Whether the file is there with all of its bytes. One that was cut off, by a full disk for instance,
        /// would take the whole game down.
        /// </summary>
        private static bool IsWhole(string path)
        {
            try
            {
                using var file = File.OpenRead(path);
                var start = new byte[80];
                if (file.Read(start, 0, 64) < 64) return false;
                // "UnityFS", a number, two names that end with a zero, and then how long the file is
                int at = 12;
                for (int name = 0; name < 2; name++) at = Array.IndexOf(start, (byte)0, at) + 1;
                long length = 0;
                for (int i = 0; i < 8; i++) length = length << 8 | start[at + i];
                return length == file.Length;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
