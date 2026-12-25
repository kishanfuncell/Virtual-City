# Virtual City

A complete city minigame for Unity: pick a mission on the map, walk into buildings, talk to people, take a car from the street and drive. Two towns, 13 missions, and every mission can be changed in the Inspector, without code.

[![Driving in Port Mercer, a taxi ride, and a night race in Neon Bay](Docs/gameplay.webp)](Docs/gameplay.mp4)

**[Watch the gameplay video with sound](Docs/gameplay.mp4)** (1 minute)

## Port Mercer, by day

| Mission map | Talks with voices | Driving from inside | Taxi rides |
|:---:|:---:|:---:|:---:|
| ![Mission map of Port Mercer](Docs/map-port-mercer.jpg) | ![Talking to Vik in his garage](Docs/talk.jpg) | ![Driving a van, seen from the driver's seat](Docs/inside-the-car.jpg) | ![A guest waits for the taxi at the cinema](Docs/taxi.jpg) |

## Neon Bay, by night

| Second town | Photos on foot | Night race | Stars and coins |
|:---:|:---:|:---:|:---:|
| ![Mission map of Neon Bay](Docs/map-neon-bay.jpg) | ![Walking into a photo ring at the diner](Docs/photo.jpg) | ![Racing through the lights](Docs/race.jpg) | ![Mission complete with three stars](Docs/result.jpg) |

## Start

1. Open this folder with Unity **6000.7.0f1**. The first time takes a while, because Unity builds its `Library` folder.
2. Open the scene `Assets/VirtualCity/Demo/VirtualCity.unity`.
3. Press Play. The Game view should be portrait, for example 1080 x 1920.

## Change the missions

Menu **Virtual City > City Book** lists all missions. Drag them into another order, press **+** for a new one, or **Edit** to change one: texts, voices, reward, time limit, and the places on the map.

![The City Book and a mission in the Inspector](Docs/mission-editor.jpg)

A mission is a list of steps, in any mix: talk to somebody, take a car, drive to a place, collect things, race through lights, deliver to addresses, follow a car, pick up and drive a taxi guest, take photos.

## Put it into your game

Copy the folder `Assets/VirtualCity` with its `.meta` files into your project, or make one file of it: right-click the folder in Unity > **Export Package**. Then open the city from any button:

```csharp
VirtualCity.City.Open();
```

Your own coins, sound settings and saved games are connected in one small class. The guide explains it step by step: **[Assets/VirtualCity/README.md](Assets/VirtualCity/README.md)**

## What is in this repository

| Folder | What it is |
|---|---|
| `Assets/VirtualCity` | The minigame. This is the only folder your game needs. |
| `Assets/Settings`, `Assets/TextMesh Pro` | Render pipeline and Unity's own TextMesh Pro files, for this project only |
| `Docs` | Pictures and the video of this page |
