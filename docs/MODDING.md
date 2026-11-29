# Making a throwable

A **throwable** is something the driver carries in the cockpit and throws out of a window: an RC car, a grenade, a soda can, a bag of nails. Windshield does the windows. Your mod says what the thing is and what happens once it's outside.

You need to know how to make a HalfGripTools source mod. If you've never made one, read HalfGripTools' [WRITING_MODS.md](https://github.com/4l3x4nd3r0/HalfGripTools) first.

## The quick version

1. Copy [`shim/WindshieldShim.cs`](../shim/WindshieldShim.cs) into your mod's `src/` folder, unchanged.
2. Add `"windshield"` to `requires` in your `mod.json`.
3. Make a cockpit object the hand can carry (a `FallingObject`), and register it:

```csharp
using WindshieldFramework.Shim;

Windshield.RegisterThrowable(myThing, "side,toss", 0f, (pane, at, velocity) =>
{
    Object.Destroy(myThing.gameObject);   // gone from the cockpit...
    SpawnOutside(at, velocity);           // ...and out on the road
});
```

That's it. The complete, commented example is [`examples/SodaCan`](../examples/SodaCan): a soda can on the dash that tumbles down the road when you throw it out.

## Step by step

### 1. Copy the shim

HalfGripTools compiles every mod on its own, against the game only, so your code can't name the framework's classes directly. `WindshieldShim.cs` finds the framework while the game runs and calls it for you. Copy it into your `src/` folder as it is, and leave it unchanged. When the framework's API changes, a new shim comes with it, and the old one says so in the log.

### 2. Require the framework

```json
{
  "id": "mythrowable",
  "name": "My Throwable",
  "requires": ["windshield"],
  ...
}
```

`requires` makes HalfGripTools load the framework first, and skip your mod if the framework is missing. The HalfGripMods installer also warns players who don't have the framework. Tell players in your README to add the framework's link (`https://github.com/dufsao189/HalfGripWindshield`) too.

### 3. Make the cockpit object

The cockpit is a flat plane in front of the interior camera. Anything the hand picks up is a `Grabbable`. Things that fall when you let go are a `FallingObject`, the class the game uses for magazines. Yours needs:

- **A parent in the cockpit.** It lives in its parent's local XY plane. The cockpit root is `car.interiorCamera.transform.parent.parent`. Or, if your mod is an item, use the module mount the game puts your `interiorPrefab` on, as RCXD does.
- **A sprite**, on the interior camera's layer (`interiorCamera.gameObject.layer`).
- **A collider** for the hand: `InteriorSquareCollider` or `InteriorCircleCollider`, with `sortingLayer = 5`.
- **A rest pose.** `Grabbable` adopts its pose in `Awake`, so call `ResetRestPose(localPosition, rotation)` after positioning it. `Stick()` holds it in place until the hand pulls it free (`breakOffForce`).

See `Can.Create` in the example for all of it in about 40 lines.

### 4. Register it

```csharp
bool ok = Windshield.RegisterThrowable(item, routes, minSpeed, onThrown);
```

| Argument | |
|---|---|
| `item` | Your `FallingObject` |
| `routes` | The ways out it may take, comma separated: `"side"`, `"front"`, `"toss"`, `"mirror"`. `""` or `null` allows all of them |
| `minSpeed` | How fast it must be moving to go out of a side window or the windshield, in cockpit units a second. `0` means just letting go of it there is enough. Raise it to ask for a real flick |
| `onThrown` | `(string pane, Vector3 at, Vector3 velocity)`: the pane it went through, a world point just outside the car, and its world velocity (the car's own plus the throw) |

It returns `false` if the framework isn't there.

**The routes, and the skill each one asks for:**

| Route | Open when | The player has to |
|---|---|---|
| `side` | a side window is wound down far enough (`OpenEnough`) or shot out. The driver can wind it back up | carry it over the open window and let go (with at least `minSpeed`) |
| `front` | the windshield is shot out | carry it over the windshield opening and let go |
| `toss` | the rear window is shot out | fling it up off the top of the screen faster than `TossSpeed`: over the shoulder |
| `mirror` | the rear window is shot out | let go of it gently (slower than `MirrorMaxSpeed`) on the rear-view mirror, which shakes with the car |

Against closed glass the item knocks back into the cockpit with a thunk. Mix routes to set the difficulty: an item that only allows `mirror` asks for a steady hand, and one that allows `toss` only rewards a hard fling. Pick a `minSpeed` too.

### 5. Handle the throw

`onThrown` runs once. By then the framework has stopped watching the item, so:

- Remove or hide the cockpit object. The framework leaves it alone.
- Make whatever happens outside: spawn a 3D object at `at` and give it `velocity`.
- To throw another one, register the new (or the same) object again.

## The rest of the API

All on `Windshield` (namespace `WindshieldFramework.Shim`). Pane ids: `windshield`, `rear`, `front_left`, `front_right`, `rear_left`, `rear_right`.

| Call | |
|---|---|
| `Available` | The framework is installed and speaks this shim's version |
| `Ready` | In a race, with the player's glass split into panes. Spawn cockpit objects once this is true |
| `Panes()` | The pane ids this car has |
| `IsOpen(pane)` | Broken, or wound down at least `OpenEnough` |
| `IsShattered(pane)`, `GetOpen(pane)` | Broken; how far down a side window is (0 to 1) |
| `SetOpen(pane, amount)` | Winds a side window down or up (0 closed, 1 down). Does nothing to the windshield or rear window, which only open by breaking |
| `Shatter(pane, byPlayer)` | Breaks a pane. `byPlayer: true` charges the driver `ShatterDamage`. Pass `false` for anything that isn't the driver's own doing |
| `OutsidePoint(pane, clearance, out position, out outward)` | A world point just outside a pane, and the direction out of it |
| `UnregisterThrowable(item)` | Stops watching an item |
| `OnShattered((pane, byPlayer) => ...)` / `OffShattered` | A pane broke |
| `OnOpened(pane => ...)` / `OffOpened` | A side window was wound down far enough to throw through |
| `OnClosed(pane => ...)` / `OffClosed` | A side window was wound back up past that point (framework 0.2.0 and newer) |

## Tips

- **Test with `DumpInfo` on** (the default) and read `BepInEx/LogOutput.log`. The framework logs each throw (`'MyThing' out of the window (front_left, ...)`) and each knock-back with its reason (`front_right is closed`, `too fast for the mirror`).
- **Ammo is watched too.** In Hardcore runs (or always, with `AmmoLoss = Always`) the framework watches the game's magazines (`NAmmo`) and loses any that go out of a window. If your throwable is an `NAmmo`, register it yourself: an item you've registered is left to your `onThrown`.
- **Do nothing in Multiplayer** (`Net.InRoom`). The framework doesn't run there.
- **Moving between the cockpit and the world:** the cockpit camera and the world camera render at different sizes. Convert between them with viewport points (`WorldToViewportPoint` / `ViewportPointToRay`), never screen pixels.
- **Don't anchor things to the screen.** The game widens the view with speed, so anything placed at a fixed screen position drifts.
- A real, larger throwable to read: RCXD's [`Cockpit.cs`](https://github.com/dufsao189/HalfGripRCXD/blob/main/RCXD/src/Cockpit.cs) (a crate on a module mount, the toy, and the hand-off to the RC car outside).

## Trying the example

[`examples/SodaCan`](../examples/SodaCan) has its manifest as `mod.example.json`, so mod installers don't pick it up as a real mod. To try it, copy the `SodaCan` folder into `BepInEx/HalfGripMods/`, rename `mod.example.json` to `mod.json`, and start a race. It compiles against the game (`dotnet build tools/CheckExample.csproj`). It's written as a teaching example, so expect to tune its sizes and positions for your own mod.
