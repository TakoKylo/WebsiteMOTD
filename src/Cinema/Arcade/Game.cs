using System;
using System.Collections.Generic;

namespace WebsiteMOTD.Arcade
{
    /// <summary>
    /// One of the games in the cabinets: its title, the playing itself, and how it ended.
    /// </summary>
    internal abstract class Game : Machine
    {
        public const int Width = 240, Height = 180;
        /// <summary>Parts of a dot, for what moves slowly.</summary>
        protected const int Part = 256;

        private const int OverSteps = 200, IntroSteps = 80;

        public enum Phase
        {
            /// <summary>The name of the game, the best scores, and "press space".</summary>
            Title,
            Play,
            Over,
        }

        public Phase Now { get; private set; } = Phase.Title;
        public int Score { get; protected set; }
        /// <summary>How many games have been played to the end.</summary>
        public int Finished { get; private set; }
        /// <summary>The best scores on this server, for the title.</summary>
        public IReadOnlyList<(string Name, int Score)> Best = Array.Empty<(string, int)>();

        protected int Steps;            // of this phase

        protected Game(int seed) : base(seed) { }

        protected override void Next()
        {
            Steps++;
            switch (Now)
            {
                case Phase.Title:
                    if (Pressed(Keys.Fire) && Steps > 12) Turn(Phase.Play);
                    break;
                case Phase.Play:
                    Play();
                    break;
                case Phase.Over:
                    if (Steps > OverSteps || Pressed(Keys.Fire) && Steps > 50) Turn(Phase.Title);
                    break;
            }
        }

        private void Turn(Phase to)
        {
            Now = to;
            Steps = 0;
            if (to != Phase.Play) return;
            Score = 0;
            Say("start");
            Begin();
        }

        protected void End()
        {
            Finished++;
            Say("over");
            Turn(Phase.Over);
        }

        protected abstract void Begin();
        protected abstract void Play();

        public void Draw(Canvas to)
        {
            switch (Now)
            {
                case Phase.Title:
                    DrawTitle(to);
                    break;
                default:
                    DrawPlay(to);
                    if (Now == Phase.Over) DrawOver(to);
                    break;
            }
        }

        protected abstract void DrawPlay(Canvas to);
        /// <summary>What the title stands in front of, and the title itself.</summary>
        protected abstract void DrawTitle(Canvas to);

        protected static readonly uint White = Canvas.Rgb(255, 255, 255), Black = Canvas.Rgb(0, 0, 0), Gold = Canvas.Rgb(255, 208, 64), Grey = Canvas.Rgb(150, 156, 172), Red = Canvas.Rgb(240, 48, 56);

        /// <summary>The best scores and what to press, in turns with what the game has to say about itself.</summary>
        protected void DrawBest(Canvas to, int y, uint color)
        {
            to.Centred("BEST ON THIS SERVER", y, color);
            for (int i = 0; i < 5; i++)
            {
                string name = i < Best.Count ? Best[i].Name : "---", score = i < Best.Count ? Best[i].Score.ToString() : "0";
                if (name.Length > 14) name = name.Substring(0, 14);
                uint one = i == 0 ? Gold : i < 3 ? White : Grey;
                to.Text((i + 1).ToString(), 46, y + 13 + i * 10, one);
                to.Text(name, 60, y + 13 + i * 10, one);
                to.Right(score, 194, y + 13 + i * 10, one);
            }
        }

        protected void DrawPress(Canvas to, int y)
        {
            if (Clock / 30 % 3 != 2) to.Centred("PRESS SPACE TO PLAY", y, White);
        }

        private void DrawOver(Canvas to)
        {
            to.Tint(0, 58, Width, 60, Black, 190);
            to.Fill(0, 58, Width, 1, Gold);
            to.Fill(0, 117, Width, 1, Gold);
            to.Centred("GAME OVER", 68, White, 2);
            to.Centred("SCORE " + Score, 90, Gold);
            bool best = Score > 0 && (Best.Count == 0 || Score >= Best[0].Score);
            if (best && Steps / 12 % 2 == 0) to.Centred("THE BEST EVER!", 103, Red);
            else if (!best) to.Centred(Best.Count > 0 ? "BEST " + Best[0].Score : "", 103, Grey);
        }

        /// <summary>"Ready" at the start, for as long as nothing moves yet.</summary>
        protected bool IsIntro => Steps < IntroSteps;
    }
}
