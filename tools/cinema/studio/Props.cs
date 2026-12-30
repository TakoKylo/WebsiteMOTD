using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Costumes and things that the game does not have.</summary>
public sealed partial class Set
{
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static float Bell(float x, float width) => Mathf.Exp(-x * x / (width * width));

    public Transform Holder(Transform under, Vector3 at, Vector3 turn, float size = 1f, string name = "Holder") { var t = new GameObject(name).transform; t.SetParent(under ? under : Root, false); t.localPosition = at; t.localEulerAngles = turn; t.localScale = Vector3.one * size; return t; }

    /// <summary>A surface given by a function of (0..1, 0..1). With a thickness it has a back, so far away from it.</summary>
    public Transform Sheet(Transform under, Material mat, int nu, int nv, Func<float, float, Vector3> f, float thick = 0f, bool flip = false, bool facets = false)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); const float e = 0.002f;
        Vector3 Normal(float a, float b) { b = Mathf.Clamp(b, 0.01f, 0.99f); var x = (Vector3.Cross(f(a, b + e) - f(a, b - e), f(a + e, b) - f(a - e, b)) * 1e6f).normalized; return flip ? -x : x; }     // so small a vector would count as none
        void Side(float off, bool back)
        {
            if (facets)
            {
                for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
                {
                    float a0 = i / (float)nu, a1 = (i + 1f) / nu, b0 = j / (float)nv, b1 = (j + 1f) / nv; var m = Normal((a0 + a1) / 2f, (b0 + b1) / 2f); Vector3 P(float a, float b) => f(a, b) - Normal(a, b) * off;
                    int k = v.Count; v.AddRange(new[] { P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1) }); for (int q = 0; q < 4; q++) n.Add(back ? -m : m); t.AddRange(flip != back ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
                return;
            }
            int first = v.Count; for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { float a = i / (float)nu, b = j / (float)nv; var m = Normal(a, b); v.Add(f(a, b) - m * off); n.Add(back ? -m : m); }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int k = first + j * (nu + 1) + i, l = k + nu + 1; t.AddRange(flip != back ? new[] { k, k + 1, l + 1, k, l + 1, l } : new[] { k, l + 1, k + 1, k, l, l + 1 }); }
        }
        Side(0f, false); if (thick > 0f) Side(thick, true); return Shape(under, Vector3.zero, Vector3.zero, mat, v, n, t);
    }

    /// <summary>A box with its edges cut off.</summary>
    public Transform Box(Transform under, Vector3 at, Vector3 turn, Vector3 size, Material mat, float cut = 0.02f)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var h = size / 2f; cut = Mathf.Min(cut, h.x * 0.9f, h.y * 0.9f, h.z * 0.9f);
        void Face(params Vector3[] p) { var m = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized; var middle = p.Aggregate(Vector3.zero, (a, b) => a + b) / p.Length; bool turned = Vector3.Dot(m, middle) < 0f; if (turned) m = -m; int k = v.Count; foreach (var q in p) { v.Add(q); n.Add(m); } for (int i = 1; i + 1 < p.Length; i++) t.AddRange(turned ? new[] { k, k + i + 1, k + i } : new[] { k, k + i, k + i + 1 }); }
        Vector3 C(int axis, int a, int b, int c) { var s = V(a * h.x, b * h.y, c * h.z); for (int k = 0; k < 3; k++) if (k != axis) s[k] -= Mathf.Sign(s[k]) * cut; return s; }
        foreach (int s in new[] { -1, 1 }) { Face(C(0, s, -1, -1), C(0, s, 1, -1), C(0, s, 1, 1), C(0, s, -1, 1)); Face(C(1, -1, s, -1), C(1, 1, s, -1), C(1, 1, s, 1), C(1, -1, s, 1)); Face(C(2, -1, -1, s), C(2, 1, -1, s), C(2, 1, 1, s), C(2, -1, 1, s)); }
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
        {
            Face(C(0, a, b, -1), C(0, a, b, 1), C(1, a, b, 1), C(1, a, b, -1)); Face(C(1, -1, a, b), C(1, 1, a, b), C(2, 1, a, b), C(2, -1, a, b)); Face(C(0, a, -1, b), C(0, a, 1, b), C(2, a, 1, b), C(2, a, -1, b));
            foreach (int c in new[] { -1, 1 }) Face(C(0, a, b, c), C(1, a, b, c), C(2, a, b, c));
        }
        return Shape(under, at, turn, mat, v, n, t);
    }

    public Transform Rod(Transform under, Vector3 a, Vector3 b, float r, Material mat) { var t = Thing(PrimitiveType.Cylinder, under, (a + b) / 2f, Vector3.zero, V(r * 2f, (b - a).magnitude / 2f, r * 2f), mat); t.localRotation = Quaternion.FromToRotation(Vector3.up, b - a); return t; }
    public Transform Ball(Transform under, Vector3 at, Vector3 size, Material mat, Vector3 turn = default) => Thing(PrimitiveType.Sphere, under, at, turn, size, mat);

    /// <summary>How far to the front the chest reaches at a place, measured from the torso's bone.</summary>
    public static float Chest(Actor a, float x, float y)
    {
        var mf = a.Torso.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == "torso"); var m2 = a.Torso.worldToLocalMatrix * mf.transform.localToWorldMatrix; var p = mf.sharedMesh.vertices.Select(q => m2.MultiplyPoint3x4(q)).ToArray(); var t = mf.sharedMesh.triangles; float best = 0f;
        for (int k = 0; k < t.Length; k += 3)
        {
            Vector3 A = p[t[k]], B = p[t[k + 1]], C = p[t[k + 2]]; float d = (B.y - C.y) * (A.x - C.x) + (C.x - B.x) * (A.y - C.y); if (Mathf.Abs(d) < 1e-9f) continue;
            float u = ((B.y - C.y) * (x - C.x) + (C.x - B.x) * (y - C.y)) / d, w = ((C.y - A.y) * (x - C.x) + (A.x - C.x) * (y - C.y)) / d; if (u < 0f || w < 0f || u + w > 1f) continue; best = Mathf.Max(best, u * A.z + w * B.z + (1f - u - w) * C.z);
        }
        return best;
    }

    // ---- clothes ----

    public Transform CowboyHat(Actor a, Color felt, Color band, float pitch = 0f, float roll = 0f)
    {
        var hat = Holder(a.Head, V(0f, 0.292f, -0.004f), V(pitch, 0f, roll), 1f, "Hat"); var cloth = Paint(felt, 0.10f); var ribbon = Paint(band, 0.45f);
        Sheet(hat, cloth, 56, 8, (u, v) => { float w = u * Mathf.PI * 2f, r = Mathf.Lerp(0.165f, 0.36f, v), c = Mathf.Cos(w), side = c * c; return V(r * c * 0.92f, 0.135f * side * Mathf.Pow(Mathf.Max(0f, v), 1.7f) - 0.04f * (1f - side) * Mathf.Pow(Mathf.Max(0f, v), 1.3f), r * Mathf.Sin(w) * 1.14f); }, 0.012f);
        Vector3 Crown(float u, float v, float more) { float w = u * Mathf.PI * 2f, wall = Mathf.Clamp01(v / 0.62f), top = Mathf.Clamp01((v - 0.62f) / 0.38f), r = Mathf.Lerp(0.182f, 0.140f, wall * wall) * Mathf.Sqrt(Mathf.Max(0f, 1f - top * top)) + more, x = r * Mathf.Cos(w), z = r * Mathf.Sin(w) * 1.12f, y = wall * 0.165f + 0.028f * Mathf.Sin(top * Mathf.PI / 2f); y -= 0.062f * Bell(x, 0.040f) * Mathf.SmoothStep(0f, 1f, (v - 0.45f) / 0.3f) * (0.6f + 0.4f * Mathf.Clamp01(1f - z * 3f)); x *= 1f - 0.30f * Bell(y - 0.135f, 0.05f) * Bell(z - 0.13f, 0.07f); return V(x, y, z); }
        Sheet(hat, cloth, 56, 26, (u, v) => Crown(u, v, 0f), 0.008f); Sheet(hat, ribbon, 56, 3, (u, v) => Crown(u, 0.02f + v * 0.17f, 0.004f)); return hat;
    }

    public Transform TopHat(Transform under, Vector3 at, Vector3 turn, Color silk, Color band, float size = 1f)
    {
        var hat = Holder(under, at, turn, size, "Hat"); var cloth = Paint(silk, 0.72f); var ribbon = Paint(band, 0.6f);
        Lathe(hat, Vector3.zero, Vector3.zero, cloth, new Vector2(0.183f, 0f), new Vector2(0.172f, 0.05f), new Vector2(0.165f, 0.13f), new Vector2(0.168f, 0.21f), new Vector2(0.182f, 0.29f), new Vector2(0.188f, 0.318f), new Vector2(0.182f, 0.326f), new Vector2(0f, 0.328f));
        Lathe(hat, Vector3.zero, Vector3.zero, Paint(new Color(0.03f, 0.02f, 0.02f), 0.2f), new Vector2(0f, 0.30f), new Vector2(0.16f, 0.30f), new Vector2(0.155f, 0.0f), new Vector2(0.18f, -0.002f));
        Lathe(hat, Vector3.zero, Vector3.zero, ribbon, new Vector2(0.187f, 0.004f), new Vector2(0.177f, 0.052f), new Vector2(0.170f, 0.056f));
        Sheet(hat, cloth, 56, 6, (u, v) => { float w = u * Mathf.PI * 2f, r = Mathf.Lerp(0.17f, 0.285f, v), c = Mathf.Cos(w); return V(r * c * 0.98f, 0.045f * c * c * v * v, r * Mathf.Sin(w) * 1.06f); }, 0.012f); return hat;
    }

    /// <summary>Evening dress: white shirt, shiny lapels, bow tie, buttons.</summary>
    public void Tails(Actor a, Color jacket, Color tie)
    {
        Dye(a, "Torso", jacket, 0.35f); Dye(a, "Groin", jacket, 0.3f);
        const float slope = 0.34f, low = 0.06f, wide = 0.56f; Patch(a.Torso, "torso", 0.004f, Paint(new Color(0.93f, 0.92f, 0.9f), 0.25f), new Vector4(0f, 0f, 1f, -0.02f), new Vector4(-1f, slope, 0f, -slope * low), new Vector4(1f, slope, 0f, -slope * low));
        foreach (float s in new[] { -1f, 1f }) Patch(a.Torso, "torso", 0.012f, Paint(new Color(0.03f, 0.03f, 0.035f), 0.85f), new Vector4(0f, 0f, 1f, -0.02f), new Vector4(s, -slope, 0f, slope * low), new Vector4(-s, wide, 0f, -wide * 0.10f), new Vector4(0f, -1f, 0f, 0.575f));
        var dark = Paint(new Color(0.02f, 0.02f, 0.02f), 0.8f); foreach (float y in new[] { 0.17f, 0.28f, 0.39f }) Ball(a.Torso, V(0f, y, Chest(a, 0f, y) + 0.008f), V(0.026f, 0.026f, 0.014f), dark);
        BowTie(a, tie);
    }
    public Transform BowTie(Actor a, Color color, float size = 1f)
    {
        float y = 0.555f; var knot = Holder(a.Torso, V(0f, y, Chest(a, 0f, y) + 0.02f), Vector3.zero, size, "Tie"); var silk = Paint(color, 0.6f);
        foreach (float s in new[] { -1f, 1f }) Sheet(knot, silk, 10, 12, (u, v) => { float w = u * Mathf.PI * 2f, o = Mathf.Lerp(0.018f, 0.062f, Mathf.Pow(v, 0.8f)) * (v > 0.94f ? 0.9f : 1f); return V(s * v * 0.125f, Mathf.Cos(w) * o, Mathf.Sin(w) * 0.022f * (1.1f - 0.5f * v)); }, 0f, s > 0f);
        foreach (float s in new[] { -1f, 1f }) Ball(knot, V(s * 0.122f, 0f, 0f), V(0.012f, 0.118f, 0.026f), silk); Box(knot, V(0f, 0f, 0.006f), Vector3.zero, V(0.045f, 0.05f, 0.045f), silk, 0.012f); return knot;
    }

    /// <summary>A cape over the shoulders. blow: how far the wind takes it to one side.</summary>
    public Transform Cape(Actor a, Color outside, Color lining, float length = 1.45f, float blow = 0f, float open = 118f)
    {
        var cape = Holder(a.Torso, Vector3.zero, Vector3.zero, 1f, "Cape");
        Vector3 At(float u, float v, float more)
        {
            float w = (u * 2f - 1f) * open * Mathf.Deg2Rad, fold = Mathf.Sin(u * Mathf.PI * 11f) * 0.045f * Mathf.SmoothStep(0f, 1f, v * 1.4f) + Mathf.Sin(u * Mathf.PI * 23f + 1f) * 0.014f * v, shoulder = Mathf.SmoothStep(0f, 1f, v / 0.16f);
            float rx = Mathf.Lerp(0.20f, 0.47f, shoulder) + v * 0.30f + fold + more, rz = Mathf.Lerp(0.16f, 0.29f, shoulder) + v * 0.26f + fold + more;
            return V(Mathf.Sin(w) * rx + blow * v * v, 0.63f - 0.05f * shoulder - v * length + 0.10f * v * v * Mathf.Cos(u * Mathf.PI * 5f) * 0.4f, -Mathf.Cos(w) * rz * (1f + 0.2f * v));
        }
        Sheet(cape, Paint(outside, 0.25f), 110, 30, (u, v) => At(u, v, 0.014f), 0f, true); Sheet(cape, Paint(lining, 0.55f), 110, 30, (u, v) => At(u, v, 0f));
        // The collar stands up behind the head
        Vector3 Collar(float u, float v, float more) { float w = (u * 2f - 1f) * 112f * Mathf.Deg2Rad, r = 0.205f + 0.10f * v + more; return V(Mathf.Sin(w) * r * 1.05f, 0.60f + v * (0.20f + 0.13f * Mathf.Abs(u * 2f - 1f)), -Mathf.Cos(w) * r); }
        Sheet(cape, Paint(outside, 0.25f), 48, 6, (u, v) => Collar(u, v, 0.012f)); Sheet(cape, Paint(lining, 0.55f), 48, 6, (u, v) => Collar(u, v, 0f), 0f, true); return cape;
    }

    /// <summary>A star with five points, on the chest.</summary>
    public Transform Badge(Actor a, Color gold, float x = 0.19f, float y = 0.40f, float r = 0.062f)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var p = new Vector3[10]; for (int i = 0; i < 10; i++) { float w = Mathf.PI * i / 5f, q = i % 2 == 0 ? r : r * 0.45f; p[i] = V(Mathf.Sin(w) * q, Mathf.Cos(w) * q, 0f); }
        var top = V(0f, 0f, r * 0.35f); for (int i = 0; i < 10; i++) { Vector3 b = p[i], c = p[(i + 1) % 10], m = Vector3.Cross(b - top, c - top).normalized; bool turned = m.z < 0f; int k = v.Count; v.AddRange(new[] { top, b, c }); for (int q = 0; q < 3; q++) n.Add(turned ? -m : m); t.AddRange(turned ? new[] { k, k + 2, k + 1 } : new[] { k, k + 1, k + 2 }); }
        float z = Chest(a, x, y); var out_ = V(-(Chest(a, x + 0.02f, y) - Chest(a, x - 0.02f, y)) / 0.04f, -(Chest(a, x, y + 0.02f) - Chest(a, x, y - 0.02f)) / 0.04f, 1f).normalized; var star = Shape(a.Torso, V(x, y, z) + out_ * 0.006f, Vector3.zero, Paint(gold, 0.8f, 0.9f), v, n, t); star.localRotation = Quaternion.LookRotation(out_, Vector3.up); return star;
    }

    // ---- machines and animals ----

    /// <summary>The ice machine of a bad dream. Looks to +z; its front stands at z = 0, one unit is one metre.</summary>
    public (Transform machine, Vector3[] lights) Resurfacer(float size, Color paint)
    {
        var m = Holder(null, Vector3.zero, Vector3.zero, size, "Machine"); var body = Paint(paint, 0.55f); var dark = Paint(new Color(0.035f, 0.035f, 0.04f), 0.35f); var steel = Paint(new Color(0.55f, 0.57f, 0.6f), 0.72f, 0.9f); var rust = Paint(new Color(0.16f, 0.09f, 0.06f), 0.2f); var rubber = Paint(new Color(0.022f, 0.022f, 0.025f), 0.25f); var white = Paint(new Color(0.75f, 0.75f, 0.72f), 0.4f);
        // The snow tank, with a brow over the lamps
        Box(m, V(0f, 1.36f, -0.95f), Vector3.zero, V(2.1f, 1.22f, 1.8f), body, 0.07f); Box(m, V(0f, 2.00f, -0.98f), Vector3.zero, V(2.18f, 0.10f, 1.9f), dark, 0.03f); Box(m, V(0f, 1.70f, -0.02f), V(-14f, 0f, 0f), V(2.16f, 0.16f, 0.22f), dark, 0.03f);
        Box(m, V(0f, 0.74f, -0.02f), Vector3.zero, V(2.06f, 0.10f, 0.12f), white, 0.02f); 
        // Lamps
        var glass = Paint(Color.white, 0.9f, 0f, new Color(6f, 5.2f, 3.6f)); var lights = new List<Vector3>();
        foreach (float s in new[] { -1f, 1f })
        {
            Lathe(m, V(s * 0.70f, 1.27f, -0.06f), V(90f, 0f, 0f), steel, new Vector2(0.25f, 0f), new Vector2(0.255f, 0.10f), new Vector2(0.235f, 0.135f), new Vector2(0.20f, 0.12f), new Vector2(0.19f, 0.06f)); Lathe(m, V(s * 0.70f, 1.27f, -0.06f), V(90f, 0f, 0f), glass, new Vector2(0.195f, 0.07f), new Vector2(0.15f, 0.10f), new Vector2(0.08f, 0.115f), new Vector2(0f, 0.12f)); lights.Add(V(s * 0.70f, 1.27f, 0.08f) * size);
            // Wheels with studs, axle
            var wheel = Holder(m, V(s * 0.98f, 0.46f, -0.75f), V(0f, 0f, 90f)); Lathe(wheel, Vector3.zero, Vector3.zero, rubber, new Vector2(0f, -0.17f), new Vector2(0.36f, -0.17f), new Vector2(0.45f, -0.13f), new Vector2(0.46f, 0f), new Vector2(0.45f, 0.13f), new Vector2(0.36f, 0.17f), new Vector2(0f, 0.17f)); for (int i = 0; i < 26; i++) { float w = Mathf.PI * 2f * i / 26f; foreach (float y in new[] { -0.08f, 0.08f }) Box(wheel, V(Mathf.Cos(w) * 0.455f, y, Mathf.Sin(w) * 0.455f), V(0f, -w * Mathf.Rad2Deg, 0f), V(0.05f, 0.11f, 0.05f), rubber, 0.01f); }
            Box(m, V(s * 1.02f, 1.02f, -0.75f), Vector3.zero, V(0.22f, 0.08f, 1.15f), dark, 0.02f); Box(m, V(s * 1.10f, 0.92f, -0.24f), V(-32f, 0f, 0f), V(0.10f, 0.30f, 0.06f), dark, 0.02f);
        }
        // The grille: teeth
        Box(m, V(0f, 1.20f, -0.05f), Vector3.zero, V(0.80f, 0.68f, 0.12f), Paint(new Color(0.008f, 0.008f, 0.01f), 0.2f), 0.02f);
        for (int i = 0; i < 9; i++) { float x = (i - 4) * 0.086f, low = 0.30f + 0.10f * Mathf.Abs(Mathf.Cos(i * 1.9f)); foreach (float up in new[] { 1f, -1f }) { float reach = up > 0f ? 0.20f + 0.08f * Mathf.Abs(Mathf.Sin(i * 2.3f)) : 0.17f + 0.07f * Mathf.Abs(Mathf.Cos(i * 1.7f)); Tooth(m, V(x + (up < 0f ? 0.043f : 0f), 1.20f + up * 0.33f, 0.03f), up > 0f ? 180f : 0f, reach, 0.036f, steel); } }
        // The blade that shaves the ice, open to the front, with an auger in it
        Box(m, V(0f, 0.60f, 0.02f), V(20f, 0f, 0f), V(2.3f, 0.16f, 0.32f), dark, 0.03f); foreach (float s in new[] { -1f, 1f }) Box(m, V(s * 1.13f, 0.34f, 0.10f), Vector3.zero, V(0.08f, 0.60f, 0.62f), dark, 0.02f);
        var auger = Holder(m, V(0f, 0.30f, 0.16f), V(0f, 0f, 90f)); Lathe(auger, V(0f, -1.1f, 0f), Vector3.zero, steel, new Vector2(0.05f, 0f), new Vector2(0.05f, 2.2f)); 
        Sheet(auger, steel, 260, 3, (u, v) => { float y = u * 2.2f - 1.1f, w = Mathf.Abs(y) * 13f; float r = Mathf.Lerp(0.05f, 0.21f, v); return V(Mathf.Cos(w) * r, y, Mathf.Sin(w) * r); }, 0.012f); Box(m, V(0f, 0.045f, 0.36f), V(24f, 0f, 0f), V(2.24f, 0.012f, 0.16f), steel, 0.004f);
        // Rust, pipes, chimney, rails, the wheel
        Box(m, V(-0.52f, 0.86f, 0.0f), V(0f, 0f, 3f), V(0.30f, 0.05f, 0.02f), rust, 0.005f); Rod(m, V(1.0f, 1.9f, -1.2f), V(1.0f, 2.95f, -1.2f), 0.05f, steel); Rod(m, V(1.0f, 2.95f, -1.2f), V(1.08f, 3.06f, -1.12f), 0.05f, steel); Rod(m, V(-1.02f, 2.0f, -0.2f), V(-1.02f, 2.55f, -0.2f), 0.022f, steel);
        Ball(m, V(-1.02f, 2.60f, -0.2f), V(0.15f, 0.17f, 0.15f), Paint(new Color(1f, 0.35f, 0.02f), 0.8f, 0f, new Color(2.2f, 0.5f, 0.02f))); Rod(m, V(0f, 2.0f, -1.3f), V(0f, 2.32f, -1.42f), 0.03f, dark); Sheet(m, dark, 40, 10, (u, v) => { float w = u * Mathf.PI * 2f, q = v * Mathf.PI * 2f; var c = V(Mathf.Cos(w) * (0.21f + 0.018f * Mathf.Cos(q)), 0.018f * Mathf.Sin(q), Mathf.Sin(w) * (0.21f + 0.018f * Mathf.Cos(q))); return V(0f, 2.33f, -1.42f) + Quaternion.Euler(22f, 0f, 0f) * c; }, 0f, true);
        return (m, lights.ToArray());
    }
    void Tooth(Transform under, Vector3 at, float roll, float length, float r, Material mat) { var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var tip = V(0f, length, 0.02f); for (int i = 0; i < 4; i++) { float a = Mathf.PI / 2f * i, b = a + Mathf.PI / 2f; Vector3 p = V(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), q = V(Mathf.Cos(b) * r, 0f, Mathf.Sin(b) * r), m = Vector3.Cross(q - tip, p - tip).normalized; bool turned = Vector3.Dot(m, p + q) < 0f; int k = v.Count; v.AddRange(new[] { tip, q, p }); for (int j = 0; j < 3; j++) n.Add(turned ? -m : m); t.AddRange(turned ? new[] { k, k + 2, k + 1 } : new[] { k, k + 1, k + 2 }); } Shape(under, at, V(0f, 0f, roll), mat, v, n, t); }

    /// <summary>A penguin with the game's helmet on, about 1.25 high. Looks to +z.</summary>
    public Transform Penguin(float size, float look = 0f, float left = 30f, float right = 30f)
    {
        var p = Holder(null, Vector3.zero, Vector3.zero, size, "Penguin"); var black = Paint(new Color(0.035f, 0.042f, 0.06f), 0.45f); var white = Paint(new Color(0.93f, 0.94f, 0.95f), 0.3f); var orange = Paint(new Color(1f, 0.42f, 0.04f), 0.4f); var steel = Paint(new Color(0.75f, 0.77f, 0.8f), 0.8f, 0.9f);
        Vector3 Body(float u, float v, float grow, float ahead) { float w = u * Mathf.PI * 2f, y = Mathf.Lerp(0.05f, 0.92f, v), r = 0.335f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(v * 0.93f + 0.035f), 0.72f))), 0.62f) * (1f - 0.22f * v) + grow; return V(Mathf.Cos(w) * r, y, Mathf.Sin(w) * r * 0.92f + ahead); }
        Sheet(p, black, 48, 28, (u, v) => Body(u, v, 0f, 0f)); Sheet(p, white, 40, 28, (u, v) => { float w = (u - 0.5f) * Mathf.PI * 1.02f, y = Mathf.Lerp(0.07f, 0.80f, v), r = 0.335f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01((y - 0.05f) / 0.87f * 0.93f + 0.035f), 0.72f))), 0.62f) * (1f - 0.22f * (y - 0.05f) / 0.87f) + 0.010f * Mathf.Cos(w); w *= Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(v * 2f - 1f, 4f))); return V(Mathf.Sin(w) * r, y, Mathf.Cos(w) * r * 0.92f + 0.004f); }, 0f, true);
        // Head, with white cheeks, eyes that see everything, and a beak
        var head = Holder(p, V(0f, 0.98f, 0.01f), V(0f, look, 0f), 1f, "Head"); Ball(head, Vector3.zero, V(0.50f, 0.47f, 0.47f), black); foreach (float s in new[] { -1f, 1f }) { Ball(head, V(s * 0.088f, 0.018f, 0.088f), V(0.215f, 0.255f, 0.30f), white); Ball(head, V(s * 0.082f, 0.045f, 0.196f), V(0.118f, 0.145f, 0.085f), Paint(Color.white, 0.9f)); Ball(head, V(s * 0.068f, 0.045f, 0.229f), V(0.058f, 0.075f, 0.030f), Paint(new Color(0.01f, 0.01f, 0.015f), 0.95f)); Ball(head, V(s * 0.068f + 0.012f, 0.063f, 0.243f), V(0.018f, 0.02f, 0.01f), Paint(Color.white, 0.5f, 0f, Color.white)); Box(head, V(s * 0.084f, 0.135f, 0.215f), V(0f, s * 12f, s * 20f), V(0.125f, 0.026f, 0.03f), black, 0.008f); }
        Lathe(head, V(0f, -0.038f, 0.19f), V(97f, 0f, 0f), orange, new Vector2(0.066f, 0f), new Vector2(0.055f, 0.05f), new Vector2(0.032f, 0.115f), new Vector2(0f, 0.165f)).localScale = V(1.15f, 1f, 0.62f); Lathe(head, V(0f, -0.072f, 0.18f), V(108f, 0f, 0f), Paint(new Color(0.85f, 0.30f, 0.02f), 0.4f), new Vector2(0.05f, 0f), new Vector2(0.036f, 0.05f), new Vector2(0f, 0.105f)).localScale = V(1.1f, 1f, 0.5f);
        var from = ((PlayerBody)Prefab("playerBodyAttackerPrefab")).GetComponentsInChildren<Transform>(true).First(t => t.name == "helmet_default_attacker"); var helmet = Object.Instantiate(from.gameObject, head); helmet.SetActive(true); foreach (var c in helmet.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c); foreach (var c in helmet.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c); foreach (var t in helmet.GetComponentsInChildren<Transform>(true)) if (t.name == "Visor" || t.name == "Flag") t.gameObject.SetActive(false);
        helmet.transform.localScale = Vector3.one * 0.12f * 1.36f; helmet.transform.localRotation = Quaternion.Euler(-4f, 180f, 0f); helmet.transform.localPosition = V(0f, -0.215f, -0.005f);
        // Flippers, feet on skates, a tail
        foreach (float s in new[] { -1f, 1f }) { var arm = Holder(p, V(s * 0.27f, 0.72f, 0f), V(0f, 0f, s * (s < 0f ? left : right))); Ball(arm, V(s * 0.012f, -0.23f, 0f), V(0.085f, 0.52f, 0.20f), black, V(0f, 0f, s * 4f)); var foot = Holder(p, V(s * 0.145f, 0.055f, 0.07f), V(0f, s * 14f, 0f)); Ball(foot, V(0f, 0f, 0.05f), V(0.20f, 0.095f, 0.34f), orange); Box(foot, V(0f, -0.055f, 0.03f), Vector3.zero, V(0.045f, 0.03f, 0.30f), black, 0.008f); Box(foot, V(0f, -0.088f, 0.03f), Vector3.zero, V(0.012f, 0.045f, 0.36f), steel, 0.003f); }
        Ball(p, V(0f, 0.10f, -0.30f), V(0.20f, 0.07f, 0.26f), black, V(-24f, 0f, 0f)); return p;
    }

    /// <summary>One half of a broken stick: what lies on one side of z = where (in the stick's own measures), its end splintered.</summary>
    public Transform Half(Transform stick, float where, bool blade)
    {
        foreach (var mf in stick.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh).ToArray())
        {
            var mesh = mf.sharedMesh; var here = stick.worldToLocalMatrix * mf.transform.localToWorldMatrix; var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var cut = new Mesh { indexFormat = IndexFormat.UInt32 }; made.Add(cut); var v2 = new List<Vector3>(); var n2 = new List<Vector3>(); var u2 = new List<Vector2>(); var subs = new List<List<int>>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var t = mesh.GetTriangles(sub); var t2 = new List<int>();
                for (int k = 0; k < t.Length; k += 3)
                {
                    var poly = new List<(Vector3 p, Vector3 n, Vector2 u)> { (p[t[k]], n[t[k]], uv[t[k]]), (p[t[k + 1]], n[t[k + 1]], uv[t[k + 1]]), (p[t[k + 2]], n[t[k + 2]], uv[t[k + 2]]) }; var next = new List<(Vector3 p, Vector3 n, Vector2 u)>();
                    float D(Vector3 q) { q = here.MultiplyPoint3x4(q); float edge = where + 0.05f * Mathf.Sin(q.y * 190f + 1f) + 0.03f * Mathf.Sin(q.y * 71f + q.x * 160f); return blade ? q.z - edge : edge - q.z; }
                    for (int i = 0; i < 3; i++) { var a = poly[i]; var b = poly[(i + 1) % 3]; float da = D(a.p), db = D(b.p); if (da >= 0f) next.Add(a); if (da >= 0f != db >= 0f) { float s = da / (da - db); next.Add((Vector3.Lerp(a.p, b.p, s), Vector3.Lerp(a.n, b.n, s), Vector2.Lerp(a.u, b.u, s))); } }
                    if (next.Count < 3) continue; int first = v2.Count; foreach (var c in next) { v2.Add(c.p); n2.Add(c.n); u2.Add(c.u); } for (int i = 1; i + 1 < next.Count; i++) t2.AddRange(new[] { first, first + i, first + i + 1 });
                }
                subs.Add(t2);
            }
            cut.SetVertices(v2); cut.SetNormals(n2); cut.SetUVs(0, u2); cut.subMeshCount = subs.Count; for (int i = 0; i < subs.Count; i++) cut.SetTriangles(subs[i], i); cut.RecalculateBounds(); cut.RecalculateTangents(); mf.sharedMesh = cut;
        }
        // Splinters
        var wood = Paint(new Color(0.80f, 0.60f, 0.36f), 0.2f); for (int i = 0; i < 9; i++) { float y = -0.05f + 0.10f * ((i * 0.618f) % 1f), l = 0.05f + 0.10f * ((i * 0.377f + 0.2f) % 1f); var s = Holder(stick, V((i % 3 - 1) * 0.012f, y, where), V(blade ? -90f : 90f, 0f, 0f)); Tooth(s, Vector3.zero, 0f, l, 0.010f, wood); }
        return stick;
    }

    /// <summary>A goal: red pipes, white net.</summary>
    public Transform Goal(Vector3 at, Vector3 turn, Color pipe)
    {
        var g = Holder(null, at, turn, 1f, "Goal"); var red = Paint(pipe, 0.6f); var cord = Paint(new Color(0.85f, 0.87f, 0.9f), 0.2f); const float w = 1.75f, h = 1.72f, r = 0.05f;
        foreach (float s in new[] { -1f, 1f }) { Rod(g, V(s * w, 0f, 0f), V(s * w, h, 0f), r, red); Rod(g, V(s * w, 0.05f, 0f), V(s * w * 0.86f, 0.05f, -1.5f), r * 0.8f, red); Ball(g, V(s * w, h, 0f), Vector3.one * r * 2f, red); } Rod(g, V(-w, h, 0f), V(w, h, 0f), r, red); Rod(g, V(-w * 0.86f, 0.05f, -1.5f), V(w * 0.86f, 0.05f, -1.5f), r * 0.8f, red);
        Vector3 Back(float x, float t) => V(x * Mathf.Lerp(1f, 0.86f, Mathf.Clamp01(t * 1.6f)), t < 0.35f ? h - 0.02f - t * 0.10f : Mathf.Lerp(h - 0.055f, 0.05f, (t - 0.35f) / 0.65f), -(t < 0.35f ? t / 0.35f * 0.75f : Mathf.Lerp(0.75f, 1.5f, (t - 0.35f) / 0.65f)));
        for (int i = 0; i <= 30; i++) { float x = Mathf.Lerp(-w, w, i / 30f); for (int k = 0; k < 14; k++) Rod(g, Back(x, k / 14f), Back(x, (k + 1f) / 14f), 0.006f, cord); } for (int k = 1; k < 20; k++) Rod(g, Back(-w, k / 20f), Back(w, k / 20f), 0.006f, cord);
        foreach (float s in new[] { -1f, 1f }) for (int i = 1; i < 12; i++) { float t = i / 12f; Rod(g, V(s * w, h * t, 0f), V(s * w * 0.86f, h * t * Mathf.Lerp(0.5f, 0.98f, t) * 0.98f, -1.5f + 0.75f * t), 0.006f, cord); }
        return g;
    }
}
