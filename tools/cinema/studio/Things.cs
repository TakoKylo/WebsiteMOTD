using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>
/// Photos of the cinema's own snacks, cut out, for the slides on its screen. It needs a cinema that is open: the things
/// are taken from its model, stood on a table that isn't there and lit like in a studio.
/// </summary>
public static class Things
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; const int Layer = 26;
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static Type Ty(string n) => AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name == "WebsiteMOTD").GetType("WebsiteMOTD." + n, true);
    static readonly Vector3 Place = new Vector3(0f, 7.4f, -21f);
    static Texture2D Plain(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); var t = new Texture2D(1, 1, TextureFormat.RGBA32, false, false); t.SetPixel(0, 0, new Color(c.r, c.g, c.b, 0.8f)); t.Apply(); return t; }

    /// a = file|w|h|from x,y,z|to x,y,z|fov|light: strength,way x,y,z,how much from there|name@x,up,near[,turn,tip,roll,size[,colour]];…
    /// x counts to the viewer's right. "popcorn" is the full tub. A second picture, "file below", is what a mirror under it all shows.
    public static IEnumerator Take(string a)
    {
        var p = a.Split('|'); int w = int.Parse(p[1]), h = int.Parse(p[2]); Vector3 V(string s) { var n = s.Split(',').Select(F).ToArray(); return new Vector3(-n[0], n[1], n[2]); }
        Vector3 from = V(p[3]), to = V(p[4]); float fov = F(p[5]); var light = p[6].Split(',').Select(F).ToArray();
        var house = (Transform)Ty("CinemaView").GetProperty("Root", All).GetValue(null); var loose = house.Find("Loose");
        var root = new GameObject("Photo").transform; root.SetParent(house, false); root.position = Place; var made = new List<Object>();     // the mod hides anything that isn't the cinema's
        var way = new Vector3(-light[1], light[2], light[3]).normalized; float turned = light[4], all = light[0];
        // Warm from the lamp, a little cooler from everywhere else
        var tones = new[] { (1.03f, 1.04f), (1f, 1f), (0.99f, 0.92f) };
        GameObject Put(string name, Vector3 at, Vector3 turn, Vector3 size, string colour = null)
        {
            var like = loose.Find(name); if (!like) throw new Exception("there is no " + name); var one = Object.Instantiate(like.gameObject, root); one.SetActive(true); one.transform.localPosition = at; one.transform.localRotation = Quaternion.Euler(turn); one.transform.localScale = size;
            foreach (var part in one.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = Layer;
            var block = new MaterialPropertyBlock(); var surround = Ty("CinemaLight").GetMethod("Surround", All); surround.Invoke(null, new[] { Enum.ToObject(surround.GetParameters()[0].ParameterType, 1), block });
            for (int c = 0; c < 3; c++) { float around = all * (1f - turned) * tones[c].Item2 * (c == 2 ? 1.1f : 1f), lamp = all * turned * tones[c].Item1; block.SetVector(new[] { "_LooseR", "_LooseG", "_LooseB" }[c], new Vector4(way.x * lamp, way.y * lamp, way.z * lamp, around)); }
            block.SetVector("_LooseMirror", Vector4.one * (light.Length > 5 ? light[5] : 1f)); if (colour != null) { var t = Plain(colour); made.Add(t); block.SetTexture("_Color", t); block.SetFloat("_Scale", 1f); }
            foreach (var part in one.GetComponentsInChildren<MeshRenderer>(true)) { part.enabled = true; part.SetPropertyBlock(block); }
            return one;
        }
        foreach (var one in p[7].Split(';').Where(s => s.Trim() != ""))
        {
            var s = one.Trim().Split('@'); var n = s[1].Split(','); float N(int i, float or) => n.Length > i && n[i] != "" ? F(n[i]) : or; var at = new Vector3(-N(0, 0), N(1, 0), N(2, 0)); var turn = new Vector3(-N(4, 0), -N(3, 0), N(5, 0)); var size = Vector3.one * N(6, 1);
            if (s[0] == "popcorn") { var tub = Put("tub", at, turn, size); var corn = Put("corn fine", Vector3.zero, Vector3.zero, Vector3.one); corn.transform.SetParent(tub.transform, false); corn.transform.localPosition = new Vector3(0f, 0.169f, 0f); corn.transform.localRotation = Quaternion.identity; corn.transform.localScale = new Vector3(0.92f, 1f, 0.92f); }
            else Put(s[0], at, turn, size, n.Length > 7 ? n[7] : null);
        }
        yield return Shoot(p[0], w, h, from, to, fov, false);
        if (p.Length > 8 && p[8] == "below") yield return Shoot(System.IO.Path.ChangeExtension(p[0], null) + "-below.png", w, h, from, to, fov, true);
        Object.DestroyImmediate(root.gameObject); foreach (var o in made) Object.DestroyImmediate(o); yield return "saved " + p[0];
    }

    /// Whoever sells it all, from the front: a = file|w|h|from x,y,z|to x,y,z|fov|light (as above)|yaw,head yaw,head pitch
    public static IEnumerator Seller(string a)
    {
        var p = a.Split('|'); int w = int.Parse(p[1]), h = int.Parse(p[2]); Vector3 V(string t) { var n = t.Split(',').Select(F).ToArray(); return new Vector3(-n[0], n[1], n[2]); } var light = p[6].Split(',').Select(F).ToArray(); var pose = p[7].Split(',').Select(F).ToArray();
        var house = (Transform)Ty("CinemaView").GetProperty("Root", All).GetValue(null); var loose = house.Find("Loose"); var root = new GameObject("Photo").transform; root.SetParent(house, false); root.position = Place;
        var one = Ty("CinemaStaff").GetField("seller", All).GetValue(null); var body = (Transform)one.GetType().GetField("Body").GetValue(one); var copy = Object.Instantiate(body.gameObject, root).transform; copy.localPosition = Vector3.zero; copy.localRotation = Quaternion.Euler(0f, -pose[0], 0f);
        Transform Bone(string n) => copy.GetComponentsInChildren<Transform>(true).First(t => t.name == n); Bone("Groin Bone").localRotation = Quaternion.identity; Bone("Torso Bone").localRotation = Quaternion.identity; Bone("Head Bone").localRotation = Quaternion.Euler(pose[2], -pose[1], 0f);
        var way = new Vector3(-light[1], light[2], light[3]).normalized; float turned = light[4], all = light[0]; var tones = new[] { (1.03f, 1.04f), (1f, 1f), (0.99f, 1.01f) }; var rows = new Vector4[3]; for (int c = 0; c < 3; c++) { float around = all * (1f - turned) * tones[c].Item2, lamp = all * turned * tones[c].Item1; rows[c] = new Vector4(way.x * lamp, way.y * lamp, way.z * lamp, around); }
        foreach (var part in copy.GetComponentsInChildren<MeshRenderer>(true)) { part.gameObject.layer = Layer; for (int i = 0; i < part.sharedMaterials.Length; i++) { var block = new MaterialPropertyBlock(); part.GetPropertyBlock(block, i); for (int c = 0; c < 3; c++) block.SetVector(new[] { "unity_SHAr", "unity_SHAg", "unity_SHAb" }[c], rows[c]); foreach (var n in new[] { "unity_SHBr", "unity_SHBg", "unity_SHBb", "unity_SHC" }) block.SetVector(n, Vector4.zero); part.SetPropertyBlock(block, i); } }
        foreach (var worn in (IEnumerable)one.GetType().GetField("Clothes").GetValue(one))
        {
            object G(string n) => worn.GetType().GetField(n).GetValue(worn); var prop = G("Prop"); var host = (GameObject)prop.GetType().GetField("Host").GetValue(prop); var on = Bone(((Transform)G("On")).name); var made = Object.Instantiate(loose.Find(host.name).gameObject, root); made.SetActive(true); made.transform.SetPositionAndRotation(on.TransformPoint((Vector3)G("At")), on.rotation * (Quaternion)G("Turn"));
            var block = new MaterialPropertyBlock(); var surround = Ty("CinemaLight").GetMethod("Surround", All); surround.Invoke(null, new[] { Enum.ToObject(surround.GetParameters()[0].ParameterType, 1), block }); for (int c = 0; c < 3; c++) block.SetVector(new[] { "_LooseR", "_LooseG", "_LooseB" }[c], rows[c]); block.SetVector("_LooseMirror", Vector4.one * light[5]);
            foreach (var part in made.GetComponentsInChildren<MeshRenderer>(true)) { part.gameObject.layer = Layer; part.enabled = true; part.SetPropertyBlock(block); }
        }
        yield return Shoot(p[0], w, h, V(p[3]), V(p[4]), F(p[5]), false); Object.DestroyImmediate(root.gameObject); yield return "saved " + p[0];
    }

    static IEnumerator Shoot(string file, int w, int h, Vector3 from, Vector3 to, float fov, bool below)
    {
        const int fine = 2; var big = new RenderTexture(w * fine, h * fine, 32, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 8 }; var small = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); var tall = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
        var holder = new GameObject("Photo camera"); var cam = holder.AddComponent<Camera>(); cam.enabled = false; cam.targetTexture = big; cam.fieldOfView = fov; cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.allowHDR = true; cam.allowMSAA = true;
        var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = false;
        if (below) { from.y = -from.y; to.y = -to.y; } holder.transform.position = Place + from; holder.transform.rotation = Quaternion.LookRotation(to - from);
        var got = new Color[2][]; var request = new UniversalRenderPipeline.SingleCameraRequest { destination = big };
        for (int pass = 0; pass < 2; pass++)
        {
            cam.backgroundColor = pass == 0 ? Color.black : Color.white; for (int again = 0; again < 2; again++) { yield return null; RenderPipeline.SubmitRenderRequest(cam, request); }
            Graphics.Blit(big, small); var was = RenderTexture.active; RenderTexture.active = small; tall.ReadPixels(new Rect(0, 0, w, h), 0, 0); tall.Apply(); RenderTexture.active = was; got[pass] = tall.GetPixels();
        }
        Object.DestroyImmediate(holder); big.Release(); small.Release(); Object.DestroyImmediate(big); Object.DestroyImmediate(small); Object.DestroyImmediate(tall);
        var made = new Texture2D(w, h, TextureFormat.RGBA32, false, true); var pixels = new Color32[w * h]; byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); byte G(float v) => B(Mathf.LinearToGammaSpace(Mathf.Clamp01(v)));
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int i = y * w + x; Color k = got[0][i], l = got[1][i]; float alpha = Mathf.Clamp01(1f - ((l.r - k.r) + (l.g - k.g) + (l.b - k.b)) / 3f); if (alpha < 0.002f) continue; if (alpha > 0.985f) alpha = 1f;
            pixels[(below ? h - 1 - y : y) * w + x] = new Color32(G(k.r / alpha), G(k.g / alpha), G(k.b / alpha), B(alpha));
        }
        made.SetPixels32(pixels); Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)); File.WriteAllBytes(file, made.EncodeToPNG()); Object.DestroyImmediate(made);
    }
}
