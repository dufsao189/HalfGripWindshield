# Half Grip Windshield Framework

A mod for **Half Grip Demo** that makes every window of your car real glass, and a framework other mods use to throw things out of the windows.

## For players

- **Six panes:** the windshield, the rear window, and front and rear side windows on each side. Each one breaks on its own.
- **Shoot them out.** Your own shots break the glass they pass through, the windshield included, and each window you break costs your car **5 HP**. Glass broken by anything else, such as enemy bullets, costs nothing extra: the bullet already hurt you.
- **Glass you can see.** Every pane is drawn with the framework's own glass: a faint tint, streaks of reflection and grime at the edges. Turn it off with `GlassTexture` for the game's own, nearly clear glass.
- **Wind the front windows down.** Each front door card has a crank in the round recess below the window. Grab it and circle the cursor around it (2 turns, either direction) and the glass slides down into the door.
- The panes are cut from the car's own glass, so they fit every body: the stock body, Scrap Body, Eagle Wing, Aero Tough and mods' bodies.

On its own the framework gives you breakable, windable windows. Mods built on it, like [RCXD](https://github.com/dufsao189/HalfGripRCXD), give you things to throw out of them.

### Install

You need [BepInEx 5](https://github.com/BepInEx/BepInEx) and [HalfGripTools](https://github.com/4l3x4nd3r0/HalfGripTools) 1.0.6 or newer. Copy the `Windshield` folder into `BepInEx/HalfGripMods/`, so you end up with `BepInEx/HalfGripMods/Windshield/mod.json`.

### Settings

`BepInEx/config/halfgrip.windshield.cfg`:

| Setting | Default | |
|---|---|---|
| Glass / ShatterDamage | 5 | HP lost for each of your own windows you shoot out |
| Glass / GlassTexture | true | The framework's visible glass on every pane |
| Glass / GlassTint | 0.18 | How strong its tint is in the middle of a pane |
| Glass / GlassOpacity | 0.67 | How solid the whole glass is, grime and reflections included (0 clear to 1) |
| Glass / PlayerShotsShatter | true | Your shots break the glass they pass through |
| Glass / EnemyShotsShatter | true | Enemy bullets break the glass they hit |
| Windows / CrankTurns | 2 | Turns to wind a window fully down |
| Windows / OpenEnough | 0.75 | How far down a window must be to throw through it |
| Throwing / TossSpeed | 8 | How fast a throwable must leave the top of the screen to go out of the rear window |
| Throwing / MirrorMaxSpeed | 2.5 | Let go on the rear-view mirror slower than this to drop it out of the rear window |

It does nothing in Multiplayer rooms.

## For modders: throwables

A throwable is any cockpit object the hand can carry, a game `FallingObject` (the class magazines use). Register it, and the framework tells you when it goes out of the car, where, and how fast. What happens outside is up to your mod.

### Routes out of the car

Each throwable picks the routes it accepts. Each route is its own physics task:

| Route | The task |
|---|---|
| `side` | Let go of it over an open side window, wound down or shot out. Closed glass knocks it back. |
| `front` | Let go of it over the windshield's opening once the windshield is broken. |
| `toss` | Fling it up off the top of the screen, faster than `TossSpeed`, and it sails over your shoulder and out of the open rear window. Too slow and it falls back; a closed rear window knocks it back. |
| `mirror` | Let go of it gently (slower than `MirrorMaxSpeed`) on the rear-view mirror, and it drops out of the rear window you see in it. The mirror shakes with the car. |

`minSpeed` adds a flick requirement to `side` and `front`: the object must be moving at least that fast (cockpit units a second) as it reaches the opening.

### Using it from your mod

HalfGripTools compiles each mod against the game only, so your mod can't name the framework's classes directly. Copy [`shim/WindshieldShim.cs`](shim/WindshieldShim.cs) into your mod's `src/` unchanged. It finds the framework at runtime. Then add `"windshield"` to `requires` in your `mod.json`, so the framework loads first:

```json
"requires": ["windshield"]
```

```csharp
using WindshieldFramework.Shim;

// When your cockpit object is made (a FallingObject subclass of yours):
Windshield.RegisterThrowable(myThing, "side,toss,mirror", 0f, (pane, at, velocity) =>
{
    // pane: "front_left", "rear", ...   at: world point just outside the car   velocity: car's velocity plus the throw
    Object.Destroy(myThing.gameObject);
    SpawnMyThingOutside(at, velocity);
});
```

The rest of the API:

| Call | |
|---|---|
| `Windshield.Available` | The framework is installed and speaks this shim's API version |
| `Windshield.Ready` | In a race, with the player's glass split into panes |
| `Windshield.Panes()` | The pane ids this car has: `windshield`, `rear`, `front_left`, `front_right`, `rear_left`, `rear_right` |
| `IsOpen(pane)`, `IsShattered(pane)`, `GetOpen(pane)` | A pane's state. Open means broken, or wound down at least `OpenEnough` |
| `SetOpen(pane, amount)` | Wind a side window (0 closed, 1 down) |
| `Shatter(pane, byPlayer)` | Break a pane. `byPlayer: true` charges the driver `ShatterDamage` |
| `OutsidePoint(pane, clearance, out position, out outward)` | A world point just outside a pane, and the direction out |
| `UnregisterThrowable(item)` | Stop watching an object |
| `OnShattered((pane, byPlayer) => ...)`, `OnOpened(pane => ...)` | Events, with `Off...` to unsubscribe |

A throw happens once: the watcher removes itself, so register the object again to throw it again. If the framework is missing, every call does nothing and `RegisterThrowable` returns false. A mod that wants to work without the framework can check `Windshield.Available`.

## How it works

The car's glass is a single mesh. The framework cuts it into panes: triangles facing sideways are side windows, and on each side, triangles that touch form one window, with the front-most being the front door's. The rest split into windshield and rear window by which half of the car they're in. Each pane gets its own mesh in the glass's own material, and the car's mesh is hidden (the game's `SetWindshield` show and hide still works).

The stock glass meshes are not readable at runtime, so their triangles are baked into [`BakedGlass.cs`](Windshield/src/BakedGlass.cs) from the game's files by [`tools/bake_glass.py`](tools/bake_glass.py) (needs UnityPy). A glass mesh built at runtime, like a mod's own body, is read live.

The cranks are small 3D models on the door cards, in the recess where the game's door texture prints a lever. That spot is baked into [`DoorCards.cs`](Windshield/src/DoorCards.cs) by [`tools/bake_doors.py`](tools/bake_doors.py), and a patch of the door card's own material covers the printed lever. The hand grabs an invisible cockpit handle that follows the crank on screen every frame and is sized to match it, because the game widens the view with speed.

Compile-check: `dotnet build tools/Check.csproj`.

## License

MIT, see [LICENSE](LICENSE).
