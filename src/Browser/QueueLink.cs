using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace WebsiteMOTD
{
    /// <summary>
    /// What a queued address leads to. The sites that people queue from have players for embedding, and those go on
    /// the stage (stage.html): no comments beside them, no question about cookies before them, and they say what they
    /// are doing. Where there is no stage each is a page of its own. Everything else is shown as the page it is.
    /// </summary>
    internal sealed class QueueLink
    {
        /// <summary>The page itself.</summary>
        public string Url { get; private set; }

        /// <summary>What to tell the stage, or null for a page that goes without it.</summary>
        public string Kind { get; private set; }
        public string Id { get; private set; }

        /// <summary>Where in the video it begins, in seconds: people queue links that begin in the middle.</summary>
        public double From { get; private set; }

        /// <summary>A stream that is on at this moment. Of YouTube's videos only the player knows.</summary>
        public bool Live { get; private set; }

        /// <summary>What it can be called without asking anybody, or null.</summary>
        public string Name { get; private set; }

        public bool IsYouTube => Kind == "youtube";

        private QueueLink() { }

        private static readonly Regex YouTubeId = new Regex(@"^[\w-]{11}$"), Channel = new Regex(@"^\w{2,25}$"), Digits = new Regex(@"^\d+$"), Slug = new Regex(@"^[\w-]+$"),
            Media = new Regex(@"\.(mp4|m4v|webm|ogv|mov|mkv|m3u8|mp3|m4a|ogg|wav)$", RegexOptions.IgnoreCase),
            Clock = new Regex(@"^(?:(\d+)h)?(?:(\d+)m)?(?:(\d+(?:\.\d+)?)s?)?$", RegexOptions.IgnoreCase);

        // What else is to be found where the channels are
        private static readonly string[] NoTwitchChannel = { "directory", "settings", "downloads", "subscriptions", "search", "videos", "store", "drops", "wallet", "inventory", "friends", "jobs", "turbo", "prime", "p", "u", "following" };
        private static readonly string[] NoKickChannel = { "browse", "categories", "category", "following", "search", "clips", "video", "videos", "dashboard", "settings", "subscriptions", "about", "help" };

        public static QueueLink Parse(string address)
        {
            string url = (address ?? "").Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url;
            var link = new QueueLink { Url = url };
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return link;
            string host = uri.Host.ToLowerInvariant();
            foreach (string prefix in new[] { "www.", "m.", "music." })
                if (host.StartsWith(prefix)) { host = host.Substring(prefix.Length); break; }
            string[] path = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            string first = path.Length > 0 ? path[0] : "", second = path.Length > 1 ? path[1] : "", third = path.Length > 2 ? path[2] : "";

            if (host == "youtu.be" || host == "youtube.com" || host == "youtube-nocookie.com")
            {
                string id = host == "youtu.be" ? first : first == "watch" ? Query(uri, "v") : first == "shorts" || first == "live" || first == "embed" || first == "v" ? second : "";
                if (!YouTubeId.IsMatch(id ?? "")) return link;
                link.Stage("youtube", id);
                link.From = Seconds(Query(uri, "t") ?? Query(uri, "start") ?? Fragment(uri));
                link.Url = "https://www.youtube.com/watch?v=" + id + (link.From > 0 ? "&t=" + (long)link.From + "s" : "");
            }
            else if (host == "clips.twitch.tv")
            {
                if (first == "embed") first = Query(uri, "clip") ?? "";
                if (Slug.IsMatch(first)) link.Clip(first);
            }
            else if (host == "twitch.tv" || host == "player.twitch.tv")
            {
                string video = first == "videos" ? second : second == "video" || second == "v" ? third : first == "" ? (Query(uri, "video") ?? "").TrimStart('v') : "";
                if (first == "") first = Query(uri, "channel") ?? "";
                if (Digits.IsMatch(video))
                {
                    link.Stage("twitch-video", video);
                    link.From = Seconds(Query(uri, "t") ?? Query(uri, "time"));
                }
                else if (second == "clip" && Slug.IsMatch(third)) link.Clip(third);
                else if (Channel.IsMatch(first) && !NoTwitchChannel.Contains(first.ToLowerInvariant()))
                {
                    link.Stage("twitch", first);
                    link.Live = true;
                    link.Name = first + " on Twitch";
                }
            }
            else if (host == "kick.com" || host == "player.kick.com")
            {
                if (path.Length != 1 || !Regex.IsMatch(first, @"^[\w-]+$") || NoKickChannel.Contains(first.ToLowerInvariant())) return link;
                link.Stage("frame", "https://player.kick.com/" + first + "?autoplay=true&muted=false");
                link.Live = true;
                link.Name = first + " on Kick";
            }
            else if (host == "open.spotify.com")
            {
                // Its own page plays nothing without an account, the one for embedding at least a part.
                if (Regex.IsMatch(first, "^(track|album|playlist|episode|show)$")) link.Url = "https://open.spotify.com/embed" + uri.AbsolutePath;
            }
            else if (Media.IsMatch(uri.AbsolutePath))
            {
                link.Name = Uri.UnescapeDataString(path.Last());
                // The stage is a safe page, and those may not show what comes over unsafe ways.
                if (uri.Scheme != "https") return link;
                link.From = Seconds(Fragment(uri));
                link.Stage("file", uri.GetLeftPart(UriPartial.Query));
            }
            return link;
        }

        /// <summary>Its address for a browser outside the game, so that the video begins where the others are.</summary>
        public string At(double seconds)
        {
            long at = (long)(From + Math.Max(0, seconds));
            if (at <= 0) return Url;
            switch (Kind)
            {
                case "youtube": return "https://www.youtube.com/watch?v=" + Id + "&t=" + at + "s";
                case "twitch-video": return "https://www.twitch.tv/videos/" + Id + "?t=" + Hours(at);
                case "file": return Id + "#t=" + at;
                default: return Url;
            }
        }

        /// <summary>
        /// The address of its player, for a page with nothing else on it. It starts without sound: page.js turns that
        /// on when it is as loud as the player wants it.
        /// </summary>
        public string Alone(double seconds)
        {
            // Somebody who comes later starts a little ahead of the others, who are there by the time it plays.
            long at = (long)(From + (seconds > 0 ? seconds + 2 : 0));
            switch (Kind)
            {
                case "youtube": return "https://www.youtube.com/embed/" + Id + "?autoplay=1&mute=1&controls=0&disablekb=1&fs=0&iv_load_policy=3&rel=0&playsinline=1" + (at > 0 ? "&start=" + at : "");
                case "twitch": return TwitchPlayer + "channel=" + Id;
                case "twitch-video": return TwitchPlayer + "video=" + Id + (at > 0 ? "&time=" + Hours(at) : "");
                case "file": return Id + (at > 0 ? "#t=" + at : "");
                default: return Id.Contains("muted=") ? Id.Replace("muted=false", "muted=true") : Id + "&muted=true";
            }
        }
        private const string TwitchPlayer = "https://player.twitch.tv/?parent=localhost&autoplay=true&muted=true&";
        private static string Hours(long seconds) => seconds / 3600 + "h" + seconds / 60 % 60 + "m" + seconds % 60 + "s";

        private void Stage(string kind, string id)
        {
            Kind = kind;
            Id = id;
        }

        private void Clip(string slug)
        {
            Stage("frame", "https://clips.twitch.tv/embed?clip=" + slug + "&parent=" + new Uri(Browser.Stage).Host + "&autoplay=true");
            Name = "A clip on Twitch";
        }

        private static string Query(Uri uri, string name)
        {
            foreach (string pair in uri.Query.TrimStart('?').Split('&'))
            {
                int equals = pair.IndexOf('=');
                if (equals > 0 && pair.Substring(0, equals) == name && equals < pair.Length - 1) return Uri.UnescapeDataString(pair.Substring(equals + 1));
            }
            return null;
        }

        /// <summary>The time in an address that ends with #t=90.</summary>
        private static string Fragment(Uri uri)
        {
            string fragment = uri.Fragment.TrimStart('#');
            return fragment.StartsWith("t=") ? fragment.Substring(2).Split(',', '&')[0] : null;
        }

        /// <summary>From "90", "90s", "1m30s" or "1h2m3s".</summary>
        private static double Seconds(string time)
        {
            var match = Clock.Match(time ?? "");
            if (!match.Success) return 0;
            double Part(int i) => match.Groups[i].Success && double.TryParse(match.Groups[i].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double part) ? part : 0;
            return Math.Min(Part(1) * 3600 + Part(2) * 60 + Part(3), 1e6);
        }
    }
}
