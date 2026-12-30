using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>A photo studio for the game's own characters: takes them out of the prefabs, dresses, poses and lights them, and cuts them out.</summary>
public static class Studio
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static T Field<T>(object of, string name) { for (var t = of.GetType(); t != null; t = t.BaseType) { var f = t.GetField(name, All | BindingFlags.DeclaredOnly); if (f != null) return (T)f.GetValue(of); } throw new Exception("no " + name + " in " + of.GetType()); }
    static float F(string t) => float.Parse(t, CultureInfo.InvariantCulture);
    static Player AnyPlayer => Resources.FindObjectsOfTypeAll<Player>().First();
    static Component Prefab(string field) => (Component)typeof(Player).GetField(field, All).GetValue(AnyPlayer);

    static string Path(Transform t, Transform root) { var s = t.name; while (t.parent && t != root) { t = t.parent; if (t == root) break; s = t.name + "/" + s; } return s; }

    /// Takes pictures: a = names of shots, with commas between them
    public static IEnumerator Shoot(string a) { yield return Shots.Go(a); yield return "taken " + a; }

    /// What there is: a = attacker|goalie|items|stick|puck|props
    public static string List(string a)
    {
        var sb = new StringBuilder();
        if (a == "items")
        {
            var head = ((PlayerBody)Prefab("playerBodyAttackerPrefab")).GetComponentInChildren<PlayerHead>(true);
            foreach (var h in Field<List<Headgear>>(head, "headgear")) sb.AppendLine($"headgear {h.ID} {(h.GameObject ? h.GameObject.name : "-")} {h.Role} flag {(h.FlagGameObject ? h.FlagGameObject.name : "-")}");
            foreach (var h in Field<List<Mustache>>(head, "mustaches")) sb.AppendLine($"mustache {h.ID} {(h.GameObject ? h.GameObject.name : "-")}");
            foreach (var h in Field<List<Beard>>(head, "beards")) sb.AppendLine($"beard {h.ID} {(h.GameObject ? h.GameObject.name : "-")}");
            sb.AppendLine("flags " + string.Join(" ", Field<List<Flag>>(head, "flags").Select(f => f.ID + ":" + (f.Texture ? f.Texture.name : "-"))));
            var torso = ((PlayerBody)Prefab("playerBodyAttackerPrefab")).GetComponentInChildren<PlayerTorso>(true);
            foreach (var j in Field<List<Jersey>>(torso, "jerseys")) sb.AppendLine($"jersey {j.ID} {(j.Texture ? j.Texture.name + " " + j.Texture.width : "-")} {j.Team}");
            return sb.ToString();
        }
        if (a == "stick")
        {
            foreach (var f in new[] { "stickAttackerPrefab", "stickGoaliePrefab" })
            {
                var stick = Prefab(f); sb.AppendLine(f); var mesh = stick.GetComponentInChildren<StickMesh>(true);
                foreach (var s in Field<List<StickSkin>>(mesh, "skins")) sb.Append($"{s.ID}:{(s.Material ? s.Material.name : "-")} ");
                sb.AppendLine(); foreach (var t in Field<List<StickTape>>(mesh, "tapes")) sb.Append($"tape {t.ID} "); sb.AppendLine(); Tree(sb, stick.transform);
            }
            return sb.ToString();
        }
        if (a == "puck") { foreach (var p in Resources.FindObjectsOfTypeAll<Puck>().Take(2)) { sb.AppendLine(p.name + " " + p.gameObject.scene.name); Tree(sb, p.transform); } return sb.ToString(); }
        if (a == "sizes")
        {
            // Every part's box in metres, measured from the bone that carries it, facing +z
            foreach (var field in new[] { "playerBodyAttackerPrefab", "playerBodyGoaliePrefab" })
            {
                sb.AppendLine(field); var root = Prefab(field).transform;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue; Transform bone = mf.transform; while (bone != root && !bone.name.EndsWith("Bone") && bone.name != "Leg Pads") bone = bone.parent;
                    var m = bone.worldToLocalMatrix * mf.transform.localToWorldMatrix; var low = Vector3.one * 99f; var high = -low; foreach (var v in mf.sharedMesh.vertices) { var p = m.MultiplyPoint3x4(v); low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
                    sb.AppendLine($"{bone.name} / {mf.name}: x {low.x:0.000}..{high.x:0.000}  y {low.y:0.000}..{high.y:0.000}  z {low.z:0.000}..{high.z:0.000}");
                }
            }
            foreach (var field in new[] { "stickAttackerPrefab", "stickGoaliePrefab" }) { var root = Prefab(field).GetComponentInChildren<StickMesh>(true).transform; sb.AppendLine(field); foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh)) { var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix; var low = Vector3.one * 99f; var high = -low; foreach (var v in mf.sharedMesh.vertices) { var p = m.MultiplyPoint3x4(v); low = Vector3.Min(low, p); high = Vector3.Max(high, p); } sb.AppendLine($"{mf.name}: x {low.x:0.000}..{high.x:0.000}  y {low.y:0.000}..{high.y:0.000}  z {low.z:0.000}..{high.z:0.000}"); } }
            return sb.ToString();
        }
        if (a == "level")
        {
            string Where(Renderer r) { var t = r.transform; var p = t.name; int k = 0; while (t.parent && k++ < 3) { t = t.parent; p = t.name + "/" + p; } return System.Text.RegularExpressions.Regex.Replace(p, @"\s*\(\d+\)", ""); }
            foreach (var g in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => !(r is ParticleSystemRenderer)).GroupBy(Where).OrderBy(g => g.Key))
            { var r = g.First(); var mf = r.GetComponent<MeshFilter>(); sb.AppendLine($"{g.Count()} x {g.Key} {(mf && mf.sharedMesh ? mf.sharedMesh.name + " " + mf.sharedMesh.vertexCount : r.GetType().Name)} size {r.bounds.size:0.0} at {r.bounds.center:0.0} mats {string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "-"))}"); }
            return sb.ToString();
        }
        if (a == "props") { foreach (var p in Resources.FindObjectsOfTypeAll<Prop>()) sb.AppendLine(p.name + " scene " + p.gameObject.scene.name + " " + string.Join(",", p.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.name + "(" + (r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh ? r.GetComponent<MeshFilter>().sharedMesh.vertexCount : 0) + ")"))); return sb.ToString(); }
        Tree(sb, Prefab(a == "goalie" ? "playerBodyGoaliePrefab" : "playerBodyAttackerPrefab").transform);
        return sb.ToString();
    }

    static void Tree(StringBuilder sb, Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            int deep = 0; for (var u = t; u != root; u = u.parent) deep++;
            var mf = t.GetComponent<MeshFilter>(); var r = t.GetComponent<Renderer>();
            sb.Append(new string(' ', deep * 2)).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)").Append(" at ").Append(t.localPosition.ToString("0.000")).Append(" turned ").Append(t.localEulerAngles.ToString("0.0")).Append(t.localScale != Vector3.one ? " scaled " + t.localScale.ToString("0.00") : "");
            if (mf && mf.sharedMesh) sb.Append(" mesh ").Append(mf.sharedMesh.name).Append(" ").Append(mf.sharedMesh.vertexCount).Append(" ").Append(mf.sharedMesh.bounds.size.ToString("0.00"));
            if (r) sb.Append(" mats ").Append(string.Join(",", r.sharedMaterials.Select(m => m ? m.name + "[" + m.shader.name + "]" : "-")));
            var scripts = t.GetComponents<MonoBehaviour>().Where(m => m).Select(m => m.GetType().Name).ToArray(); if (scripts.Length > 0) sb.Append(" {").Append(string.Join(",", scripts)).Append("}");
            sb.AppendLine();
        }
    }
}
