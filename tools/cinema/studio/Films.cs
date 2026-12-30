using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Cam = Set.Cam;

/// <summary>What each film poster is made of: characters of the game, dressed, posed and lit for it. The rest is painted by the builder (Posters.cs).</summary>
public static partial class Shots
{
    static Color C(uint rgb, float k = 1f) => new Color(((rgb >> 16) & 255) / 255f * k, ((rgb >> 8) & 255) / 255f * k, (rgb & 255) / 255f * k);
    /// <summary>A lamp that gives so much light where it looks at.</summary>
    static Light Beam(Set s, Vector3 from, Vector3 to, Color color, float level, float angle = 50f, bool shadow = true) => s.Lamp(from, to, color, level * (to - from).sqrMagnitude, angle, shadow, (to - from).magnitude * 3f);
    static float Up(float d, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, d));
    static Transform Group(Set s, params Transform[] things) { var g = s.Holder(null, Vector3.zero, Vector3.zero, 1f, "Group"); foreach (var t in things) t.SetParent(g, true); return g; }

    static Cam OvertimeCam => new Cam(V(0.34f, 0.52f, -4.5f), V(-0.02f, 1.06f, 0f), 39f);
    /// The last man on the ice, against the lamps of an empty arena
    public static IEnumerator Overtime()
    {
        using (var s = new Set())
        {
            var cam = OvertimeCam;
            s.Sky = C(0x5a86a8, 0.10f); s.Ground = C(0x5a86a8, 0.07f); s.Mirror = d => d.z > 0f && d.y > 0.15f && d.y < 0.75f ? C(0xd8f0ff, 1.4f) : C(0x1a2c3a, 0.35f);
            Beam(s, V(-6f, 8f, 13f), V(0f, 1.1f, 0f), C(0xd4ecff), 3.4f, 40f); Beam(s, V(6.5f, 8f, 12f), V(0f, 1.1f, 0f), C(0xfff0d8), 3.0f, 40f); Beam(s, V(0f, 9f, 16f), V(0f, 1.3f, 0f), C(0xe8f6ff), 1.6f, 40f, false); Beam(s, V(-2.5f, 2.4f, -5f), V(0f, 1.3f, 0f), C(0x7fb4dc), 0.42f, 50f, false);
            var hero = s.Actor_(false, true, 2054, 513, -1, -1, "61", "HARTWICK").At(0f, -0.24f, 0f).Turn(7f).Pose(6f, -5f, 0f, 3f, -14f, 0f); var stick = s.Stick(false, true, 2621, V(0.60f, 0.50f, 0.86f), V(33f, 14f, 0f)); var all = Group(s, hero.Body, stick);
            yield return s.Layer(To + "overtime-hero.png", cam, all); yield return s.Below(To + "overtime-mirror.png", cam, all); yield return s.Light(To + "overtime-light.png", cam);
        }
        using (var s = new Set())
        {
            var cam = OvertimeCam; s.Sky = C(0x5a86a8, 0.30f); s.Ground = C(0x5a86a8, 0.25f); Beam(s, V(-3f, 9f, 13f), V(-2.6f, 1f, 15f), Color.white, 2.0f, 50f);
            var rival = s.Actor_(true, false, 2048, 527, -1, -1, "1", "").At(-2.95f, 0f, 15f).Turn(166f); var goal = s.Goal(V(-2.95f, 0f, 16.6f), V(0f, 180f, 0f), C(0xc81e1e)); yield return s.Layer(To + "overtime-goal.png", cam);
            yield return Set.Real(To + "overtime-rink.png", cam, V(2.95f, 0f, 23.7f), 0f, 1f);
        }
    }

    /// The ice machine, somebody who should not be driving it, and somebody in its way
    public static IEnumerator Resurfacer()
    {
        var cam = new Cam(V(0f, 0.62f, 12f), V(0f, 2.42f, 0f), 35f);
        using (var s = new Set())
        {
            s.Sky = C(0x5f8a92, 0.13f); s.Ground = C(0x3a5a60, 0.05f); s.Mirror = d => C(0x7fb0b8, 0.10f + 0.5f * Up(d.y, 0.3f, 0.9f));
            Beam(s, V(-7f, 8f, -9f), V(0f, 2f, 0f), C(0x9fd8e0), 3.0f, 50f); Beam(s, V(8f, 7f, -8f), V(0f, 2f, 0f), C(0x9fd8e0), 2.4f, 50f); Beam(s, V(-3f, 7.5f, 7f), V(0f, 2.2f, 0f), C(0x6fa0ac), 0.55f, 50f); Beam(s, V(0f, 0.2f, 5f), V(0f, 1.6f, 0f), C(0xff5a30), 0.16f, 60f, false);
            var (machine, lights) = s.Resurfacer(1.6f, C(0x3c0d0c)); 
            var driver = s.Actor_(false, false, 2049, 516, -1, 1536); s.Dye(driver, "Torso", C(0x2a0a0a), 0.3f); s.Dye(driver, "Skin", C(0x6a5a50), 0.2f); driver.At(0f, 2.20f, -2.75f).Pose(12f, 0f, 0f, 10f, 0f, 0f); driver.Body.localScale = Vector3.one * 1.5f; Beam(s, V(0f, 3.75f, 0.9f), V(0f, 4.95f, -2.5f), C(0xff4a20), 0.20f, 34f, false);
            yield return s.Layer(To + "resurfacer-machine.png", cam); yield return s.Below(To + "resurfacer-mirror.png", cam);
        }
        using (var s = new Set())
        {
            s.Sky = C(0x5f8a92, 0.02f); s.Ground = C(0x3a5a60, 0.01f); s.Mirror = d => d.z < -0.5f && Mathf.Abs(d.y) < 0.4f ? C(0xffe6b0, 1.5f) : Color.black;
            var victim = s.Actor_(false, true, 2048, 537, -1, -1, "13", "ICING").At(-0.42f, 0f, 4.6f).Pose(24f, 0f, 0f, 20f, -10f, 0f); victim.Body.localPosition = V(-0.38f, -0.22f, 4.0f); victim.Body.localRotation = Quaternion.Euler(0f, 172f, 0f) * Quaternion.Euler(-52f, 0f, 0f); var stick = s.Stick(false, true, 2621, V(-1.52f, 0.05f, 4.1f), V(0f, 118f, 90f)); stick.localScale = Vector3.one * 0.8f;
            foreach (float x in new[] { -1.12f, 1.12f }) Beam(s, V(x, 2.05f, 0.4f), V(-0.4f, 0.7f, 4.8f), C(0xffe2a6), 3.2f, 60f); Beam(s, V(-3f, 3f, 10f), V(-0.4f, 0.8f, 5.0f), C(0x6fb4c0), 0.34f, 50f, false);
            var all = Group(s, victim.Body, stick); yield return s.Layer(To + "resurfacer-victim.png", cam, all); yield return s.Below(To + "resurfacer-victim-mirror.png", cam, all); yield return s.Light(To + "resurfacer-light.png", cam);
        }
    }

    /// A goalie's face, from very near
    public static IEnumerator SaveMe()
    {
        var cam = new Cam(V(-0.36f, 1.86f, 1.42f), V(0.0f, 1.735f, 0.02f), 33f);
        using (var s = new Set())
        {
            s.Sky = C(0x3a4a60, 0.05f); s.Ground = C(0x401010, 0.05f); s.Mirror = d => d.x < -0.45f ? C(0xff2a18, 1.6f * Up(-d.x, 0.45f, 0.8f)) : d.x > 0.35f && d.z < 0.2f ? C(0x6fd0ff, 2.2f * Up(d.x, 0.35f, 0.8f)) : C(0x101218, 0.3f);
            Beam(s, V(-2.6f, 2.0f, 1.5f), V(0f, 1.8f, 0.1f), C(0xff3a1c), 1.05f, 40f); Beam(s, V(2.2f, 2.7f, -1.2f), V(0f, 1.85f, 0f), C(0x7fd4ff), 5.0f, 40f); Beam(s, V(1.3f, 3.4f, 1.1f), V(0f, 1.8f, 0.1f), C(0x9fd8ff), 0.65f, 30f);
            var goalie = s.Actor_(true, true, 2048, 527).Turn(0f).Pose(0f, 6f, 0f, 9f, -10f, 0f); s.Dye(goalie, "Eyes", C(0x140806), 0.9f); s.Dye(goalie, "Torso", C(0x0c1016), 0.35f); yield return s.Layer(To + "saveme-goalie.png", cam);
        }
        using (var s = new Set()) { s.Sky = C(0x404858, 0.10f); s.Ground = C(0x401010, 0.05f); s.Mirror = d => d.x > 0f ? C(0x6fd0ff, 0.9f) : C(0xff2a18, 0.7f); Beam(s, V(2f, 3f, 0.5f), V(-0.2f, 1.7f, 0.7f), C(0x9fe0ff), 3f); Beam(s, V(-2f, 1.2f, 1.4f), V(-0.2f, 1.7f, 0.7f), C(0xff3a20), 2f); s.Puck(V(-0.215f, 1.682f, 0.70f), V(58f, 20f, -16f), 0.46f); yield return s.Layer(To + "saveme-puck.png", cam); }
    }

    /// The Great Fakini and his three pucks
    public static IEnumerator HatTrick()
    {
        var cam = new Cam(V(0f, 1.12f, 6.4f), V(0f, 1.26f, 0f), 27f);
        using (var s = new Set())
        {
            s.Sky = C(0xffd9a0, 0.14f); s.Ground = C(0xffb050, 0.16f); s.Mirror = d => C(0xffd9a0, 0.10f + 0.9f * Up(d.y, 0.2f, 0.7f) + 0.5f * Up(Mathf.Abs(d.x), 0.7f, 0.95f));
            Beam(s, V(-2.4f, 3.6f, 4.2f), V(0f, 1.4f, 0f), C(0xfff0d4), 1.65f, 40f); Beam(s, V(3.0f, 2.4f, -2.4f), V(0f, 1.4f, 0f), C(0xffb648), 2.6f, 40f); Beam(s, V(-3.0f, 2.6f, -2.4f), V(0f, 1.4f, 0f), C(0xff7a3c), 2.4f, 40f); Beam(s, V(0f, -0.6f, 3.4f), V(0f, 1.5f, 0f), C(0xffa040), 0.55f, 50f, false);
            var a = s.Actor_(false, false, 2048, 537, 1030).At(0f, -0.14f, 0f).Turn(0f).Pose(-3f, 0f, 0f, -2f, 0f, 3f); s.Dye(a, "Hair", C(0x140d0a), 0.5f); s.Dye(a, "Facial Hair", C(0x140d0a), 0.5f); s.Tails(a, C(0x0c0b10), C(0xb3121c)); var hat = s.TopHat(a.Head, V(0.008f, 0.318f, -0.010f), V(-5f, 0f, -6f), C(0x0a090d), C(0xb3121c)); var cape = s.Cape(a, C(0x0b0a10), C(0xa80f18), 1.36f, 0f, 124f);
            var man = Group(s, a.Body); yield return s.Layer(To + "hattrick-man.png", cam, man);
            var wand = s.Stick(false, false, 2621, Vector3.zero, Vector3.zero); wand.localScale = Vector3.one * 0.74f; wand.localPosition = V(-0.77f, 0.80f, 0.52f); wand.localRotation = Quaternion.Euler(0f, 0f, 96f) * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 180f); yield return s.Layer(To + "hattrick-wand.png", cam, wand);
        }
        using (var s = new Set())
        {
            s.Sky = C(0xffd9a0, 0.20f); s.Ground = C(0xffb050, 0.35f); s.Mirror = d => C(0xffd9a0, 0.2f + 1.1f * Up(d.y, 0.1f, 0.6f)); Beam(s, V(-2.4f, 4.6f, 3.2f), V(0f, 2.2f, 0.5f), C(0xfff0d4), 2.4f, 50f); Beam(s, V(3.0f, 3.4f, -2.0f), V(0f, 2.2f, 0.5f), C(0xffb648), 3.6f, 50f); Beam(s, V(0f, 0.6f, 2.0f), V(0f, 2.2f, 0.5f), C(0xffc050), 1.2f, 60f, false);
            void Fly(float x, float y, float tilt, float roll, float size) { var p = s.Puck(V(x, y, 0.45f), Vector3.zero, size); p.localRotation = Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(tilt, 0f, 0f) * Quaternion.Euler(0f, 90f, 0f); } Fly(-0.56f, 2.02f, 46f, -20f, 0.80f); Fly(0f, 2.29f, 58f, 4f, 0.88f); Fly(0.60f, 2.02f, 46f, 22f, 0.80f); yield return s.Layer(To + "hattrick-pucks.png", cam);
        }
    }

    /// Two men with hats, one puck, one sun
    public static IEnumerator LastFaceoff()
    {
        var cam = new Cam(V(0.34f, 0.62f, -3.9f), V(-0.02f, 1.02f, 6f), 41f);
        void Light_(Set s) { s.Sky = C(0x8a6ab8, 0.26f); s.Ground = C(0x9a4a2c, 0.14f); s.Mirror = d => d.z > 0f ? C(0xff9a40, 0.9f * Up(d.z, 0.2f, 0.9f)) : C(0x5a1c10, 0.2f); s.Sun(V(-0.16f, 0.20f, 1f), C(0xffa040), 3.6f); Beam(s, V(-3f, 2f, -4f), V(0.6f, 1.2f, 0.2f), C(0x8a90e0), 0.42f, 60f, false); }
        using (var s = new Set())
        {
            Light_(s); var a = s.Actor_(false, true, 2050, 537, -1, -1, "1", "SHERIFF").At(0.74f, -0.24f, 0.10f).Turn(-10f).Pose(2f, 6f, 0f, 2f, -16f, 0f); s.CowboyHat(a, C(0x8a5a32), C(0x2a160c), -3f, 3f); var stick = s.Stick(false, true, 2621, V(0.12f, 0.50f, 0.90f), V(33f, -12f, 0f)); var near = Group(s, a.Body, stick);
            var b = s.Actor_(false, false, 2050, 537, 1027, -1).At(-0.66f, -0.28f, 6.6f).Turn(174f).Pose(3f, 0f, 0f, 8f, 0f, 0f); s.CowboyHat(b, C(0x191412), C(0x5a1410), 2f); var gun = s.Stick(false, false, 2595, V(-1.26f, 0.44f, 5.8f), V(33f, 166f, 0f)); var far = Group(s, b.Body, gun);
            var puck = Group(s, s.Puck(V(-0.16f, 0.05f, 1.55f), V(0f, 110f, 0f), 1.25f)); Set.Reach = 24f;
            yield return s.Layer(To + "faceoff-near.png", cam, near); yield return s.Layer(To + "faceoff-far.png", cam, far); yield return s.Layer(To + "faceoff-puck.png", cam, puck); yield return s.Light(To + "faceoff-light.png", cam); yield return s.Below(To + "faceoff-far-mirror.png", cam, far); yield return s.Below(To + "faceoff-near-mirror.png", cam, near); Set.Reach = 14f;
        }
    }

    /// The crew of the ice breaker
    public static IEnumerator DeepFreeze()
    {
        var cam = new Cam(V(0f, 0.55f, 4.9f), V(0f, 1.36f, 0f), 36f);
        using (var s = new Set())
        {
            // The visors mirror a sunset over a grid
            s.Sky = C(0x5a3aa0, 0.16f); s.Ground = C(0x20c0e0, 0.10f); s.Mirror = d => d.y > 0f ? Color.Lerp(C(0xff3a9a, 2.4f), C(0x3a1a90, 0.5f), Up(d.y, 0f, 0.55f)) : Color.Lerp(C(0x18e0ff, Mathf.Abs(Mathf.Repeat(d.x * 7f, 1f) - 0.5f) < 0.07f || Mathf.Abs(Mathf.Repeat(1f / Mathf.Max(0.05f, -d.y), 1f) - 0.5f) < 0.1f ? 1.6f : 0.05f), C(0x0a0420, 0.2f), Up(-d.y, 0.1f, 0.7f));
            Beam(s, V(-3.2f, 1.7f, 1.6f), V(0f, 1.4f, 0f), C(0xff2f95), 2.4f, 50f); Beam(s, V(3.2f, 2.0f, 1.4f), V(0f, 1.4f, 0f), C(0x18d4ff), 2.6f, 50f); Beam(s, V(0f, 3.6f, -3f), V(0f, 1.6f, 0f), C(0xffffff), 2.6f, 50f); Beam(s, V(0f, 1.6f, 4.4f), V(0f, 1.5f, 0f), C(0x9a80ff), 0.35f, 40f, false);
            var hero = s.Actor_(false, true, 2052, 516, -1, -1, "3", "").At(0f, -0.12f, 0.35f).Turn(-8f).Pose(-2f, 8f, 0f, -3f, 10f, 0f); var her = s.Actor_(false, false, 2052, 539).At(-0.80f, -0.16f, -0.75f).Turn(24f).Pose(0f, 0f, 3f, 0f, -14f, 0f); s.Dye(her, "Hair", C(0x9fe8ff), 0.5f); var big = s.Actor_(true, false, 2052, 527).At(0.86f, -0.05f, -0.95f).Turn(-20f).Pose(0f, 0f, 0f, 3f, 6f, 0f);
            var crew = Group(s, her.Body, big.Body); var front = Group(s, hero.Body); yield return s.Layer(To + "freeze-crew.png", cam, crew); yield return s.Layer(To + "freeze-hero.png", cam, front);
            // A stick made of light
            var stick = s.Stick(false, true, 2621, V(-0.56f, 0.96f, 0.95f), Vector3.zero); stick.localScale = Vector3.one * 0.72f; stick.localRotation = Quaternion.Euler(0f, 0f, 76f) * Quaternion.Euler(0f, 90f, 0f); s.Cover(stick, s.Paint(Color.black, 0.5f, 0f, C(0x9ff4ff, 1.4f))); yield return s.Layer(To + "freeze-stick.png", cam, stick);
        }
    }

    /// Back to back
    public static IEnumerator FirstCheck()
    {
        var cam = new Cam(V(0f, 1.40f, 6.6f), V(0f, 1.22f, 0f), 24f);
        using (var s = new Set())
        {
            s.Sky = C(0xfff4f0, 0.55f); s.Ground = C(0xffd4d4, 0.42f); s.Mirror = d => Color.white * (0.4f + 0.6f * Up(d.y, 0.1f, 0.8f)); Beam(s, V(-3.2f, 4.2f, 5f), V(0f, 1.3f, 0f), C(0xfff6ec), 0.85f, 40f); Beam(s, V(3.4f, 3.2f, 4f), V(0f, 1.3f, 0f), C(0xffe4e4), 0.35f, 40f, false); Beam(s, V(0f, 4f, -4f), V(0f, 1.5f, 0f), Color.white, 0.8f, 40f, false);
            var he = s.Actor_(false, true, 2053, 537, -1, 1538, "7", "").At(-0.37f, -0.10f, 0f).Turn(-58f, 0f, -5f).Pose(0f, 0f, 0f, 4f, 42f, 4f); var she = s.Actor_(false, false, 2053, 539, -1, -1, "8", "").At(0.37f, -0.10f, 0f).Turn(58f, 0f, 5f).Pose(-2f, 0f, 0f, -3f, -40f, -5f); s.Dye(she, "Hair", C(0xc8541c), 0.4f); s.Dye(he, "Hair", C(0x3a2416), 0.3f); s.Dye(he, "Facial Hair", C(0x3a2416), 0.3f);
            var pair = Group(s, he.Body, she.Body); yield return s.Layer(To + "check-pair.png", cam, pair);
            // Hers is whole. His is not.
            var hers = s.Stick(false, false, 2621, Vector3.zero, Vector3.zero); hers.localScale = Vector3.one * 0.72f; hers.localPosition = V(0.70f, 1.22f, -0.42f); hers.localRotation = Quaternion.Euler(0f, 0f, 64f) * Quaternion.Euler(0f, 90f, 0f); yield return s.Layer(To + "check-hers.png", cam, hers);
            var low = s.Stick(false, true, 2621, Vector3.zero, Vector3.zero); low.localScale = Vector3.one * 0.64f; low.localPosition = V(-0.03f, 0.62f, 0.62f); low.localRotation = Quaternion.Euler(0f, 0f, 23f) * Quaternion.Euler(0f, 90f, 0f); s.Half(low, 0f, false); var top = s.Stick(false, true, 2621, Vector3.zero, Vector3.zero); top.localScale = Vector3.one * 0.64f; top.localPosition = V(0.03f, 0.64f, 0.62f); top.localRotation = Quaternion.Euler(0f, 0f, -20f) * Quaternion.Euler(0f, 90f, 0f); s.Half(top, 0.02f, true); yield return s.Layer(To + "check-broken.png", cam, Group(s, low, top));
        }
    }

    /// Two minutes
    public static IEnumerator PenaltyBox()
    {
        var cam = new Cam(V(0f, 2.05f, 6.3f), V(0f, 1.10f, 0f), 30f);
        using (var s = new Set())
        {
            s.Sky = C(0x6a7a70, 0.030f); s.Ground = C(0x401008, 0.02f); s.Mirror = d => C(0xffe0a0, 0.8f * Up(d.y, 0.6f, 0.95f)); Beam(s, V(0.0f, 5.2f, -1.7f), V(0f, 0.6f, 0.35f), C(0xffe2a8), 4.6f, 44f); Beam(s, V(0f, 4.6f, 2.4f), V(0f, 1.2f, 0f), C(0xff3a18), 0.42f, 50f, false); Beam(s, V(-4f, 1.5f, 4f), V(0f, 1f, 0f), C(0x7ab0b8), 0.26f, 50f, false);
            var a = s.Actor_(false, false, 2050, 512, 1024, -1, "44", "").At(0f, 0f, 0f).Turn(-10f).Pose(19f, 0f, 0f, 9f, 6f, 0f); var bench = Group(s, s.Box(null, V(0f, 0.43f, 0f), Vector3.zero, V(2.1f, 0.09f, 0.52f), s.Paint(C(0x4a3320), 0.3f), 0.015f), s.Box(null, V(-0.85f, 0.2f, 0f), Vector3.zero, V(0.09f, 0.4f, 0.46f), s.Paint(C(0x20242a), 0.4f), 0.01f), s.Box(null, V(0.85f, 0.2f, 0f), Vector3.zero, V(0.09f, 0.4f, 0.46f), s.Paint(C(0x20242a), 0.4f), 0.01f)); var stick = s.Stick(false, false, 2621, Vector3.zero, Vector3.zero); stick.localPosition = V(0.80f, 1.12f, 0.32f); stick.localRotation = Quaternion.Euler(-8f, 0f, 6f) * Quaternion.Euler(90f, 90f, 0f);
            var bars = s.Holder(null, Vector3.zero, Vector3.zero, 1f, "Bars"); var iron = s.Paint(C(0x15171a), 0.6f, 0.4f); for (int i = 0; i < 10; i++) { float x = (i - 4.5f) * 0.36f; s.Rod(bars, V(x, 0f, 1.15f), V(x, 3.4f, 1.15f), 0.024f, iron); } foreach (float y in new[] { 0.05f, 1.55f, 3.2f }) s.Rod(bars, V(-1.7f, y, 1.15f), V(1.7f, y, 1.15f), 0.030f, iron);
            var man = Group(s, a.Body, bench, stick); yield return s.Layer(To + "penalty-man.png", cam, man); yield return s.Layer(To + "penalty-bars.png", cam, bars); yield return s.Light(To + "penalty-light.png", cam); yield return s.Below(To + "penalty-mirror.png", cam, man);
        }
    }

    /// He can't fly
    public static IEnumerator Penguin()
    {
        var cam = new Cam(V(0f, 0.55f, 5.4f), V(0f, 1.02f, 0f), 33f);
        using (var s = new Set())
        {
            s.Sky = C(0xd8f0ff, 0.42f); s.Ground = C(0xbfe8ff, 0.34f); s.Mirror = d => C(0xe8f8ff, 0.3f + 0.8f * Up(d.y, 0.1f, 0.7f)); s.Sun(V(-0.55f, 0.9f, 0.9f), C(0xfff2d8), 1.35f); Beam(s, V(3f, 2.4f, -3f), V(0f, 1f, 0f), C(0xbfe8ff), 1.6f, 50f, false);
            var bird = s.Penguin(1.22f, -6f, 74f, 48f); bird.localPosition = V(-0.02f, 0.10f, 0.55f); bird.localEulerAngles = V(-6f, 8f, 7f); var stick = s.Stick(false, true, 2595, Vector3.zero, Vector3.zero); stick.localPosition = V(0.62f, 0.70f, 0.72f); stick.localScale = Vector3.one * 0.60f; stick.localRotation = Quaternion.Euler(0f, 0f, 72f) * Quaternion.Euler(0f, 90f, 0f); var hero = Group(s, bird, stick);
            var a = s.Actor_(false, true, 2053, 513, 1024, -1, "4", "").At(-0.60f, 0.34f, -2.0f).Turn(28f, 0f, 22f).Pose(-8f, 0f, 6f, -14f, -14f, 8f); var b = s.Actor_(false, false, 2053, 512, -1, 1536, "5", "").At(0.60f, 0.46f, -2.0f).Turn(-26f, 0f, -24f).Pose(-6f, 0f, -6f, -12f, 14f, -8f); var others = Group(s, a.Body, b.Body);
            var toys = Group(s, s.Puck(V(-0.86f, 0.62f, 0.9f), V(50f, 20f, 30f), 0.8f), s.Puck(V(0.98f, 1.52f, -0.4f), V(-40f, 10f, -50f), 0.8f), s.Puck(V(0.42f, 2.42f, -1.4f), V(60f, 0f, 10f), 0.9f)); var lost = s.Stick(false, true, 2621, Vector3.zero, Vector3.zero); lost.localPosition = V(-0.85f, 2.05f, -2.6f); lost.localRotation = Quaternion.Euler(0f, 0f, 38f) * Quaternion.Euler(0f, 90f, 0f); lost.localScale = Vector3.one * 0.8f; others = Group(s, others, lost);
            yield return s.Layer(To + "penguin-hero.png", cam, hero); yield return s.Layer(To + "penguin-others.png", cam, others); yield return s.Layer(To + "penguin-pucks.png", cam, toys); yield return s.Light(To + "penguin-light.png", cam);
        }
    }

    /// Three of them, and a line
    public static IEnumerator BlueLine()
    {
        var cam = new Cam(V(0f, 0.36f, 7.4f), V(0f, 1.52f, 0f), 30f);
        using (var s = new Set())
        {
            s.Sky = C(0x4a6a9a, 0.07f); s.Ground = C(0x2060ff, 0.22f); s.Mirror = d => d.z < -0.2f ? C(0x9fc4ff, 0.9f) : C(0x3a5a90, 0.12f + 0.3f * Up(d.y, 0.4f, 0.9f)); Beam(s, V(-4.5f, 5.5f, -6f), V(-0.2f, 1.2f, 0f), C(0xaecdff), 4.4f, 50f); Beam(s, V(4.5f, 5f, -6f), V(0.2f, 1.2f, 0f), C(0xffd0a0), 3.0f, 50f); Beam(s, V(-3f, 4f, 6f), V(0f, 1.3f, 0f), C(0x7f9fd0), 0.42f, 50f); Beam(s, V(0f, 0.1f, 3.2f), V(0f, 1.2f, 0f), C(0x2f7bff), 0.60f, 90f, false);
            var a = s.Actor_(false, true, 2050, 514, 1024, -1).At(0f, -0.28f, 0.9f).Turn(0f, 0f, 0f).Pose(4f, 5f, -2f, 0f, -4f, 0f); var b = s.Actor_(false, true, 2050, 537, -1, 1539).At(-0.92f, -0.28f, 0f).Turn(9f).Pose(4f, -6f, 2f, 2f, 0f, 0f); var c = s.Actor_(false, true, 2050, 516, -1, 1536).At(0.94f, -0.28f, -0.1f).Turn(-9f).Pose(4f, 8f, -2f, 2f, -2f, 0f);
            Transform Held(Vector3 at, float tilt, float yaw, int skin) { var t = s.Stick(false, true, skin, Vector3.zero, Vector3.zero); t.localPosition = at; t.localRotation = Quaternion.Euler(0f, yaw, tilt) * Quaternion.Euler(0f, 90f, 0f); return t; }
            var all = Group(s, a.Body, b.Body, c.Body, Held(V(0.50f, 1.02f, 1.30f), 98f, 0f, 2621), Held(V(-1.18f, 0.86f, 0.42f), 262f, 0f, 2622), Held(V(1.30f, 1.02f, 0.30f), 76f, 0f, 2621)); yield return s.Layer(To + "blueline-men.png", cam, all); yield return s.Below(To + "blueline-mirror.png", cam, all); yield return s.Light(To + "blueline-light.png", cam);
        }
    }

    /// From the front row of the disaster
    public static IEnumerator GiantGoalie()
    {
        var cam = new Cam(V(0.55f, 0.12f, 3.9f), V(0.10f, 1.36f, 0f), 47f);
        using (var s = new Set())
        {
            s.Sky = C(0xffe08a, 0.24f); s.Ground = C(0xff6a2a, 0.34f); s.Mirror = d => C(0xffd070, 0.2f + 0.9f * Up(d.y, 0.2f, 0.8f)); Beam(s, V(-3.4f, 5f, 3.4f), V(0f, 1.4f, 0f), C(0xfff0b8), 1.9f, 50f); Beam(s, V(2.8f, 0.4f, 2.2f), V(0f, 1.2f, 0f), C(0xff5a1e), 1.4f, 60f); Beam(s, V(3.4f, 3.4f, -2.6f), V(0f, 1.6f, 0f), C(0xffe890), 2.6f, 50f, false);
            var a = s.Actor_(true, false, 2048, 527, -1, -1, "", "").At(0f, 0f, 0f).Turn(6f).Pose(8f, -10f, 0f, 14f, 6f, 0f).Pads(V(-0.40f, 0.0f, 0.24f), V(0f, -8f, 344f), V(0.42f, 0.10f, 0.42f), V(-16f, 14f, 14f)); s.Dye(a, "Eyes", Color.black, 0f, C(0xffe23c, 5f)); var stick = s.Stick(true, false, 2621, Vector3.zero, Vector3.zero); stick.localPosition = V(0.70f, 1.62f, 0.72f); stick.localRotation = Quaternion.Euler(0f, -12f, 122f) * Quaternion.Euler(0f, 90f, 0f); yield return s.Layer(To + "giant-goalie.png", cam, Group(s, a.Body, stick));
        }
        // Everybody runs
        using (var s = new Set())
        {
            var low = new Cam(V(0f, 1.25f, 8.6f), V(0f, 0.84f, 0f), 21f).Size(1512, 760); s.Sky = C(0xffe08a, 0.30f); s.Ground = C(0xff6a2a, 0.20f); s.Mirror = d => C(0xffd070, 0.5f * Up(d.y, 0.2f, 0.8f)); Beam(s, V(-3f, 5f, 6f), V(0f, 1f, 0f), C(0xfff0c8), 1.5f, 50f); Beam(s, V(2f, 4f, -5f), V(0f, 1f, 0f), C(0xff8a30), 2.6f, 60f, false);
            int[] heads = { 512, 537, 513, 538, 512, 539, 537 }, lips = { -1, 1024, -1, -1, 1029, -1, 1027 }, beards = { 1536, -1, -1, 1540, -1, -1, -1 };
            for (int i = 0; i < 7; i++) { float x = (i - 3) * 0.80f, z = i % 2 == 0 ? 0.3f : -0.7f; s.Actor_(false, i % 2 == 0, i % 3 == 0 ? 2050 : 2048, heads[i], lips[i], beards[i]).At(x, -0.18f + 0.13f * ((i * 0.618f) % 1f), z).Turn((i - 3) * 7f + 10f * Mathf.Sin(i * 2f), 14f, 9f * Mathf.Sin(i * 2.7f)).Pose(13f, 0f, 5f * Mathf.Cos(i * 2f), -20f, i % 2 == 0 ? 26f : -24f, 0f); } foreach (int i in new[] { 0, 1, 2 }) { var t = s.Stick(false, i % 2 == 0, 2621, Vector3.zero, Vector3.zero); t.localPosition = V((i - 1) * 1.9f + 0.4f, 0.95f, 0.9f - i * 0.2f); t.localRotation = Quaternion.Euler(0f, 0f, 60f + i * 47f) * Quaternion.Euler(0f, 90f, 0f); t.localScale = Vector3.one * 0.8f; }
            yield return s.Layer(To + "giant-crowd.png", low);
        }
    }

    /// Five men
    public static IEnumerator LineChange()
    {
        int[] heads = { 512, 538, 537, 514, 526 }, lips = { 1024, -1, 1030, -1, -1 }, beards = { -1, 1540, -1, 1537, -1 }, jerseys = { 2050, 2052, 2053, 2049, 2048 }; float[] looks = { -7f, 9f, 0f, -12f, 5f };
        for (int i = 0; i < 5; i++) using (var s = new Set())
        {
            var cam = new Cam(V(0f, 1.74f, 3.3f), V(0f, 1.63f, 0f), 22f).Size(620, 620); s.Sky = C(0xe8ecf0, 0.26f); s.Ground = C(0xd0d4d8, 0.12f); s.Mirror = d => Color.white * (0.1f + 0.9f * Up(d.y, 0.3f, 0.8f)); Beam(s, V(-1.6f, 2.9f, 3.4f), V(0f, 1.75f, 0f), C(0xfffaf0), 1.55f, 40f); Beam(s, V(2.4f, 2.6f, -2f), V(0f, 1.75f, 0f), C(0xdfeaff), 2.2f, 40f); Beam(s, V(-2.4f, 2.6f, -2f), V(0f, 1.75f, 0f), C(0xdfeaff), 1.6f, 40f);
            var a = s.Actor_(i == 4, i % 2 == 0, jerseys[i], heads[i], lips[i], beards[i]).Turn(looks[i] * 0.5f).Pose(0f, 0f, 0f, i == 2 ? -4f : 2f, looks[i], i == 1 ? 4f : 0f); if (i == 1) s.Dye(a, "Hair", C(0xd8b04a), 0.3f); if (i == 1) s.Dye(a, "Facial Hair", C(0xd8b04a), 0.3f); if (i == 2) { s.Dye(a, "Hair", C(0x9a9a9a), 0.3f); s.Dye(a, "Facial Hair", C(0x9a9a9a), 0.3f); } yield return s.Layer(To + "line-" + (i + 1) + ".png", cam);
        }
    }

    /// Nobody between him and us
    public static IEnumerator Breakaway()
    {
        var cam = new Cam(V(-0.78f, 0.34f, 3.75f), V(0.02f, 0.98f, 0.1f), 44f, -9f);
        using (var s = new Set())
        {
            s.Sky = C(0x3a80a8, 0.18f); s.Ground = C(0xff9040, 0.16f); s.Mirror = d => d.x > 0f ? C(0xffb060, 1.4f * Up(d.x, 0.2f, 0.8f)) : C(0x40c0e8, 1.2f * Up(-d.x, 0.2f, 0.8f)); Beam(s, V(3.4f, 2.6f, -1.6f), V(0f, 1.2f, 0f), C(0xff8a2a), 5.0f, 50f); Beam(s, V(-3.2f, 2.8f, -0.4f), V(0f, 1.2f, 0f), C(0x2fc4ee), 3.2f, 50f); Beam(s, V(-1.8f, 3.4f, 4f), V(0f, 1.2f, 0f), C(0xfff2e0), 1.1f, 50f);
            var a = s.Actor_(false, true, 2053, 513, -1, 1538, "9", "").At(0.12f, -0.20f, 0f).Turn(-14f, 20f, -9f).Pose(12f, -12f, 0f, -24f, 8f, 4f); var stick = s.Stick(false, true, 2582, V(-0.42f, 0.50f, 1.02f), V(33f, -16f, 0f)); var all = Group(s, a.Body, stick); var puck = Group(s, s.Puck(V(-0.66f, 0.06f, 1.95f), V(-6f, 90f, -8f), 1.0f)); yield return s.Layer(To + "break-man.png", cam, all); yield return s.Layer(To + "break-puck.png", cam, puck); yield return s.Below(To + "break-mirror.png", cam, all, puck);
        }
    }

    /// The gap in the vault
    public static IEnumerator FiveHole()
    {
        var cam = new Cam(V(0f, 0.34f, -2.05f), V(0f, 0.56f, 6f), 42f);
        using (var s = new Set())
        {
            s.Sky = C(0x8a90a0, 0.035f); s.Ground = C(0xffc060, 0.05f); s.Mirror = d => d.z > 0f ? C(0xffc060, 1.2f * Up(d.z, 0.2f, 0.9f)) : Color.black; Beam(s, V(0f, 2.4f, 9f), V(0f, 0.5f, 0f), C(0xffc870), 4.0f, 50f); Beam(s, V(-2.4f, 1.2f, -2.2f), V(0f, 0.7f, 0f), C(0x7090c0), 0.22f, 50f, false);
            var a = s.Actor_(true, false, 2049, 527, -1, -1, "0", "").At(0f, 0.16f, 0f).Pads(V(-0.56f, -0.16f, 0.05f), V(0f, 0f, 338f), V(0.56f, -0.16f, 0.05f), V(0f, 0f, 22f)); yield return s.Layer(To + "fivehole-goalie.png", cam, a.Body); yield return s.Below(To + "fivehole-goalie-mirror.png", cam, a.Body);
        }
        using (var s = new Set())
        {
            s.Sky = C(0xffc870, 0.12f); s.Ground = C(0xffc060, 0.10f); s.Mirror = d => d.z > 0f ? C(0xffc060, 1.2f) : C(0x303848, 0.3f); Beam(s, V(-1.5f, 4f, 13f), V(0f, 1f, 6.5f), C(0xffd080), 4.5f, 50f); Beam(s, V(-2f, 3f, 1f), V(0f, 1f, 7.6f), C(0xffe4b0), 1.0f, 50f);
            var all = Group(s, s.Actor_(false, true, 2050, 516, -1, -1).At(0f, -0.3f, 7.6f).Turn(180f).Pose(8f, 0f, 0f, 6f, 0f, 0f).Body, s.Actor_(false, true, 2050, 516, 1024, -1).At(-0.80f, -0.3f, 9.2f).Turn(170f).Pose(6f, 0f, 0f, 4f, 0f, 0f).Body, s.Actor_(false, true, 2050, 516, -1, 1536).At(0.80f, -0.3f, 9.2f).Turn(190f).Pose(6f, 0f, 0f, 4f, 0f, 0f).Body, s.Stick(false, true, 2621, V(-0.40f, 0.45f, 6.6f), V(33f, 172f, 0f)), s.Puck(V(-0.10f, 0.05f, 3.3f), V(0f, 90f, 0f), 1f)); yield return s.Layer(To + "fivehole-men.png", cam, all); yield return s.Below(To + "fivehole-men-mirror.png", cam, all); yield return s.Light(To + "fivehole-light.png", cam);
        }
    }

    /// It takes everything
    public static IEnumerator Twister()
    {
        var cam = new Cam(V(0.2f, 0.75f, -5.4f), V(0f, 2.75f, 6f), 50f);
        using (var s = new Set()) { s.Sky = C(0x8aa0a0, 0.14f); s.Ground = C(0x506060, 0.08f); s.Mirror = d => C(0xa0c0c0, 0.4f * Up(d.y, 0.1f, 0.8f)); Beam(s, V(3f, 5f, 9f), V(0f, 1.2f, 0f), C(0xffe8b0), 3.4f, 50f); Beam(s, V(-4f, 5f, 6f), V(0f, 1.2f, 0f), C(0x90d0d0), 2.6f, 50f); Beam(s, V(-2f, 3f, -6f), V(0f, 1.2f, 0f), C(0x7090a0), 0.40f, 50f, false); var a = s.Actor_(false, false, 2053, 539, -1, -1, "20", "GALE").At(0.02f, -0.26f, 0f).Turn(-6f).Pose(4f, 0f, 0f, -9f, 6f, 0f); s.Dye(a, "Hair", C(0x8a4a20), 0.4f); var stick = s.Stick(false, false, 2621, V(0.74f, 0.50f, 0.74f), V(33f, 14f, 0f)); var all = Group(s, a.Body, stick); yield return s.Layer(To + "twister-her.png", cam, all); yield return s.Below(To + "twister-mirror.png", cam, all); yield return s.Light(To + "twister-light.png", cam); }
        using (var s = new Set())
        {
            s.Sky = C(0x9ab0b0, 0.22f); s.Ground = C(0x607070, 0.12f); s.Mirror = d => C(0xa0c0c0, 0.4f * Up(d.y, 0.1f, 0.8f)); s.Sun(V(0.7f, 0.5f, -0.4f), C(0xffe8b8), 1.5f, false); s.Sun(V(-0.8f, 0.3f, 0.5f), C(0x80c8d0), 0.9f, false); var random = new System.Random(12); float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            for (int i = 0; i < 170; i++)
            {
                float h = Mathf.Pow(R(0f, 1f), 0.8f), y = 0.4f + h * 14.5f, w = i * 2.399f, r = (0.8f + 5.4f * Mathf.Pow(h, 1.5f)) * R(0.9f, 1.3f); var at = V(-0.9f * Mathf.Sin(h * 3f) + Mathf.Cos(w) * r, y, 15f + Mathf.Sin(w) * r); var turn = V(R(0f, 360f), R(0f, 360f), R(0f, 360f));
                if (i % 13 == 0) { var p = s.Actor_(i % 2 == 0, i % 4 < 2, 2048, 512).At(0f, 0f, 0f); p.Body.localPosition = at; p.Body.localEulerAngles = turn; } else if (i % 23 == 4 && i < 100) { var g = s.Goal(at, turn, C(0xc02020)); g.localScale = Vector3.one * 0.85f; } else if (i % 3 == 0) s.Stick(false, i % 2 == 0, 2621, at, turn); else { s.Puck(at, turn, R(1.1f, 2f)); }
            }
            yield return s.Layer(To + "twister-things.png", cam);
        }
    }

    /// He still guards it
    public static IEnumerator Ghost()
    {
        var cam = new Cam(V(-0.25f, 0.34f, 5.6f), V(0f, 1.22f, 0f), 34f);
        using (var s = new Set())
        {
            s.Sky = C(0x7fffd0, 0.16f); s.Ground = C(0x40ffc0, 0.30f); s.Mirror = d => C(0x90ffd8, 0.3f + 0.9f * Up(Mathf.Abs(d.x), 0.4f, 0.9f)); Beam(s, V(-2.6f, 3.4f, -2.6f), V(0f, 1.4f, 0f), C(0xb0ffe4), 4.2f, 50f); Beam(s, V(2.8f, 3.2f, -2.4f), V(0f, 1.4f, 0f), C(0xb0ffe4), 3.6f, 50f); Beam(s, V(0.5f, 4f, 4f), V(0f, 1.5f, 0f), C(0x80e8c8), 0.8f, 40f);
            var a = s.Actor_(true, true, 2048, 527, -1, -1, "", "").At(0f, 0.12f, 0f).Turn(-8f).Pose(6f, 0f, 0f, 10f, 4f, -7f); s.Dye(a, "Torso", C(0xbfe8dc), 0.3f); s.Dye(a, "Groin", C(0xbfe8dc), 0.3f); s.Dye(a, "Skin", C(0x9fc8ba), 0.3f); s.Dye(a, "Leg Pad", C(0x8fb0a6), 0.3f); s.Dye(a, "Eyes", Color.black, 0f, C(0x60ffc8, 6f)); var stick = s.Stick(true, true, 2621, Vector3.zero, Vector3.zero); stick.localPosition = V(-0.98f, 0.86f, 0.70f); stick.localRotation = Quaternion.Euler(0f, 16f, -40f) * Quaternion.Euler(0f, 90f, 0f); yield return s.Layer(To + "ghost-goalie.png", cam, Group(s, a.Body, stick));
        }
        using (var s = new Set()) { s.Sky = C(0x4a8a80, 0.12f); s.Ground = C(0x205048, 0.08f); s.Mirror = d => C(0x60a090, 0.3f); Beam(s, V(0f, 1.2f, 0.4f), V(0f, 0.8f, -1.6f), C(0x70ffd0), 0.8f, 140f, false); Beam(s, V(-4f, 7f, -6f), V(0f, 0.9f, -1.2f), C(0xa0d8d0), 2.2f, 50f); var goal = s.Goal(V(0f, 0f, -0.9f), Vector3.zero, C(0x8a1c1c)); yield return s.Layer(To + "ghost-goal.png", cam); yield return s.Below(To + "ghost-goal-mirror.png", cam); }
    }

    /// The All-Seeing Goalie, over a ball that shines (it is painted before them later)
    public static IEnumerator Teller()
    {
        var cam = new Cam(V(0f, 1.42f, 6f), V(0f, 1.31f, 0f), 27.2f);
        using (var s = new Set())
        {
            s.Sky = C(0x6a50c8, 0.16f); s.Ground = C(0x60b8ff, 0.26f); s.Mirror = d => d.y < -0.1f ? C(0x9adcff, 0.9f * Up(-d.y, 0.1f, 0.6f)) : d.x < -0.5f ? C(0xffb868, 1.1f * Up(-d.x, 0.5f, 0.85f)) : C(0x8a60ff, 0.12f + 0.7f * Up(d.x, 0.4f, 0.8f));
            Beam(s, V(0f, 0.35f, 1.7f), V(0f, 1.75f, 0f), C(0x9adcff), 0.95f, 80f, false); Beam(s, V(-2.5f, 2.5f, 3.2f), V(0f, 1.6f, 0f), C(0xffc078), 0.75f, 40f); Beam(s, V(2.9f, 2.7f, -2.0f), V(0f, 1.7f, 0f), C(0xb07aff), 3.2f, 40f); Beam(s, V(-2.9f, 2.7f, -2.0f), V(0f, 1.7f, 0f), C(0xff8a5a), 1.4f, 40f);
            var gold = C(0xc8962e); var g = s.Actor_(true, false, 2048, 526, 1030, 1540).Turn(0f).Pose(3f, 0f, 0f, 7f, 0f, 0f); g.PadLeft.gameObject.SetActive(false); g.PadRight.gameObject.SetActive(false);
            s.Dye(g, "Torso", C(0xa3182e), 0.3f); s.Dye(g, "Helmet", gold, 0.7f); s.Dye(g, "Cage", C(0xefe8d8), 0.7f); s.Dye(g, "Facial Hair", C(0xf2efe6), 0.3f); s.Patch(g.Torso, "torso", 0.007f, s.Paint(gold, 0.6f), new Vector4(0f, 1f, 0f, -0.545f));
            // The mod's own hat. Its shader has its light from numbers: for red, green and blue, how much from where and how much from everywhere
            var things = (System.Collections.IDictionary)System.AppDomain.CurrentDomain.GetAssemblies().Last(x => x.GetName().Name == "WebsiteMOTD").GetType("WebsiteMOTD.CinemaProps").GetField("templates", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            var hat = UnityEngine.Object.Instantiate((GameObject)things["wear 14"], g.Head).transform; hat.gameObject.SetActive(true); hat.localPosition = V(0f, 0.035f, 0f); hat.localRotation = Quaternion.Euler(-4f, 0f, 0f); hat.localScale = Vector3.one * 1.25f;
            var light = new Vector4[3]; void Add(Vector3 from, Color c, float much) { var d = from.normalized; for (int k = 0; k < 3; k++) light[k] += new Vector4(d.x, d.y, d.z, 0.4f) * (c[k] * much); }
            Add(V(0f, -0.6f, 1f), C(0x9adcff), 0.55f); Add(V(-0.6f, 0.4f, 0.8f), C(0xffc078), 0.8f); Add(V(0.8f, 0.4f, -0.5f), C(0xb07aff), 0.9f); for (int k = 0; k < 3; k++) light[k].w += 0.22f;
            var numbers = new MaterialPropertyBlock(); foreach (var r in hat.GetComponentsInChildren<MeshRenderer>(true)) for (int i = 0; i < r.sharedMaterials.Length; i++) { r.GetPropertyBlock(numbers, i); numbers.SetVector("_LooseR", light[0]); numbers.SetVector("_LooseG", light[1]); numbers.SetVector("_LooseB", light[2]); numbers.SetVector("_LooseMirror", Vector4.one * 0.6f); r.SetPropertyBlock(numbers, i); }
            yield return s.Layer(To + "teller-goalie.png", cam);
        }
    }
}
