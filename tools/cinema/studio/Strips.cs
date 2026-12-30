using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// The strips that hang beside the photo booth from the start, made by the booth itself: bots sit down in it, dressed
/// and turned as written here. It needs a cinema that is open, on the machine that hosts it, and two bots.
/// </summary>
public static class Strips
{
    const string To = "C:/cinema/characters/";     // where the pictures go
    const int Seats = 15;                           // the booth's first place, see CinemaPlay
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static Type Ty(string n) => AppDomain.CurrentDomain.GetAssemblies().Last(x => x.GetName().Name == "WebsiteMOTD").GetType("WebsiteMOTD." + n);
    static object Get(string field) => Ty("CinemaBooth").GetField(field, All).GetValue(null);
    static void Set(string field, object to) => Ty("CinemaBooth").GetField(field, All).SetValue(null, to);
    static void Do(string method) => Ty("CinemaBooth").GetMethod(method, All).Invoke(null, null);
    static int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    // What is behind them; the first and the second one, "-" for nobody: team|headgear|mustache|beard|jersey|number|what they put on;
    // four poses with how far down and to the right each looks; their names; the day
    static readonly string[] Plan =
    {
        "0;b|513|1024|-1|2050|9|1;r|513|-1|1536|2049|77|2;0,0,0,0|0,62,0,-62|-20,40,-20,-40|50,0,-22,0;TOP SHELF & BAR DOWN;OPENING NIGHT",
        "3;r|512|1027|1540|2050|13|3;-;0,0,0,0|6,58,0,0|-24,-45,0,0|44,0,0,0;THE SHERIFF OF THE BLUE LINE;OCT 31 2025",
        "1;b|512|-1|-1|2054|4|12;b|515|1029|1539|2052|40|12;0,0,0,0|0,-60,0,60|0,66,0,-66|52,0,52,0;DANGLES & SNIPES;JAN 1 2026",
        "5;-;b|537|-1|1538|2051|8|10;0,0,-24,0|0,0,-10,70|0,0,18,-55|0,0,46,0;SPACE CADET;JUL 20 2026",
        "2;r|539|-1|-1|2053|21|5;b|513|1025|-1|2048|12|4;0,0,0,0|10,60,10,-60|-24,0,40,0|40,0,-24,0;EXTRA BUTTER & EXTRA ICE;AUG 8 2026",
        "4;r|538|-1|1537|2052|2|0;-;0,0,0,0|0,72,0,0|0,-72,0,0|24,20,0,0;THE USUAL SUSPECT;MAR 15 2026",
        "6;b|539|-1|-1|2053|7|11;r|516|1030|-1|2054|96|7;0,0,0,0|0,50,0,-50|-24,-40,-24,40|0,66,50,0;SUNNY & SAUCER;JUL 1 2026",
        "7;-;r|538|1026|-1|2051|66|8;0,0,0,0|0,0,0,-64|0,0,-24,30|0,0,30,40;CHEF BISCUIT;SEP 5 2026",
        "8;b|514|-1|1536|2048|55|0;r|512|-1|-1|2049|3|13;0,0,0,0|0,62,0,0|30,30,0,0|-22,0,54,0;TWO MINUTES EACH;NOV 11 2025",
        "9;r|539|-1|-1|2050|14|11;b|537|1024|-1|2054|14|11;0,0,0,0|-10,45,-10,-45|0,70,0,-70|30,55,30,-55;LINE MATES FOR LIFE;FEB 14 2026",
        "0;r|512|1029|1536|2048|30|9;-;0,0,0,0|-24,0,0,0|0,-60,0,0|46,0,0,0;HE SHOOTS HE SCORES;APR 19 2026",
        "3;b|537|1024|1539|2052|11|3;r|538|1025|1538|2053|10|6;0,0,0,0|0,-55,0,55|0,64,0,-64|40,0,-10,0;BISCUIT & BASKET;DEC 24 2025",
    };

    static Player At(int seat) => (Player)Ty("CinemaPlay").GetMethod("ServerPlayerAt", All).Invoke(null, new object[] { Seats + seat });
    static void Away(Player p) { if (p) Ty("CinemaPlay").GetMethod("ServerLeave", All).Invoke(null, new object[] { p }); }

    /// Out of a seat in the hall or from another place, and onto a stool
    static void Sit(Player bot, int seat)
    {
        var play = Ty("CinemaPlay"); if ((int)play.GetMethod("ServerPlaceOf", All).Invoke(null, new object[] { bot }) >= 0) Away(bot);
        var mode = Ty("CinemaGameMode"); var running = mode.GetProperty("Running", All).GetValue(null); var guest = ((IDictionary)mode.GetField("guests", All).GetValue(running))[bot];
        if ((int)guest.GetType().GetField("Seat", All).GetValue(guest) >= 0) mode.GetMethod("StandUp", All).Invoke(running, new object[] { bot });
        bot.PlayerBody.transform.position = bot.PlayerBody.Rigidbody.position = new Vector3(-16.9f, 4.8f, -12.35f); ((IDictionary)play.GetField("nextAsk", All).GetValue(null)).Clear();
        play.GetMethod("ServerTake", All).Invoke(null, new object[] { bot, Seats + seat });
    }

    static void Look(int seat, string down, string right)
    {
        var player = At(seat); if (!player) return;
        player.PlayerInput.LookInput.ServerValue = true; player.PlayerInput.LookAngleInput.ServerValue = new Vector2(I(down), I(right));
    }

    static void Wear(int seat, string what)
    {
        ((int[])Get("worn"))[seat] = I(what);
        Ty("Cinema").GetMethods(All).First(m => m.Name == "ServerTell" && m.GetParameters().Length == 1).Invoke(null, new object[] { "booth|wear|" + seat + "|" + what });
    }

    static void Style(Player bot, string[] s)
    {
        var state = bot.CustomizationState; int gear = I(s[1]), jersey = I(s[4]);
        state.HeadgearIDBlueAttacker = state.HeadgearIDRedAttacker = gear; state.MustacheID = I(s[2]); state.BeardID = I(s[3]); state.JerseyIDBlueAttacker = state.JerseyIDRedAttacker = jersey; state.FlagID = -1;
        var held = typeof(Player).GetField("customizationState", All).GetValue(bot); held.GetType().GetProperty("Value").SetValue(held, state);
        var mesh = bot.PlayerBody.PlayerMesh; mesh.SetJerseyID(jersey, s[0] == "r" ? PlayerTeam.Red : PlayerTeam.Blue); mesh.SetMustacheID(state.MustacheID); mesh.SetBeardID(state.BeardID);
        mesh.SetHeadgearID(gear, gear > 530 ? PlayerRole.None : PlayerRole.Attacker); mesh.SetFlagID(-1); mesh.SetNumber(s[5]);
    }

    /// a = numbers of the strips, 0,3,7; or empty for all of them
    public static IEnumerator Make(string a)
    {
        IEnumerable Wait(float s) { float t = Time.unscaledTime; while (Time.unscaledTime - t < s) yield return null; }
        Away(PlayerRegistry.GetPlayers().FirstOrDefault(p => p.IsLocalPlayer)); string said = "";
        foreach (int n in string.IsNullOrEmpty(a) ? Enumerable.Range(0, Plan.Length) : a.Split(',').Select(I))
        {
            var p = Plan[n].Split(';'); var bots = PlayerRegistry.GetPlayers().Where(b => b.IsBot && b.PlayerBody).ToArray(); if (bots.Length < 2) { yield return "two bots are needed"; yield break; }
            var who = new[] { p[1], p[2] }.Select(s => s == "-" ? null : s.Split('|')).ToArray();
            for (int seat = 0; seat < 2; seat++) { var there = At(seat); if (there && (who[seat] == null || there != bots[seat])) Away(there); }
            foreach (var _ in Wait(0.15f)) yield return null;
            for (int seat = 0; seat < 2; seat++) if (who[seat] != null) { if (!At(seat)) Sit(bots[seat], seat); Look(seat, "0", "0"); Style(bots[seat], who[seat]); }
            foreach (var _ in Wait(0.35f)) yield return null;
            // Sitting down dresses them once more
            for (int seat = 0; seat < 2; seat++) if (who[seat] != null) { Style(bots[seat], who[seat]); Wear(seat, who[seat][6]); }
            Set("scene", I(p[0])); Set("taken", 0); Set("number", n + 1); Do("Blank");
            foreach (var pose in p[3].Split('|'))
            {
                var d = pose.Split(','); Look(0, d[0], d[1]); Look(1, d[2], d[3]); foreach (var _ in Wait(0.8f)) yield return null;
                Do("Take");
            }
            // Other names under it than those of the bots, and another day
            var paper = Get("paper"); void Draw(string m, params object[] with) => paper.GetType().GetMethods().First(x => x.Name == m && x.GetParameters().Length == with.Length).Invoke(paper, with);
            Draw("Begin"); Draw("Plain", new Rect(0f, 2217f, 768f, 87f), Get("Paper"), 0f); Draw("Write", p[4], 384f, 2227f, 31f, Get("Ink"), 0.5f, 672f); Draw("Write", p[5], 384f, 2271f, 19f, Get("Ink"), 0.5f, 672f); Draw("End");
            yield return null; Save((RenderTexture)Ty("CinemaCanvas").GetField("Sheet").GetValue(paper), To + "strip-" + n + ".png"); said += n + " ";
            Set("taken", 0); Do("Blank");
        }
        yield return "made " + said;
    }

    static void Save(Texture strip, string file)
    {
        var small = RenderTexture.GetTemporary(256, 768, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(strip, small); var was = RenderTexture.active; RenderTexture.active = small;
        var t = new Texture2D(256, 768, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 256, 768), 0, 0); t.Apply(); RenderTexture.active = was; RenderTexture.ReleaseTemporary(small);
        File.WriteAllBytes(file, t.EncodeToPNG()); Object.Destroy(t);
    }
}
