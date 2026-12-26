# Virtual City

A complete minigame for Unity: a mission map, two towns, driving, traffic, people, rooms to walk into, talks with voices, and 13 missions. Everything is in the folder `Assets/VirtualCity`. It needs no other plugin, only Unity 6, uGUI and TextMesh Pro. It was made and tested in Unity 6000.7.0f1.

- **Look at it:** open `VirtualCity/Demo/VirtualCity.unity` and press Play.
- **Change a mission:** menu **Virtual City > City Book**, then **Edit** beside a mission.
- **Put it into your game:** copy the folder and call `City.Open()`. The steps are below.

## 1. Put it into your game

1. Import `VirtualCity.unitypackage`, or copy the folder `Assets/VirtualCity` with its `.meta` files.
2. If your project has no TextMesh Pro yet: **Window > TextMeshPro > Import TMP Essential Resources**.
3. Open the city from any button:

```csharp
using VirtualCity;

City.Open();              // the mission map
City.Open(mission);       // straight into one mission, open or not
City.Close();
bool open = City.IsOpen;
```

4. Connect your own wallet, sound switches and save system. Copy `Demo/ExampleHost.cs` into your game, fill it in, and hand it over once at start-up:

```csharp
City.Host = new MyHost();
```

| In your host | What it is for | Without it |
|---|---|---|
| `Coins`, `AddCoins(amount, reason)` | Your wallet. `reason` names the mission. | An own purse in PlayerPrefs |
| `Load(key, otherwise)`, `Save(key, value)` | Progress, one whole number per mission: 0 or 1 to 3 stars | PlayerPrefs |
| `EffectsOn`, `VoiceOn` | Your sound settings. The city writes `VoiceOn` when the player presses the voice button. | On |
| `PlayButton()`, `PlayPopup()` | Your button sounds | Two own sounds |
| `Health`, `Reputation`, `Power` | The numbers above a talk | 100, stars, missions won |
| `SecondJack` | `true` shows the second version of the player's character | `false` |

5. Listen to what happens, for analytics, daily tasks or achievements:

```csharp
City.MissionStarted += mission => { };
City.MissionEnded += (mission, won, stars, coins) => { };   // also after every lost try; coins are paid already
City.Closed += () => { };                                   // show your own screen again
```

`TownView.MountMissions(parent)` makes a small ready-made button for a home screen, if you want one.

### What the city uses in your project

- **Layers 26 to 30**, by number: 26 moving cars, 27 people, 28 ground, 29 walls, 30 what the city camera draws. If your game uses these numbers, change the constants `Layer` in `TownWorld.cs`, `MovingCar` in `TownWorld.Traffic.cs` and `Ground, Solid, Pedestrian` in `TownWorld.Port.cs`. They have to collide with each other in **Project Settings > Physics**, which is Unity's default.
- **Physics:** the city has a physics scene of its own and moves it itself. Your game's physics is not touched.
- **Input:** the city itself is played by touch through the Event System. Keys work only with the old Input Manager and are for trying things out. If your scene has no Event System, the city makes one, but only with the old Input Manager.
- **Screen:** portrait. It keeps clear of notches.
- **Colour space:** Linear. Made with the Universal Render Pipeline. The shaders are plain ones without pipeline code, and the city was also played in a project with the Built-in Render Pipeline.
- **Cyan letters or shapes** for a moment when you play it in the Editor for the first time: Unity is still compiling the shaders. It is over after the first run and does not happen in a build. To avoid it, switch off **Project Settings > Editor > Asynchronous Shader Compilation**.
- **Skin weights:** with fewer than four bones per vertex, as in the lower quality levels, arms show through sleeves. So the city sets `QualitySettings.skinWeights` to four bones while it is open, and puts your value back when it closes.
- **Audio Listener:** the city uses the one in your scene.
- While the city covers the screen, switch your own cameras and heavy screens off. `DemoHome.cs` shows how.

## 2. Change missions

All missions are files in `VirtualCity/Missions`. **Virtual City > City Book** lists them per town, in the order in which they open.

- **Order:** drag a mission up or down.
- **Remove:** select it and press **-**. The file stays, so it can come back.
- **New:** press **+** and pick a type. You get a complete, playable mission to change.
- **Try:** **Play** starts exactly this mission, even if it is locked.

Progress belongs to the file, not to its place in the list. Renaming or moving a mission does not lose anybody's stars.

### Types of steps

A mission is a list of steps, and you can mix them freely.

| Step | What the player does | What you set |
|---|---|---|
| Talk to somebody | Goes into a building and talks | Building, talk, time limit |
| Take a car | Stops a car in the street and takes it | Which car, or any |
| Drive to a place | Stops inside a ring | Places, time limit, whether the load can break |
| Collect things | Picks things up, in any order | Places, time limit |
| Race through lights | Drives through lights, in order | Places, time limit |
| Deliver to addresses | Stops at each address, in order | Places, time limit, whether the load can break |
| Follow a car | Stays behind it, not too close | Which car, how many seconds |
| Taxi: pick up a guest | Stops beside somebody at the kerb | Who, where, what they say |
| Taxi: drive the guest | Brings them there while they talk | Where, time limit, talk, goodbye |
| Take photos on foot | Walks into rings and presses Photo | Places, time limit |

**Places** are set on the map at the bottom of the Inspector: double-click to add one, drag to move it, right-click to remove it. For driving steps the place jumps to the nearest street.

**Talks** are a list of lines. Each has a speaker, a text and, if you like, a recording. A line without a recording works too: it stays on the screen long enough to read. Set recordings to *Decompress On Load*, so that the mouth can follow the sound.

**Errors** are shown in red in the Inspector, for example a guest who is never picked up. **Virtual City > Check all missions** checks everything, and a build stops if a mission has an error.

### Add a new type of step

1. Add a name at the end of `StepKind` in `Scripts/Missions/Mission.cs`.
2. Say what starts it in `Begin` and what finishes it in `TickJob`, both in `Scripts/Screens/TownView.Missions.cs`.
3. Add its fields to `Body` in `Editor/MissionEditor.cs` and its rules to `Editor/MissionCheck.cs`.

### Rewards

Each mission has its reward. Playing it again pays the small **Replay Reward** of the City Book. Stars: three for winning at the first try, one less for each time the mission was lost on the way, at least one (`Win` in `TownView.Missions.cs`).

## 3. Change towns and people

- **Places and hosts** in the City Book: the name of each building, who stands inside, and what they say while the player explores. The letters on the walls are part of the 3D model and stay.
- **Two towns** have a map picture and a street plan. The streets are the same, and the second town is at night.
- **More missions than plots:** the map pictures have 7 and 6 drawn plots. Further missions get a round plot at a free spot, or where **Spot On Map** says.
- **People:** `Resources/VirtualCity/Cast/Role00` to `Role39` go by the order of `TownLedger.Names`. To replace somebody, put another prefab into the role. It needs the same skeleton, no scripts, and materials with the shader `VirtualCity/StoryLight`.
- **Animations:** idle and walk are in each role, the shared ones (run, talk, sit, get out of a car) in `Resources/VirtualCity/PortMotion`.

## 4. Where things are

| Folder | What is in it |
|---|---|
| `Missions` | The missions, their voices and loading pictures |
| `Resources/VirtualCity` | The City Book, maps, streets and cars (`.bytes`), sounds, shaders, people |
| `Characters` | Prefabs, meshes, materials, textures and animations of the people |
| `UI` | Panels, buttons, portraits, fonts |
| `Scripts/Host` | The connection to your game: `CityHost.cs` |
| `Scripts/Missions` | What a mission is, and the City Book |
| `Scripts/Screens` | Map, mission flow, talks, driving controls |
| `Scripts/World` | Streets, driving, traffic, camera, people, rooms |
| `Editor` | The Inspectors, templates and the checker |
| `Demo` | The demo scene and the example host. Not needed in your game. |

`Virtual City > Progress` in the menu wins or forgets missions while you test.

The font is Barlow Condensed, under the SIL Open Font License 1.1.
