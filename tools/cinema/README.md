# The cinema

What the three bundles in `assets/cinema` are made with: `palace.bundle` (the model and its light), `prints.bundle` (posters and big signs) and `pictures.bundle` (all other textures, and the sounds). The mod only loads those files, so none of this is needed to build the mod.

1. `builder` (C#, no game needed) writes to `out`:
   - **The model.** The street (`Street.cs`) with its shops (`Shops.cs`, `Diner.cs`), the lobby (`Lobby.cs`) with the snack bar (`Counter.cs`, `Bar.cs`), the arcade (`Games.cs`), the foosball table (`Foosball.cs`), the photo booth (`Booth.cs`) and the fortune teller (`Teller.cs`), the stairs, the lounge and the balcony (`Upstairs.cs`), and the hall (`Hall.cs`). What people carry, throw or play with is in `Snacks.cs` and `LooseThings.cs`, and what they put on in the photo booth in `Dressing.cs`.
   - **What is printed.** Posters (`Posters.cs`, `Posters2.cs`, `Posters3.cs`), signs (`Art.cs`), labels and other small prints (`Labels.cs`), the slides on the big screen (`Slides.cs`), and what the photo booth puts around people (`Backdrops.cs`).
   - **The textures** (`Textures.cs`).
   - **The light of all the lamps:** on the walls (`Baker.cs`), and in the air for whoever walks through it (`Air.cs`).
2. `sounds` (Node and ffmpeg) cuts the sounds out of recordings and writes them to `sounds/out`.
3. `unity` (Unity 6000.2.15f1, no packages) turns both into the bundles. The shaders are in `unity/Assets/Palace`.

`characters` has the pictures of the game's players and of the snacks that the posters and slides are painted with. They were taken in the game, see _New pictures of characters_ below.

Where things stand is measured in one place, [CinemaPlan.cs](../../src/Cinema/CinemaPlan.cs). The builder compiles the same file as the mod, which makes the walls and floors that players bump into from it. The heap of toys in the claw machine is worked out twice in the same way, by [Pile.cs](../../src/Cinema/Arcade/Pile.cs). After a change in either, both the bundles and the mod have to be made again.

## Before the first time

The materials and recordings are too big for the repo.

**Materials**, from [ambientCG](https://ambientcg.com) (free, CC0): `node get.mjs` downloads all of them into `sources`, 215 MB.

- 1K-JPG: Asphalt031, Carpet012, Fabric030, Fingerprints002, Granite002A, Marble014, Marble016, PaintedMetal004, Plaster001, Terrazzo018
- 2K-JPG: Bricks092, Concrete046, Leather037, SurfaceImperfections003, SurfaceImperfections013, Travertine009, Wood066

**Recordings**, from [Freesound](https://freesound.org), all given away by their authors ([CC0](https://creativecommons.org/publicdomain/zero/1.0/)): put the MP3 that each page plays into `sounds/sources`, as `<number>.mp3`.

| Number | Recording | By | In |
|---|---|---|---|
| [427841](https://freesound.org/s/427841/) | Ambience City Quiet Night Air Tone | leonelmail | the street |
| [330427](https://freesound.org/s/330427/) | Downtown LA, Little Tokyo, late night semi distant traffic | janbezouska | the street |
| [452398](https://freesound.org/s/452398/) | crowd int medium restaurant gallery museum theatre lobby active echo | kyles | the lobby's murmur |
| [583527](https://freesound.org/s/583527/) | Love in the Bar - Jazz Piano | szegvari | the lobby's music |
| [570349](https://freesound.org/s/570349/) | Late Jazz Piano Pure | szegvari | the lobby's music |
| [577844](https://freesound.org/s/577844/) | Summer night piano solo | szegvari | the lobby's music |
| [91262](https://freesound.org/s/91262/) | Popcorn Real | Kevinflo | popcorn machine |
| [454098](https://freesound.org/s/454098/) | neon tube fluorescent light hum cu2 | kyles | neon signs |
| [241886](https://freesound.org/s/241886/) | 8mm projector sound | videofueralle | projector |
| [715901](https://freesound.org/s/715901/) | Vorhang_Open_Close_Fast | Maestro_Himself | curtain |
| [125529](https://freesound.org/s/125529/) | glass-door | krissyeliot | entrance doors |
| [715899](https://freesound.org/s/715899/) | Saaltür_Handle_1 | Maestro_Himself | hall doors |
| [715898](https://freesound.org/s/715898/) | Saaltür_Close_1 | Maestro_Himself | hall doors |
| [709778](https://freesound.org/s/709778/) | siege_cinema_grinçant_seul | w_ortiz | seats |
| [234855](https://freesound.org/s/234855/) | Footsteps_Carpet | mlsulli | steps on carpet, seats |
| [205817](https://freesound.org/s/205817/) | footsteps pavement street | Yuval | steps in the street |
| [209578](https://freesound.org/s/209578/) | Cash Register Purchase | Zott820 | the till |
| [202531](https://freesound.org/s/202531/) | cash drawer and receipt | kalisemorrison | the till |
| [264169](https://freesound.org/s/264169/) | shake popcorn bag1 | Reitanna | popcorn being filled, tubs that land, clothes in the photo booth |
| [264168](https://freesound.org/s/264168/) | shake popcorn bag2 | Reitanna | popcorn being filled |
| [40953](https://freesound.org/s/40953/) | paper bag movement | hopflog | things handed over |
| [95741](https://freesound.org/s/95741/) | soda in ice | makemebad | drinks being poured |
| [721827](https://freesound.org/s/721827/) | Pouring Soda | zharvill | drinks being poured |
| [575722](https://freesound.org/s/575722/) | chewing popcorn | epicboi | eating popcorn |
| [663467](https://freesound.org/s/663467/) | Eating popcorn | ar21749 | eating popcorn |
| [843304](https://freesound.org/s/843304/) | Eating Sound Effects (Chomp, Bite, Chewing) | BorzSounds | other bites, food that lands |
| [344593](https://freesound.org/s/344593/) | Slurpping_Straw | kmyers1316 | drinking |
| [529295](https://freesound.org/s/529295/) | straw slurp | dreamstobecome | drinking |
| [445523](https://freesound.org/s/445523/) | milkshake | 180007 | drinking |
| [667132](https://freesound.org/s/667132/) | Drinking/swallowing | Nickisawsome74 | drinking |
| [468443](https://freesound.org/s/468443/) | Squeaky Toy #1 | Breviceps | soft toys |
| [468444](https://freesound.org/s/468444/) | Squeaky Toy #2 | Breviceps | soft toys |
| [419341](https://freesound.org/s/419341/) | Swoosh | WizardOZ | throwing |
| [523230](https://freesound.org/s/523230/) | Hard Swing 1 | magnuswaker | throwing |
| [346373](https://freesound.org/s/346373/) | Throwing / Whip Effect | denao270 | throwing |
| [150501](https://freesound.org/s/150501/) | Cup Drop | davdud101 | cups that land |
| [401773](https://freesound.org/s/401773/) | Plastic cup dropping | oztrum | cups that land |
| [272065](https://freesound.org/s/272065/) | Thrown Object | Bexhillcollege | tubs that land |
| [403500](https://freesound.org/s/403500/) | Water_Short_PourOnPorcelain | LamaMakesMusic | spilt drinks |
| [118604](https://freesound.org/s/118604/) | air hockey smack | krb21 | air hockey |
| [655943](https://freesound.org/s/655943/) | Air Hockey FX | Santi171 | air hockey |
| [877550](https://freesound.org/s/877550/) | AirHockey | jinkybat | air hockey |
| [369173](https://freesound.org/s/369173/) | Foosball sounds | kalindo | foosball |
| [531844](https://freesound.org/s/531844/) | Fooseball (Stereo Recording) | petebuchwald | foosball |
| [233290](https://freesound.org/s/233290/) | futbolin_coinandballs.wav | ToniTobe | foosball |
| [153281](https://freesound.org/s/153281/) | Table football scoreboard | gerardcatala | the beads that count the goals |
| [845095](https://freesound.org/s/845095/) | Call bell | tdogproductionz | the bell after a foosball match |
| [676387](https://freesound.org/s/676387/) | Polaroid Camera Shutter | StevenMyat_ | photo booth |
| [595044](https://freesound.org/s/595044/) | vintage camera flash bulb pops sound design.wav | adilbek_sounds | photo booth |
| [616967](https://freesound.org/s/616967/) | 210506 Polaroid camera click whirr.wav | TRP | photo booth |
| [19244](https://freesound.org/s/19244/) | cardDrop2.wav | deathpie | the strip that falls into the slot |
| [509111](https://freesound.org/s/509111/) | Old curtains being moved on metal curtain rail - three short movements | wlabarron | the photo booth's curtain |

The hum of the arcade, the air of the hall, popcorn falling on the floor, the photo booth's beeps and all of the fortune teller aren't recordings: `make.mjs` works them out. What the arcade games sound like is made while they are played, by [Chip.cs](../../src/Cinema/Arcade/Chip.cs).

## Making it

In Git Bash, with the .NET SDK, Node, ffmpeg and that version of Unity installed:

```bash
cd builder && dotnet run -c Release -- textures && dotnet run -c Release -- art && cd ..   # the first time, and after a change in Textures.cs or Art.cs
node sounds/make.mjs                                                                       # the same for the sounds
./go.sh 0.3                                                                                # model, rough light and quick bundles: 1 minute
./go.sh 2.25 build                                                                         # all of it at its best, for what goes out: 3 to 6 minutes
cp unity/Build/{palace,prints,pictures}.bundle ../../assets/cinema/
```

`FFMPEG` can name the ffmpeg to use when it isn't in the path. Unity takes a few minutes longer the first time.

## Looking at it

The builder can take pictures of its model without the game. The places are in `shots.txt`: name, eye, what it looks at, field of view, and a 1 behind it for a film on the screen.

```bash
cd builder
dotnet run -c Release -- bake 0.3 all front,film,hall      # into out/looks
dotnet run -c Release -- check                             # looks around from everywhere a player or spectator can be
dotnet run -c Release -- check open                        # the same without doors, curtain and whatever else moves
dotnet run -c Release -- check views ../shots.txt          # pictures into out/check: holes are green, what faces away is magenta
dotnet run -c Release -- count                             # which methods make how many triangles
dotnet run -c Release -- slides                            # the slides into out/sheets
dotnet run -c Release -- scenes                            # what the photo booth puts around people, with somebody in it
dotnet run -c Release -- things "wear 1" strip             # things that are loose, on their own, into out/sheets
dotnet run -c Release -- posters "foos side"               # a poster or any other print on its own, into out/posters
../posters.sh posters.png 3 640 overtime save-me           # some posters side by side; ../layers.sh does it with the pictures in characters
```

Run `check` after every change of the model. The game doesn't draw a surface from behind, so a panel that faces the wrong way is a hole, and `check` lists where it is and which line of the code made it. It also lists where two surfaces that look different lie in one plane: they flicker in the game, and a millimetre between them is enough. A few single rays through cracks, the backdrop at the ends of the street and the houses above the lobby's roof are always on the list.

## New pictures of characters

`studio` is the code that took the pictures in `characters`. It takes the characters out of the game's own prefabs, dresses, poses and lights them, and saves them cut out. Beside each picture is the camera it was taken with (`.cam`), so that what is painted around the characters stands on the same ice.

It runs inside the game: `Studio.cs` in a practice match, `Things.cs`, which photographs the snacks, in the cinema. `Strips.cs` has the photo booth itself make the strips that hang beside it from the start. It needs something that loads a DLL into the running game and calls a method in it, for example `Studio.Shoot("Overtime")`. That isn't part of this repo.

## Fonts

Permanent Marker (`Marker`) is under the Apache License 2.0. All the others are under the SIL Open Font License 1.1: Abril Fatface, Alfa Slab One (`Slab`), Bangers, Barlow Condensed (`BarlowBold`, `BarlowMedium`), Bebas Neue, Bungee Inline, Creepster, Federo, Graduate, Limelight, Lobster, Monoton, Pacifico, Poiret One, Press Start 2P, Righteous and Rye. Their licences are next to them in `fonts`.
