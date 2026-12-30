using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace WebsiteMOTD
{
    /// <summary>
    /// What queued addresses are called, for the panel beside the browser and the cinema's board. Some say it
    /// themselves, YouTube is asked. Every player's game does that on its own.
    /// </summary>
    internal static class QueueTitles
    {
        private const string Ask = "https://www.youtube.com/oembed?format=json&url=";
        private const int Most = 200;

        private static readonly Dictionary<string, string> known = new Dictionary<string, string>();    // null: asked, no answer yet

#pragma warning disable 0649
        [Serializable] private class Answer { public string title; }
#pragma warning restore 0649

        /// <summary>The name of what is at an address, or null while there is none.</summary>
        public static string Of(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            if (known.TryGetValue(url, out string title)) return title;
            if (known.Count >= Most) known.Clear();
            var link = QueueLink.Parse(url);
            known[url] = link.Name;
            // Not for those who want nothing to do with the web in the game
            if (link.IsYouTube && !Plugin.IsHeadless() && !MOTDUI.IsOptedOut) Fetch(url, link.Url);
            return link.Name;
        }

        /// <summary>A page has said how its video is called.</summary>
        public static void Learn(string url, string title)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrWhiteSpace(title) || known.TryGetValue(url, out string before) && before == title) return;
            known[url] = title;
            Plugin.QueueHasNews();
        }

        private static void Fetch(string url, string video)
        {
            var request = UnityWebRequest.Get(Ask + Uri.EscapeDataString(video));
            request.timeout = 10;
            request.SendWebRequest().completed += _ =>
            {
                try
                {
                    if (request.result != UnityWebRequest.Result.Success) return;
                    string title = JsonUtility.FromJson<Answer>(request.downloadHandler.text)?.title;
                    Learn(url, title);
                    if (!string.IsNullOrWhiteSpace(title)) ScreenPage.Titled(url, title);
                }
                catch (Exception e) { Plugin.Log("No title for " + video + ": " + e.Message); }
                finally { request.Dispose(); }
            };
        }
    }
}
