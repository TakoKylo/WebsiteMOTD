using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>What takes up how much of the bundle, packed: each kind in a bundle of its own. Only for looking.</summary>
public static class Sizes
{
    public static void All()
    {
        const string home = "Assets/Palace/";
        string[] Made(string pattern) => Directory.GetFiles(home + "Made", pattern).Select(f => f.Replace('\\', '/')).ToArray();
        var kinds = Directory.GetFiles(home + "Textures", "*.png").Select(f => (name: "t-" + Path.GetFileNameWithoutExtension(f), files: new[] { f.Replace('\\', '/') })).ToList();
        kinds.Add(("meshes", Made("*.mesh.asset")));
        foreach (var f in Made("*.mesh.asset").OrderByDescending(f => new FileInfo(f).Length).Take(14)) kinds.Add(("m-" + Path.GetFileName(f).Replace(".mesh.asset", "").Replace(' ', '_'), new[] { f }));
        kinds.Add(("light", Made("light-*.asset").Concat(Made("toward-*.asset")).Concat(Made("extra-*.asset")).ToArray())); kinds.Add(("mirrors", Made("mirror-*.asset")));
        if (Directory.Exists(home + "Sounds")) foreach (var f in Directory.GetFiles(home + "Sounds", "*.wav")) kinds.Add(("s-" + Path.GetFileNameWithoutExtension(f), new[] { f.Replace('\\', '/') }));
        Directory.CreateDirectory("Build/sizes");
        foreach (bool single in new[] { false, true }) BuildPipeline.BuildAssetBundles("Build/sizes", kinds.Where(k => k.name.StartsWith("m-") == single).Select(k => new AssetBundleBuild { assetBundleName = k.name.ToLowerInvariant(), assetNames = k.files }).ToArray(), BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        var sizes = kinds.Select(k => (k.name, size: new FileInfo("Build/sizes/" + k.name.ToLowerInvariant()).Length / 1e6)).OrderByDescending(k => k.size).ToArray();
        File.WriteAllText("Build/sizes.txt", string.Join("\n", sizes.Select(s => $"{s.size:0.00} {s.name}")) + $"\n{sizes.Where(s => !s.name.StartsWith("m-")).Sum(s => s.size):0.0} all\n");
        Debug.Log("PALACE built sizes");
    }
}
