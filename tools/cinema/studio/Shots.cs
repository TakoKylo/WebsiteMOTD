using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public static partial class Shots
{
    const string To = "C:/cinema/characters/";     // where the pictures go
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    /// <summary>What the characters look like from all sides, and all of their faces.</summary>
    public static IEnumerator Look()
    {
        using (var s = new Set())
        {
            s.Sky = new Color(0.35f, 0.37f, 0.42f); s.Ground = new Color(0.16f, 0.15f, 0.14f); s.Mirror = d => Color.white * (d.y > 0.4f ? 0.8f : 0.15f); s.Sun(V(-0.6f, 0.9f, 1f), new Color(1f, 0.95f, 0.88f), 1.6f);
            s.Actor_(false, true, 2048, 513, -1, -1, "7", "FRONT").At(-3f, 0f, 0f).Turn(0f); s.Actor_(false, false, 2050, 512, 1027, -1, "21", "SHERIFF").At(-1.5f, 0f, 0f).Turn(35f); s.Actor_(false, true, 2052, 538, 1024, 1536, "99", "BACK").At(0f, 0f, 0f).Turn(150f);
            s.Actor_(true, false, 2048, 527, -1, -1, "31", "GOALIE").At(1.7f, 0f, 0f).Turn(0f); s.Actor_(true, true, 2053, 526, 1030, -1, "1", "GOALIE").At(3.5f, 0f, 0f).Turn(-35f); s.Stick(false, true, 2621, V(-3f, 0.6f, 1f), V(0f, 90f, 0f)); s.Stick(true, false, 2621, V(1.7f, 0.6f, 1f), V(0f, 90f, 0f)); s.Puck(V(0f, 0.06f, 1f), V(0f, 0f, 0f));
            yield return s.Take(To + "look.png", 2400, 1000, V(0f, 1.3f, 9f), V(0f, 1.05f, 0f), 17f);
        }
    }

    public static IEnumerator Faces()
    {
        using (var s = new Set())
        {
            s.Sky = new Color(0.3f, 0.32f, 0.36f); s.Ground = new Color(0.12f, 0.11f, 0.1f); s.Mirror = d => Color.white * (d.y > 0.4f ? 0.8f : 0.15f); s.Sun(V(-0.6f, 0.7f, 1f), new Color(1f, 0.95f, 0.88f), 1.7f);
            int[] heads = { 512, 513, 514, 516, 537, 538, 539, 526, 527 }, lips = { 1024, 1025, 1026, 1027, 1029, 1030 }, beards = { 1536, 1537, 1538, 1539, 1540 };
            for (int i = 0; i < 9; i++) s.Actor_(heads[i] is 526 or 527, i % 2 == 0, 2048, heads[i]).At((i - 4) * 1.05f, 1.35f, 0f).Turn(i % 3 == 2 ? 30f : 0f);
            for (int i = 0; i < 6; i++) s.Actor_(false, i % 2 == 0, 2050, 537, lips[i]).At((i - 4) * 1.05f, 0f, 0f).Turn(i % 3 == 2 ? 30f : 0f);
            for (int i = 0; i < 3; i++) s.Actor_(false, i % 2 == 0, 2118 + i, 537, -1, beards[i]).At((i + 2) * 1.05f, 0f, 0f).Turn(0f);
            yield return s.Take(To + "faces.png", 2400, 900, V(0f, 2.2f, 12f), V(0f, 2.3f, 0f), 12.5f);
        }
    }

    public static IEnumerator Go(string names)
    {
        foreach (var name in names.Split(',')) { var m = typeof(Shots).GetMethod(name); if (m == null) throw new Exception("no shot " + name); yield return (IEnumerator)m.Invoke(null, null); }
    }
}

public static partial class Shots
{
    /// <summary>The things I made, from several sides.</summary>
    public static IEnumerator Things()
    {
        using (var s = new Set())
        {
            s.Sky = new Color(0.35f, 0.37f, 0.42f); s.Ground = new Color(0.16f, 0.15f, 0.14f); s.Mirror = d => Color.white * (d.y > 0.4f ? 0.8f : 0.15f); s.Sun(V(-0.6f, 0.9f, 1f), new Color(1f, 0.95f, 0.88f), 1.6f);
            for (int i = 0; i < 4; i++) { var a = s.Actor_(false, i % 2 == 0, 2050, 537, 1027).At((i - 1.5f) * 1.25f, 0f, 0f).Turn(i * 100f); s.CowboyHat(a, C(0x8a5a30), C(0x2a160c)); s.Badge(a, C(0xffc040)); }
            for (int i = 0; i < 4; i++) { var a = s.Actor_(false, false, 2048, 537, 1030).At((i - 1.5f) * 1.25f, 2.3f, 0f).Turn(i * 100f); s.Tails(a, C(0x24222c), C(0xb3121c)); s.TopHat(a.Head, V(0f, 0.31f, -0.004f), V(-3f, 0f, -5f), C(0x24222c), C(0xb3121c)); if (i > 0) s.Cape(a, C(0x24222c), C(0xa80f18)); }
            for (int i = 0; i < 4; i++) { var p = s.Penguin(1.2f); p.localPosition = V((i - 1.5f) * 1.25f, 4.9f, 0f); p.localEulerAngles = V(0f, i * 100f, 0f); }
            yield return s.Take(To + "things.png", 1500, 1900, V(0f, 3.4f, 16f), V(0f, 3.2f, 0f), 26f);
        }
    }
}
