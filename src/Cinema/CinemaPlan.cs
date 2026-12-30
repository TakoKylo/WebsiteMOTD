using System;
using System.Collections.Generic;

namespace WebsiteMOTD
{
    /// <summary>
    /// The cinema's floor plan, in metres: x to the right, y up, z towards the screen. You start in the street at
    /// the low end of z, go in under the marquee, through the lobby, and down between the seats to the screen.
    ///
    /// Everything that has to agree is measured here once: what players bump into (<see cref="CinemaShell"/>, on
    /// the server), what they see (the model, made by tools\cinema, which compiles this same file), where they
    /// start and where they sit. So nothing in here may use Unity.
    ///
    /// The game sends positions with 25 m to the sides and 50 m along, so all of it lies where the rink was. The
    /// floor at the screen, the lowest, is where the ice was, and the street is high up.
    /// </summary>
    internal static class CinemaPlan
    {
        // ---- heights ----

        /// <summary>The pavement, the lobby, and the hall behind the last row.</summary>
        public const float Deck = 4.8f;
        public const float Road = Deck - 0.12f;
        public const float Front = 0f;
        public const float Stage = 0.8f;

        // ---- street ----

        public const float StreetBack = -47.2f, StreetSide = 21.5f;
        public const float Kerb = -41.6f;
        /// <summary>The front of the building, and the doors, which lie back under the marquee.</summary>
        public const float Facade = -34f, Doors = -30f;
        public const float RecessHalf = 9f;
        /// <summary>The marquee: how high its underside is, where its front is, and half its width there and at the building.</summary>
        public const float MarqueeUnder = Deck + 4.2f, MarqueeFront = -38.6f, MarqueeFrontHalf = 6.5f, MarqueeBackHalf = 9.7f;
        /// <summary>Each way in, left and right of the box office, is two pairs of doors with a post between.</summary>
        public const float WayInFrom = 2.2f, WayInTo = 8f, WayInPost = 5.1f, WayInPostHalf = 0.12f, WayInHeight = 3.1f;
        public const float BoxOfficeZ = -31.55f, BoxOfficeRadius = 1.35f;
        public const float CarpetHalf = 2.3f, RopeX = 2.85f, RopeFrom = -40.6f, RopeTo = -35.4f;

        public static readonly float[] PlanterX = { 9.75f, 12.75f };
        public const float PlanterZ = -34.62f, PlanterSize = 0.6f;
        public const float HydrantX = 16.4f, BinX = -10.6f, PaperBoxX = -15.175f;

        // ---- lobby ----

        public const float LobbyFrom = -29.8f, LobbyTo = -7f, LobbyHalf = 19.5f;
        public const float ColumnX = 9.6f, ColumnRadius = 0.62f;
        public static readonly float[] ColumnZ = { -26.2f, -20f, -13.8f };
        public const float SofaZ = -20f, SofaRadius = 1.75f;
        /// <summary>The carpet in the middle, with a disc of stone in it around the sofa, and tiles in front of the bar.</summary>
        public const float RugHalf = 8.75f, RugFrom = -27.3f, SofaDisc = 3.7f, TilesFrom = -15.6f, TilesHalf = 4.9f;

        // The snack bar: a counter around three sides, a gap to get behind it, and shelves along the wall.
        public const float BarHalf = 4.6f, BarFront = -12.8f, BarChamfer = 1.3f, BarDepth = 0.85f, BarHeight = 1.12f;
        public const float BarShelves = -8.1f, BarGapFrom = -9.7f, BarGapTo = -8.1f;

        // The games on the right. The arcade's machines stand along the wall and look at -x.
        public const int Cabinets = 8;
        public const float CabinetsFrom = -27.6f, CabinetStep = 0.9375f, CabinetHalf = 0.36f;
        public static float CabinetZ(int number) => CabinetsFrom + (number + 0.5f) * CabinetStep;
        /// <summary>Air hockey: the middle of the table, its long side along z, what the puck slides on (half its size, how high), half a goal.</summary>
        public const float HockeyX = 14.35f, HockeyZ = -21.15f, HockeyHalfX = 0.68f, HockeyHalfZ = 1.38f, HockeyTop = Deck + 0.8f, HockeyGoal = 0.19f;
        public const float PuckRadius = 0.042f, MalletRadius = 0.056f;
        /// <summary>The claw machine: its glass, what the toys lie on, and the hole they fall through (its middle, half its size).</summary>
        public const float ClawFront = LobbyHalf - 1.5f, ClawBack = LobbyHalf - 0.2f, ClawFrom = -19f, ClawTo = -17.6f, ClawFloor = Deck + 0.8f, ClawGlass = 0.98f;
        public const float ClawHoleX = ClawFront + 0.24f, ClawHoleZ = ClawTo - 0.24f, ClawHoleHalf = 0.17f;

        // And on the left. Foosball: the middle of the table, its long side along z, half the pitch, how high that lies, half a
        // goal. The rods run across it: how high over the pitch, and how long the men are from there down.
        public const float FoosX = -14.35f, FoosZ = -21.15f, FoosHalfLong = 0.75f, FoosHalfWide = 0.43f, FoosTop = Deck + 0.78f, FoosGoal = 0.13f;
        public const float FoosBall = 0.022f, FoosRodUp = 0.108f, FoosLeg = 0.1f, FoosRim = 0.055f, FoosWall = 0.152f;
        /// <summary>Where one stands at it: from its middle, and how far apart two on a side are. And the bars with the beads that count, on both long rims.</summary>
        public const float FoosStand = 1.22f, FoosApart = 0.46f, FoosEnd = 0.11f, FoosBar = 0.25f, FoosBarUp = FoosWall + 0.024f, FoosBead = 0.0105f;
        /// <summary>The photo booth stands at the wall. Two can sit in it, side by side, and look at the glass, towards the hall: the middle of it, where they sit, and how far from the middle.</summary>
        public const float BoothFrom = -13.4f, BoothTo = -10.4f, BoothFront = -LobbyHalf + 2f, BoothHeight = 2.35f, BoothX = -LobbyHalf + 1f, BoothSeatZ = -12.7f, BoothApart = 0.43f;
        /// <summary>The glass: where it is, how high over the floor its middle, its size. And the way in, from where to where.</summary>
        public const float BoothGlassZ = -10.86f, BoothGlassUp = 1.42f, BoothGlassWide = 1.04f, BoothGlassHigh = 0.65f, BoothInFrom = BoothFrom + 0.2f, BoothInTo = -11.5f, BoothOut = BoothFront + 0.6f;
        /// <summary>The slot in its front where the strip comes out: along the wall, and how high.</summary>
        public const float BoothSlotZ = (BoothInTo + (BoothFrom + BoothTo) / 2f + 0.71f) / 2f, BoothSlotUp = 1.12f;
        /// <summary>Beside it, on the wall, hang the last photos: the middle of the first one, how far it is to the next one and to the row below, their size.</summary>
        public const int PhotosAcross = 6, PhotosDown = 2;
        public const float PhotoZ = -9.65f, PhotoUp = 2.55f, PhotoStep = 0.3f, PhotoDrop = 0.77f, PhotoWide = 0.23f, PhotoHigh = 0.69f;
        /// <summary>None of them hangs quite straight. In degrees, its top to the right.</summary>
        public static float PhotoTurn(int number) => ((number * 5 + 2) % 7 - 3) * 0.55f;
        /// <summary>The fortune teller, in the corner beside the entrance. Over the floor: the ledge with the button, the cloth inside, and how far up the glass goes.</summary>
        public const float TellerZ = -28.2f, TellerHalf = 0.58f, TellerFront = -LobbyHalf + 1.02f, TellerHeight = 2.62f, TellerLedge = 0.94f, TellerCloth = 0.985f, TellerGlass = 2.12f;
        /// <summary>The ball: how far behind the glass, how high, how big. Where a card comes out, to the right of the middle. And the eye on the roof.</summary>
        public const float TellerBallBack = 0.27f, TellerBallUp = 1.165f, TellerBall = 0.115f, TellerSlot = 0.3f, TellerSlotUp = 0.963f, TellerEyeUp = 2.725f, TellerEyeBack = 0.1f;
        /// <summary>What it tells is on a card, so wide and so high.</summary>
        public const float FortuneWide = 0.15f, FortuneHigh = 0.24f;
        /// <summary>And there are so many pictures for them.</summary>
        public const int Tarots = 8;

        // ---- the ways into the hall ----

        public const float AisleX = 7f, AisleHalf = 1.6f;
        public const float PassHalf = 2.1f, PassDoorHalf = 1.7f, PassDoorHeight = 3f, PassHeight = 3.7f;

        // ---- the way up to the balcony ----

        /// <summary>The balcony hangs over the last rows. Its own last row and the way behind it are this high up, its front row a little less.</summary>
        public const float BalconyEdge = 6.2f, BalconyUnder = Deck + 4.3f, BalconyRail = BalconyUnder + 1.7f;
        public const float Upstairs = BalconyUnder + 0.92f, BalconyFront = BalconyUnder + 0.42f;
        /// <summary>Where its two rows begin, and how close to the walls at its ends one gets.</summary>
        public const float BalconyBackZ = 1.4f, BalconyFrontZ = 3.72f, BalconyHalf = 19.1f;
        /// <summary>In its aisles steps go down to the front row.</summary>
        public const float BalconyStepsFrom = 2.95f, BalconyStepIn = 0.385f, BalconyStepsHalf = AisleHalf;

        /// <summary>
        /// The stairs are behind the lobby's back wall, on the left. The first flight goes ahead, to a landing at the
        /// wall of the hall, the second one to the right along that wall. Up there is a lounge, over the way into the
        /// hall and beside the stairs, with a window onto the lobby. From it one gets onto the balcony.
        /// </summary>
        public const int FirstSteps = 20, SecondSteps = 11;
        public const float StepIn = 0.335f, StepUp = (Upstairs - Deck) / (FirstSteps + SecondSteps);
        /// <summary>The first steps stand out into the lobby.</summary>
        public const float StairLeft = -16.24f, StairRight = -13.24f, StairFrom = -8.8f, StairMiddle = (StairLeft + StairRight) / 2f, StairSide = 0.26f;
        public const float LandingFrom = StairFrom + FirstSteps * StepIn, LandingY = Deck + FirstSteps * StepUp;
        public const float SecondFrom = -13.1f, SecondTo = SecondFrom + SecondSteps * StepIn;
        /// <summary>The walls around it all: left and right, towards the lobby and towards the hall. And the ceiling.</summary>
        public const float WellLeft = -16.3f, WellRight = -AisleX + PassHalf, WellFrom = LobbyTo + 0.4f, WellTo = -0.4f, WellTop = Deck + 8.3f;
        public const float StairDoorHeight = 3.9f;
        /// <summary>The window onto the lobby, and the door to the balcony.</summary>
        public const float WindowFrom = -8.6f, WindowTo = -5.4f, WindowSill = Upstairs + 0.86f, WindowTop = Upstairs + 2.55f;
        public const float BalconyDoorX = -AisleX, BalconyDoorHalf = 1.1f, BalconyDoorHeight = 2.55f;
        /// <summary>Between the lobby and the balcony, whoever is higher than this is upstairs.</summary>
        private const float Above = Deck + 4f;

        // ---- hall ----

        public const float Terraces = 4f, RowPitch = 2.4f, RowDrop = 0.4f;
        public const int Rows = 12;
        /// <summary>The ramps in the aisles are level with a row where one goes along it.</summary>
        public const float RampFrom = Terraces + 1.7f;
        public const float FrontRowEnd = Terraces + Rows * RowPitch;
        public const float SeatPitch = 1.04f, SeatIn = 0.74f, SeatBack = 1.3f, SeatCushion = 0.45f;
        public const int SeatsMiddle = 10;
        /// <summary>How much lower a player is who sits. They have no legs, and this puts them on the cushion.</summary>
        public const float SeatSink = 0.38f;
        public const float MiddleHalf = AisleX - AisleHalf, SideFrom = AisleX + AisleHalf;

        public const float StageFront = 41.6f, StageEnd = 45f;
        public const float StageStairX = 12f, StageStairHalf = 1.4f, StageStairRun = 2.2f;

        public const float ScreenZ = 46.2f, ScreenWidth = 25.6f, ScreenHeight = 14.4f, ScreenBottom = 2.2f;
        public const float ScreenMiddle = ScreenBottom + ScreenHeight / 2f;

        /// <summary>
        /// The hall is a row of arches one inside the other, smaller towards the screen: where each ends (it starts
        /// where the last one ended, the first at 0), half its width, its height, and how square its corners are.
        /// </summary>
        public readonly struct Arch
        {
            public readonly float From, To, Half, Top, Square;
            public Arch(float from, float to, float half, float top, float square) { From = from; To = to; Half = half; Top = top; Square = square; }
        }

        public static readonly Arch[] Arches =
        {
            new Arch(0f, 11.2f, 19.5f, 21.2f, 2.6f), new Arch(11.2f, 18.4f, 18.8f, 20.7f, 2.8f), new Arch(18.4f, 25.6f, 18f, 20.1f, 3.1f),
            new Arch(25.6f, 32.8f, 17.1f, 19.5f, 3.5f), new Arch(32.8f, 38f, 16.2f, 18.9f, 4.1f), new Arch(38f, 43f, 15.3f, 18.3f, 5f),
            new Arch(43f, 44.6f, 14.4f, 17.7f, 7f),
        };
        /// <summary>Up to here the walls are straight up.</summary>
        public const float ArchSpring = 7.4f;

        public const float ProjectorY = 14.3f, ProjectorZ = 0.7f;

        /// <summary>The balcony's rows count on from those below: first its front row.</summary>
        public const int BalconyRows = 2;
        public static bool IsBalcony(int row) => row >= Rows;
        public static float RowZ(int row) => row < Rows ? Terraces + row * RowPitch : row == Rows ? BalconyFrontZ : BalconyBackZ;
        public static float RowY(int row) => row < Rows ? Deck - row * RowDrop : row == Rows ? BalconyFront : Upstairs;
        /// <summary>The middle of the way along a row, between its cushions and the backs of the next one.</summary>
        public static float WalkwayZ(int row) => RowZ(row) + 1.75f;
        public static float RampY(float z) => Math.Max(Front, Math.Min(Deck, Deck - (z - RampFrom) * RowDrop / RowPitch));
        public static float RampTo => RampFrom + Deck / RowDrop * RowPitch;

        /// <summary>The row whose seats one gets to from here, or -1 where there are none.</summary>
        public static int RowAt(float y, float z)
        {
            if (IsUpstairs(y, z)) return z < BalconyBackZ ? -1 : z < BalconyFrontZ ? Rows + 1 : Rows;
            return z < Terraces || z > FrontRowEnd + 1f ? -1 : Math.Min(Rows - 1, (int)((z - Terraces) / RowPitch));
        }

        /// <summary>On the balcony, or in the lounge over the way into the hall. The stairs have nothing under them that this could be mixed up with.</summary>
        public static bool IsUpstairs(float y, float z) => y > Above && z > LobbyTo && z < BalconyEdge + 0.4f;

        /// <summary>Behind the lobby's back wall: on the stairs, on their landing or in the lounge.</summary>
        public static bool IsStairwell(float x, float y, float z) => z >= LobbyTo && z < 0f && x < WellRight + 0.2f && (x < -AisleX - PassHalf || y > Above);

        public static Arch ArchAt(float z)
        {
            foreach (var arch in Arches) if (z < arch.To) return arch;
            return Arches[Arches.Length - 1];
        }

        /// <summary>Seats to one side of a row, from the aisle to the wall.</summary>
        public static int SeatsAside(int row) => IsBalcony(row) ? SeatsAside(0) : (int)((ArchAt(RowZ(row) + 0.1f).Half - 0.25f - SideFrom - 0.1f) / SeatPitch);

        /// <summary>The floor under a place in the building. For setting things down on it; players go by the colliders.</summary>
        public static float Floor(float x, float y, float z)
        {
            if (z >= 0f && IsUpstairs(y, z))
            {
                if (z >= BalconyFrontZ) return BalconyFront;
                if (z < BalconyStepsFrom || Math.Abs(Math.Abs(x) - AisleX) > BalconyStepsHalf) return Upstairs;
                return Upstairs - (Upstairs - BalconyFront) / 3f * (1 + (int)((z - BalconyStepsFrom) / BalconyStepIn));
            }
            return IsStairwell(x, y, z) || z >= StairFrom && z < LobbyTo && x > StairLeft && x < StairRight ? StairY(x, z) : Floor(x, z);
        }

        /// <summary>The stairs, their landing and the lounge.</summary>
        private static float StairY(float x, float z)
        {
            if (x < SecondFrom) return z < LandingFrom ? Deck + StepUp * (1 + (int)((z - StairFrom) / StepIn)) : LandingY;
            return z < LandingFrom || x >= SecondTo ? Upstairs : LandingY + StepUp * (1 + (int)((x - SecondFrom) / StepIn));
        }

        /// <summary>The same where there is nothing above or below: the stairs and the balcony are left out.</summary>
        private static float Floor(float x, float z)
        {
            if (z < Kerb) return Road;
            if (z < Terraces) return Deck;
            float ax = Math.Abs(x);
            if (Math.Abs(ax - AisleX) <= AisleHalf && z < RampTo) return RampY(z);
            if (z < FrontRowEnd) return RowY((int)((z - Terraces) / RowPitch));
            if (z >= StageFront) return Stage;
            if (Math.Abs(ax - StageStairX) <= StageStairHalf && z > StageFront - StageStairRun) return Stage * (z - StageFront + StageStairRun) / StageStairRun;
            return Front;
        }

        /// <summary>Whether there is carpet on the floor, and not stone or wood.</summary>
        public static bool IsSoft(float x, float y, float z)
        {
            float ax = Math.Abs(x), dz = z - SofaZ;
            if (z > StairFrom && z < LobbyTo && x > StairLeft && x < StairRight) return y > Deck + 0.05f;
            if (z < Facade + 0.7f) return ax < CarpetHalf;
            if (z < LobbyFrom + 0.1f || z > StageFront) return false;
            if (z > LobbyTo) return true;
            if (z < LobbyFrom + 1.8f) return ax > WayInFrom && ax < WayInTo;     // the mats at the doors
            return ax < RugHalf && z > RugFrom && x * x + dz * dz > SofaDisc * SofaDisc && !(z > TilesFrom && ax < TilesHalf);
        }

        /// <summary>How far a spectator's camera stays off the walls.</summary>
        public const float CameraOff = 0.35f;

        /// <summary>
        /// Whether a spectator's camera can be here: in one of the rooms or in a doorway. The modelling tool looks
        /// around from everywhere this allows, so that nobody finds the back of a wall.
        /// </summary>
        public static bool IsRoom(float px, float y, float z)
        {
            const float off = CameraOff;
            float x = Math.Abs(px);
            if (z < StreetBack + off || z > StageEnd - off || y < Floor(px, y, z) + off) return false;
            if (z < Facade - off)
            {
                // Not so high that one looks behind the fronts, and not into the marquee or what stands on it
                if (x > StreetSide - off || y > Deck + 9.5f) return false;
                float beside = MarqueeFrontHalf + Math.Max(0f, z - MarqueeFront) * (MarqueeBackHalf - MarqueeFrontHalf) / (Facade - MarqueeFront) + 0.45f + off;
                return y < MarqueeUnder - off || z < MarqueeFront - 0.3f - off || x > beside;
            }
            if (z < Doors - off)
            {
                float office = BoxOfficeRadius + off, dz = z - BoxOfficeZ;
                return x < RecessHalf - off && y < MarqueeUnder - off && x * x + dz * dz > office * office;
            }
            if (z < LobbyFrom + off) return x > WayInFrom + 0.15f && x < WayInTo - 0.15f && y < Deck + 2.3f;
            if (z < LobbyTo - off) return x < LobbyHalf - off && y < Deck + (x < ColumnX - 0.6f ? 8f : 4.3f);
            if (z < off)
            {
                if (y > Above && IsUpstairsRoom(px, y, z) || px < WellRight && IsStairsRoom(px, y, z)) return true;
                return Math.Abs(x - AisleX) < PassDoorHalf - 0.15f && y < Deck + PassDoorHeight - 0.2f;
            }
            // The balcony: over the backs of its seats and over its rail. And the projectionist's window above it
            if (z < BalconyEdge + off && y > BalconyUnder - off)
            {
                if (y <= Above || x > BalconyHalf - off || z > BalconyEdge - 0.16f - off && y < BalconyRail + off) return false;
                if (z > BalconyBackZ && Math.Abs(x - AisleX) > AisleHalf - off && y < RowY(RowAt(y, z)) + SeatBack + 0.1f) return false;
            }
            if (z < 0.4f + off && x < 3.4f + off && y > 12.6f - off && y < 16.1f + off) return false;
            var arch = ArchAt(z + off);
            float half = arch.Half - off;
            if (y <= ArchSpring) return x < half;
            float across = x / half, high = (y - ArchSpring) / (arch.Top - ArchSpring - off);
            return across * across + high * high < 1f;
        }

        /// <summary>The lounge, its window and the door to the balcony, for a camera.</summary>
        private static bool IsUpstairsRoom(float x, float y, float z)
        {
            const float off = CameraOff;
            if (z < WellFrom + off) return x > WindowFrom + 0.2f && x < WindowTo - 0.2f && y > WindowSill + 0.15f && y < WindowTop - 0.15f;
            if (z > WellTo - off) return Math.Abs(x - BalconyDoorX) < BalconyDoorHalf - 0.3f && y > Upstairs + off && y < Upstairs + BalconyDoorHeight - 0.25f;
            return x > SecondTo - 0.6f && x < WellRight - off && y > Upstairs + off && y < WellTop - off;
        }

        /// <summary>The flights of stairs with their landing, and the lounge beside them.</summary>
        private static bool IsStairsRoom(float x, float y, float z)
        {
            const float off = CameraOff;
            if (x > SecondTo || y > WellTop - off) return false;
            if (z < WellFrom + off) return x > StairLeft + off && x < StairRight - off && y > StairY(x, z) + off && y < Deck + StairDoorHeight - 0.2f;
            if (z > WellTo - off || x < WellLeft + off || y < StairY(x, z) + off) return false;
            // Not in the walls between the flights and the lounge, nor in the rails on top of them
            if (y > Upstairs + 1.02f + off) return true;
            return !(z < LandingFrom + off && Math.Abs(x - StairRight) < off + 0.14f) && !(x > StairRight && Math.Abs(z - LandingFrom) < off + 0.14f);
        }

        // ---- places ----

        public enum Room { Street, Lobby, Hall }

        /// <summary>Which room a place is in. The passages belong to the hall, and the stairs with the lounge to the lobby.</summary>
        public static Room RoomAt(float x, float y, float z) => z < Doors ? Room.Street : z < LobbyTo || IsStairwell(x, y, z) ? Room.Lobby : Room.Hall;

        public readonly struct Spot
        {
            public readonly float X, Y, Z;
            public Spot(float x, float y, float z) { X = x; Y = y; Z = z; }
        }

        /// <summary>Where players start: on the red carpet, in rows of four, looking at the entrance.</summary>
        public static Spot Start(int number)
        {
            int row = number / 4 % 3, column = number % 4;
            return new Spot((column - 1.5f) * 1.5f, Road, -43.4f - row * 1.3f);
        }
        public const int Starts = 12;

        public readonly struct Seat
        {
            public readonly int Row, Number;        // row 0 is the last one; numbers from the left, seen from the seats
            public readonly float X, Y, Z;          // on the floor, under the middle of the cushion
            public Seat(int row, int number, float x, float y, float z) { Row = row; Number = number; X = x; Y = y; Z = z; }
            /// <summary>A is the front row, and AA that of the balcony.</summary>
            public string Name => (IsBalcony(Row) ? new string((char)('A' + Row - Rows), 2) : ((char)('A' + Rows - 1 - Row)).ToString()) + (Number + 1);
        }

        private static Seat[] seats;

        /// <summary>Those on the balcony come last: a player with an older version of this mod doesn't know of them, and to them all others keep their numbers.</summary>
        public static Seat[] Seats
        {
            get
            {
                if (seats != null) return seats;
                var all = new List<Seat>();
                for (int row = 0; row < Rows + BalconyRows; row++)
                {
                    int aside = SeatsAside(row), number = 0;
                    float z = RowZ(row) + SeatIn, y = RowY(row);
                    for (int i = aside - 1; i >= 0; i--) all.Add(new Seat(row, number++, -(SideFrom + 0.1f + (i + 0.5f) * SeatPitch), y, z));
                    for (int i = 0; i < SeatsMiddle; i++) all.Add(new Seat(row, number++, (i + 0.5f - SeatsMiddle / 2f) * SeatPitch, y, z));
                    for (int i = 0; i < aside; i++) all.Add(new Seat(row, number++, SideFrom + 0.1f + (i + 0.5f) * SeatPitch, y, z));
                }
                return seats = all.ToArray();
            }
        }

        /// <summary>Whether a player who is here sits: on their feet nobody gets that low between the seats, see SeatSink.</summary>
        public static bool IsSeated(float x, float y, float z)
        {
            int row = RowAt(y + SeatSink, z);
            return row >= 0 && Math.Abs(z - RowZ(row) - SeatIn) < 0.25f && Math.Abs(Math.Abs(x) - AisleX) > AisleHalf && y < RowY(row) - 0.25f;
        }

        // ---- what players bump into ----

        public enum Kind
        {
            /// <summary>Carries players.</summary>
            Floor,
            /// <summary>The house itself, and what is set into the ground.</summary>
            Wall,
            /// <summary>What stands in it.</summary>
            Furniture,
            /// <summary>Nothing at all, only that nobody jumps up there.</summary>
            Unseen,
        }

        /// <summary>A box, turned around the vertical (Yaw), sloping down (Pitch) towards where it is turned to, in degrees. Or a round post.</summary>
        public readonly struct Solid
        {
            public readonly string Name;
            public readonly Kind Kind;
            public readonly float X, Y, Z, SizeX, SizeY, SizeZ, Yaw, Pitch;
            public readonly bool Round;
            public Solid(string name, Kind kind, float x, float y, float z, float sizeX, float sizeY, float sizeZ, float yaw = 0f, float pitch = 0f, bool round = false)
            { Name = name; Kind = kind; X = x; Y = y; Z = z; SizeX = sizeX; SizeY = sizeY; SizeZ = sizeZ; Yaw = yaw; Pitch = pitch; Round = round; }
        }

        /// <summary>How high walls go above their floor for a player: nobody jumps over that.</summary>
        private const float Tall = 12f;

        public static List<Solid> Solids()
        {
            var made = new List<Solid>();
            void Box(string name, Kind kind, float x0, float x1, float y0, float y1, float z0, float z1) =>
                made.Add(new Solid(name, kind, (x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f, x1 - x0, y1 - y0, z1 - z0));
            void Both(string name, Kind kind, float x0, float x1, float y0, float y1, float z0, float z1)
            {
                Box(name + " right", kind, x0, x1, y0, y1, z0, z1);
                Box(name + " left", kind, -x1, -x0, y0, y1, z0, z1);
            }
            // The top of a slope goes from height ya at za to yb at zb.
            void Slope(string name, float x0, float x1, float za, float ya, float zb, float yb)
            {
                const float thick = 0.6f;
                double angle = Math.Atan2(ya - yb, zb - za);
                float up = (float)Math.Cos(angle), forward = (float)Math.Sin(angle), length = (float)Math.Sqrt((zb - za) * (zb - za) + (yb - ya) * (yb - ya));
                made.Add(new Solid(name, Kind.Floor, (x0 + x1) / 2f, (ya + yb) / 2f - up * thick / 2f, (za + zb) / 2f - forward * thick / 2f, x1 - x0, thick, length, 0f, (float)(angle * 180.0 / Math.PI)));
            }
            // The same along x, from xa to xb.
            void SlopeAside(string name, float z0, float z1, float xa, float ya, float xb, float yb)
            {
                const float thick = 0.6f;
                double angle = Math.Atan2(ya - yb, xb - xa);
                float up = (float)Math.Cos(angle), forward = (float)Math.Sin(angle), length = (float)Math.Sqrt((xb - xa) * (xb - xa) + (yb - ya) * (yb - ya));
                made.Add(new Solid(name, Kind.Floor, (xa + xb) / 2f - forward * thick / 2f, (ya + yb) / 2f - up * thick / 2f, (z0 + z1) / 2f, z1 - z0, thick, length, 90f, (float)(angle * 180.0 / Math.PI)));
            }
            // A regular shape of eight sides is four boxes laid across each other.
            void Eight(string name, Kind kind, float x, float z, float across, float y0, float y1)
            {
                float side = across * 2f * 0.41421356f;
                for (int i = 0; i < 4; i++) made.Add(new Solid(name + " " + i, kind, x, (y0 + y1) / 2f, z, side, y1 - y0, across * 2f, i * 45f));
            }
            void Post(string name, float x, float z, float radius, float height) => made.Add(new Solid(name, Kind.Wall, x, Deck + height / 2f, z, radius * 2f, height, radius * 2f, 0f, 0f, true));

            const float low = Deck - 1f, high = Deck + Tall;

            // ---- floors ----
            Box("road", Kind.Floor, -25f, 25f, Road - 1f, Road, -50f, Kerb);
            Box("deck", Kind.Floor, -25f, 25f, low, Deck, Kerb, Terraces);
            for (int row = 0; row < Rows; row++)
            {
                float z = RowZ(row), y = RowY(row);
                Box("row " + row + " middle", Kind.Floor, -MiddleHalf, MiddleHalf, y - 1f, y, z, z + RowPitch);
                Both("row " + row, Kind.Floor, SideFrom, 21f, y - 1f, y, z, z + RowPitch);
            }
            foreach (int side in new[] { 1, -1 })
            {
                float x0 = side * AisleX - AisleHalf, x1 = side * AisleX + AisleHalf, x = side * StageStairX;
                Box("aisle top", Kind.Floor, x0, x1, low, Deck, Terraces, RampFrom);
                Slope("aisle", x0, x1, RampFrom, Deck, RampTo, Front);
                Slope("stage stairs", x - StageStairHalf, x + StageStairHalf, StageFront - StageStairRun, Front, StageFront, Stage);
            }
            Box("front", Kind.Floor, -21f, 21f, Front - 1f, Front, FrontRowEnd, 49f);
            Box("stage", Kind.Floor, -Arches[5].Half - 1f, Arches[5].Half + 1f, Front - 1f, Stage, StageFront, 49f);

            // ---- street ----
            Box("street back", Kind.Wall, -25f, 25f, low, high, StreetBack - 3f, StreetBack);
            Both("street end", Kind.Wall, StreetSide, StreetSide + 3f, low, high, -50f, Facade);
            Both("front", Kind.Wall, RecessHalf, 25f, low, high, Facade, LobbyFrom);
            Both("doors' side", Kind.Wall, WayInTo, RecessHalf, low, high, Doors - 0.2f, LobbyFrom);
            Both("doors' post", Kind.Wall, WayInPost - WayInPostHalf, WayInPost + WayInPostHalf, low, high, Doors - 0.2f, LobbyFrom);
            Box("doors' middle", Kind.Wall, -WayInFrom, WayInFrom, low, high, Doors - 0.2f, LobbyFrom);
            Eight("box office", Kind.Wall, 0f, BoxOfficeZ, BoxOfficeRadius, Deck, high);
            Both("ropes", Kind.Furniture, RopeX - 0.06f, RopeX + 0.06f, Deck, Deck + 1f, RopeFrom, RopeTo);
            foreach (int side in new[] { 1, -1 })
            {
                Post("street lamp", side * 13f, -40.6f, 0.17f, 5f);
                foreach (float x in PlanterX) Box("planter", Kind.Furniture, side * x - PlanterSize / 2f, side * x + PlanterSize / 2f, Deck, Deck + 1.6f, PlanterZ - PlanterSize / 2f, PlanterZ + PlanterSize / 2f);
            }
            Post("hydrant", HydrantX, -40.9f, 0.18f, 0.7f);
            Post("bin", BinX, -40.7f, 0.28f, 0.9f);
            Box("paper box", Kind.Furniture, PaperBoxX - 0.23f, PaperBoxX + 0.23f, Deck, Deck + 1.1f, -40.95f, -40.55f);

            // ---- lobby ----
            Both("lobby side", Kind.Wall, LobbyHalf, LobbyHalf + 3f, low, high, Doors, LobbyTo);
            foreach (float z in ColumnZ) foreach (int side in new[] { 1, -1 }) Post("column", side * ColumnX, z, ColumnRadius, 6f);
            Eight("sofa", Kind.Furniture, 0f, SofaZ, SofaRadius, Deck, Deck + 1.15f);
            BarSolids(Box, made);
            foreach (var thing in Furnishings) Box(thing.Name, Kind.Furniture, thing.X0, thing.X1, Deck, Deck + thing.Height, thing.Z0, thing.Z1);
            // Who stood on it would be in the way of those who play.
            Box("over the foosball", Kind.Unseen, FoosX - FoosHalfWide - FoosRim, FoosX + FoosHalfWide + FoosRim, Deck + 0.9f, Deck + 1.9f, FoosZ - FoosHalfLong - FoosEnd, FoosZ + FoosHalfLong + FoosEnd);

            // ---- passages: solid between them and beside them ----
            const float inner = AisleX - PassHalf, outer = AisleX + PassHalf;
            Box("between passages", Kind.Wall, -inner, inner, low, high, LobbyTo, 0f);
            Box("beside passages right", Kind.Wall, outer, 22f, low, high, LobbyTo, 0f);
            foreach (float z in new[] { LobbyTo, -0.4f })
            {
                Both("passage door inside", Kind.Wall, inner, AisleX - PassDoorHalf, low, high, z, z + 0.4f);
                Both("passage door outside", Kind.Wall, AisleX + PassDoorHalf, outer, low, high, z, z + 0.4f);
            }

            UpstairsSolids(Box, Slope, SlopeAside, low, high);

            // ---- hall ----
            foreach (var arch in Arches) Both("hall " + arch.From, Kind.Wall, arch.Half, arch.Half + 4f, -1f, Deck + Tall, arch.From, arch.To);
            Box("behind the curtain", Kind.Wall, -20f, 20f, -1f, Tall, StageEnd, StageEnd + 3f);
            Box("last row's rail", Kind.Furniture, -MiddleHalf, MiddleHalf, Deck, Deck + 1.35f, Terraces - 0.12f, Terraces + 0.06f);
            Both("last row's rail", Kind.Furniture, SideFrom, Arches[0].Half, Deck, Deck + 1.35f, Terraces - 0.12f, Terraces + 0.06f);
            for (int row = 0; row < Rows + BalconyRows; row++)
            {
                float z = RowZ(row), y = RowY(row), side = SideFrom + 0.1f + SeatsAside(row) * SeatPitch;
                Box("backs " + row, Kind.Furniture, -MiddleHalf + 0.1f, MiddleHalf - 0.1f, y, y + SeatBack, z + 0.1f, z + 0.42f);
                Both("backs " + row, Kind.Furniture, SideFrom + 0.1f, side, y, y + SeatBack, z + 0.1f, z + 0.42f);
                Box("cushions " + row, Kind.Furniture, -MiddleHalf + 0.1f, MiddleHalf - 0.1f, y, y + SeatCushion, z + 0.42f, z + 1.06f);
                Both("cushions " + row, Kind.Furniture, SideFrom + 0.1f, side, y, y + SeatCushion, z + 0.42f, z + 1.06f);
            }
            return made;
        }

        /// <summary>The stairs in the lobby's back wall, the lounge above and the balcony. Of the steps players only feel the slope.</summary>
        private static void UpstairsSolids(Action<string, Kind, float, float, float, float, float, float> box, Action<string, float, float, float, float, float, float> slope,
            Action<string, float, float, float, float, float, float> slopeAside, float low, float high)
        {
            const float outer = -AisleX - PassHalf, over = Above + 0.3f, half = StepIn / 2f;
            // The line through the middle of each tread, and so half a step ahead of the first riser
            slope("stairs", WellLeft, SecondFrom, StairFrom - half, Deck, LandingFrom - half, LandingY);
            box("landing", Kind.Floor, WellLeft, SecondFrom, LandingY - 0.6f, LandingY, LandingFrom - half, WellTo);
            slopeAside("stairs up", LandingFrom, WellTo, SecondFrom - half, LandingY, SecondTo - half, Upstairs);
            box("lounge", Kind.Floor, SecondTo - half, WellRight, over, Upstairs, WellFrom, 0f);
            box("lounge beside the stairs", Kind.Floor, SecondFrom, SecondTo - half, over, Upstairs, WellFrom, LandingFrom);
            foreach (float x in new[] { StairLeft - StairSide, StairRight }) box("stairs' side", Kind.Furniture, x, x + StairSide, Deck, Deck + 1.75f, StairFrom - 0.1f, LobbyTo);
            box("beside the stairs", Kind.Wall, -22f, WellLeft, low, high, LobbyTo, 0f);
            box("over the stairs' door", Kind.Wall, WellLeft, SecondFrom, Deck + StairDoorHeight, high, LobbyTo, WellFrom);
            box("under the lounge", Kind.Wall, StairRight, outer, low, Upstairs - 0.05f, LobbyTo, LandingFrom);
            box("beside passage left", Kind.Wall, SecondTo, outer, low, over, LandingFrom, 0f);
            box("lounge front", Kind.Wall, SecondFrom, WellRight, over, high, LobbyTo, WellFrom);
            box("hall behind the stairs", Kind.Wall, WellLeft, outer, low, high, WellTo, 0f);
            box("hall beside the balcony's door", Kind.Wall, outer, BalconyDoorX - BalconyDoorHalf, over, high, WellTo, 0f);
            box("hall beside the balcony's door 2", Kind.Wall, BalconyDoorX + BalconyDoorHalf, WellRight, over, high, WellTo, 0f);
            box("hall over passage right", Kind.Wall, -WellRight, -outer, over, high, WellTo, 0f);
            box("lounge rail", Kind.Furniture, SecondFrom - 0.14f, SecondFrom, Upstairs - 0.1f, Upstairs + 1.02f, WellFrom, LandingFrom);
            box("lounge rail 2", Kind.Furniture, SecondFrom - 0.14f, SecondTo, Upstairs - 0.1f, Upstairs + 1.02f, LandingFrom - 0.14f, LandingFrom);
            // What stands in the lounge
            box("lounge bench", Kind.Furniture, -12.55f, -9.85f, Upstairs, Upstairs + 0.45f, WellFrom, WellFrom + 0.8f);
            box("old projector", Kind.Furniture, -6.35f, WellRight, Upstairs, Upstairs + 1.5f, -4.45f, -2.75f);
            box("over the old projector", Kind.Unseen, -6.35f, WellRight, Upstairs + 1.4f, Upstairs + 2.3f, -4.45f, -2.75f);
            box("lounge palm", Kind.Furniture, WellRight - 0.75f, WellRight - 0.25f, Upstairs, Upstairs + 1.8f, WellTo - 0.75f, WellTo - 0.25f);

            // ---- the balcony ----
            const float down = BalconyStepsFrom - BalconyStepIn / 2f, landed = BalconyStepsFrom + 2.5f * BalconyStepIn, edge = BalconyEdge + 0.4f;
            box("balcony middle", Kind.Floor, -MiddleHalf, MiddleHalf, BalconyUnder, Upstairs, 0f, BalconyFrontZ);
            foreach (int side in new[] { 1, -1 })
            {
                float x0 = side * AisleX - AisleHalf, x1 = side * AisleX + AisleHalf, aside = side * (SideFrom + 21f) / 2f, wide = (21f - SideFrom) / 2f;
                box("balcony side", Kind.Floor, aside - wide, aside + wide, BalconyUnder, Upstairs, 0f, BalconyFrontZ);
                box("balcony aisle", Kind.Floor, x0, x1, BalconyUnder, Upstairs, 0f, down);
                slope("balcony steps", x0, x1, down, Upstairs, landed, BalconyFront);
                box("balcony end", Kind.Wall, side * (BalconyHalf + 0.5f) - 0.5f, side * (BalconyHalf + 0.5f) + 0.5f, BalconyUnder, high, 0f, edge);
            }
            box("balcony front", Kind.Floor, -21f, 21f, BalconyUnder - 0.3f, BalconyFront, BalconyFrontZ, edge);
            // Nobody jumps down from it
            box("balcony rail", Kind.Wall, -21f, 21f, BalconyUnder - 0.3f, high, BalconyEdge - 0.16f, edge);
        }

        /// <summary>The counter: along the front, with its corners cut off, and back along both sides. The gap is on the right.</summary>
        private static void BarSolids(Action<string, Kind, float, float, float, float, float, float> box, List<Solid> made)
        {
            const float top = Deck + BarHeight, flat = BarHalf - BarChamfer, back = BarFront + BarChamfer;
            box("bar front", Kind.Furniture, -flat, flat, Deck, top, BarFront, BarFront + BarDepth);
            box("bar left", Kind.Furniture, -BarHalf, -BarHalf + BarDepth, Deck, top, back, LobbyTo);
            box("bar right", Kind.Furniture, BarHalf - BarDepth, BarHalf, Deck, top, back, BarGapFrom);
            foreach (int side in new[] { 1, -1 })
            {
                // Half its depth in from the middle of the slanted edge
                float x = side * (flat + BarChamfer / 2f), z = BarFront + BarChamfer / 2f, inwards = BarDepth / 2f * 0.70710678f;
                made.Add(new Solid("bar corner", Kind.Furniture, x - side * inwards, Deck + BarHeight / 2f, z + inwards, BarChamfer * 1.41421356f + 0.3f, BarHeight, BarDepth, -side * 45f));
            }
            box("bar shelves", Kind.Wall, -BarHalf, BarHalf, Deck, Deck + 3f, BarShelves, LobbyTo);
        }

        /// <summary>Something that stands in the lobby, with its place on the floor.</summary>
        public readonly struct Thing
        {
            public readonly string Name;
            public readonly float X0, X1, Z0, Z1, Height;
            public Thing(string name, float x0, float x1, float z0, float z1, float height) { Name = name; X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; Height = height; }
        }

        public static readonly Thing[] Furnishings =
        {
            new Thing("arcade", LobbyHalf - 1.15f, LobbyHalf, CabinetsFrom, CabinetsFrom + Cabinets * CabinetStep, 1.95f),
            new Thing("claw machine", ClawFront, ClawBack, ClawFrom, ClawTo, 2.05f),
            new Thing("air hockey", HockeyX - HockeyHalfX - 0.07f, HockeyX + HockeyHalfX + 0.07f, HockeyZ - HockeyHalfZ - 0.07f, HockeyZ + HockeyHalfZ + 0.07f, 0.95f),
            new Thing("foosball", FoosX - FoosHalfWide - FoosRim, FoosX + FoosHalfWide + FoosRim, FoosZ - FoosHalfLong - FoosEnd, FoosZ + FoosHalfLong + FoosEnd, 0.98f),
            new Thing("photo booth", -LobbyHalf, BoothFront, BoothFrom, BoothTo, BoothHeight),
            new Thing("fortune teller", -LobbyHalf, TellerFront, TellerZ - TellerHalf, TellerZ + TellerHalf, TellerHeight),
            new Thing("bench left", -LobbyHalf + 0.15f, -LobbyHalf + 0.85f, -26.6f, -23.8f, 0.45f),
            new Thing("bench left 2", -LobbyHalf + 0.15f, -LobbyHalf + 0.85f, -20.4f, -17.6f, 0.45f),
            // The machine where you pick a film: the first thing you see when you come in
            new Thing("film machine", -0.64f, 0.64f, -24.6f, -23.85f, 2.1f),
            new Thing("palm front left", -11.6f, -11f, -29.3f, -28.7f, 2.2f), new Thing("palm front right", 11f, 11.6f, -29.3f, -28.7f, 2.2f),
            new Thing("palm back left", -10.9f, -10.3f, -8f, -7.4f, 2.2f), new Thing("palm back right", 10.3f, 10.9f, -8f, -7.4f, 2.2f),
        };
    }
}
