# Half Grip: Windshield

> [!IMPORTANT]
> **This mod is retired and no longer maintained.** For working windows in your car, use **[Slap Pack](https://github.com/htubdawg/HalfGripSlapPack)** by htubdawg (window cranks, wipers, mirror, turn signals). [RCXD](https://github.com/dufsao189/HalfGripRCXD) 0.5.0 and newer throws its RC car out of Slap Pack's windows. Don't install Windshield and Slap Pack together: both rework the car's glass and wipers.

<img src="Windshield/icon.png" width="96" align="right" alt="Windshield icon">

A mod for **Half Grip Demo** that turns your car's windows into real glass, and a framework other mods use to throw things out of them.

- **Six panes:** the windshield, the rear window, and the front and rear side windows on each side. Each one breaks on its own.
- **Glass you can see:** every pane has a faint tint, streaks of reflection and a little grime at the edges, on every body.
- **Shoot it out:** your own shots break any glass they pass through, the windshield included. Each window you break yourself costs your car **5 HP**. Glass broken by enemy fire costs nothing extra, because the bullet already hurt you.
- **Windshield wipers:** in rain or snow, water and droplets build up on the windshield until it's hard to see through. The wipers run by themselves when it's wet and sweep the glass clear (and take most of the grime off too). Like rain-sensing wipers they sweep faster the harder the rain hits the glass: faster driving, and storms (rain with fog). They stop once the windshield is shot out. Press **V** to switch them on or off.
- **Wind the front windows down, and back up:** each front door card has a crank below the window. Grab its black knob and turn it: one way winds the glass down into the door (two turns all the way), the other way winds it back up.
- **Hardcore: ammo out of the window is gone.** In a Hardcore run, a magazine you throw out of an open window (any way a throwable can go out) is lost on the track: it tumbles away down the road behind you and leaves your rack for good. Through closed glass, or anywhere else in the cockpit, magazines come back to the rack as usual. The `AmmoLoss` setting can make this apply to every run, or switch it off.

On its own the framework gives you breakable, windable windows. Mods built on it give you things to throw out of them, for example [RCXD](https://github.com/dufsao189/HalfGripRCXD), a possessed RC car.

## Install

You need [BepInEx 5](https://github.com/BepInEx/BepInEx) and [HalfGripTools](https://github.com/4l3x4nd3r0/HalfGripTools) 1.0.6 or newer in the game. The [HalfGripMods installer](https://github.com/4l3x4nd3r0/HalfGripMods) sets both up for you.

**With the HalfGripMods installer (Windows):** press **+ ADD** and paste

```
https://github.com/dufsao189/HalfGripWindshield
```

**By hand (Windows, Linux, Steam Deck):** download `Windshield-<version>.zip` from the **[Releases page](https://github.com/dufsao189/HalfGripWindshield/releases/latest)** and unzip it into `BepInEx/HalfGripMods/` in the game folder. You should end up with `BepInEx/HalfGripMods/Windshield/mod.json`. HalfGripTools compiles the mod the next time the game starts, so there's no DLL to download.

To update, replace the `Windshield` folder with the one from the newest zip. To remove the mod, delete the folder or switch it off in the game's mod manager. Mods that need the framework are switched off with it.

## Settings

All in `BepInEx/config/halfgrip.windshield.cfg`, created the first time the game starts with the mod.

| Setting | Default | |
|---|---|---|
| Glass / ShatterDamage | 5 | HP lost for each of your own windows you shoot out |
| Glass / GlassTexture | true | The framework's visible glass. Off: the game's own, nearly clear glass |
| Glass / GlassTint | 0.18 | How strong the tint is in the middle of a pane |
| Glass / GlassOpacity | 0.54 | How solid the whole glass is, grime and reflections included (0 is clear, 1 is solid). Dimmer reflections at night |
| Glass / PlayerShotsShatter | true | Your shots break the glass they pass through |
| Glass / EnemyShotsShatter | true | Enemy bullets break the glass they hit |
| Wipers / Mode | Auto | Auto: on by themselves in rain and snow, and the key switches them. Manual: only the key. Off: no wipers |
| Wipers / Key | V | Switches the wipers on and off |
| Wipers / WetOpacity | 0.5 | How solid the water on an unwiped windshield gets (0 to 1) |
| Wipers / WetFilmSeconds | 8 | Seconds of steady rain for wiped glass to be covered in water again (heavier rain is quicker) |
| Windows / CrankTurns | 2 | Turns of a crank to wind a window all the way down or up |
| Windows / ReverseCranks | false | Swap which way winds down and which winds up |
| Windows / OpenEnough | 0.75 | How far down a window must be before things fit through it |
| Throwing / TossSpeed | 8 | How fast a thrown item must leave the top of the screen to go out of the rear window |
| Throwing / MirrorMaxSpeed | 2.5 | Let go of an item on the rear-view mirror slower than this to drop it out of the rear window |
| Throwing / AmmoLoss | Hardcore | Magazines thrown out of an open window are lost on the track. `Hardcore`: only in Hardcore runs. `Always`: every run. `Off`: never |
| Debug / DumpInfo | true | Writes what the framework does to `BepInEx/LogOutput.log` |

## Good to know

- Only your own car's glass is real. Enemy cars are unchanged.
- It does nothing in Multiplayer rooms.
- The glass comes back at the start of every race.
- If your `.cfg` still has the old `GlassOpacity` default (0.67), it's moved to the new 0.54 for you. A value you set yourself is kept.
- It changes nothing in your save.

## For modders

Want to make something the driver throws out of a window? Read **[docs/MODDING.md](docs/MODDING.md)**. It takes three steps and one copied file, and comes with a complete example mod in [`examples/SodaCan`](examples/SodaCan).

## How it works

The car's glass is a single mesh. The framework cuts it into panes. Triangles facing sideways are side windows: on each side, triangles that touch form one window, and the front-most is the front door's. The rest are split into windshield and rear window by which half of the car they're in. Each pane gets its own mesh, and the car's mesh is hidden. The game hides its glass in the cockpit view, but the panes stay visible there, because they're the windows you look through.

The game's glass meshes can't be read while it runs, so their triangles are copied into [`BakedGlass.cs`](Windshield/src/BakedGlass.cs) from the game's files by [`tools/bake_glass.py`](tools/bake_glass.py). A glass mesh made at runtime, like a mod body's (the Dacia Body mod for example), is read live: it may be double sided or wound either way, and the wipers follow a curved windshield. From the cockpit, which is always the game's own interior, the framework draws the model's stock glass instead, so every window opening is filled; outside, the body's own glass is drawn.

The cranks are small 3D models on the door cards, in the round recess where the door texture prints a lever. [`DoorCards.cs`](Windshield/src/DoorCards.cs) holds those spots, baked by [`tools/bake_doors.py`](tools/bake_doors.py), and a patch of the door card's own material covers the printed lever. The hand grabs an invisible cockpit handle that follows the knob on screen every frame.

All the art and sounds are drawn and synthesised in code. The mod's icon is drawn by [`art/make_icon.py`](art/make_icon.py).

Compile-check without starting the game: `dotnet build tools/Check.csproj` (add `-p:GameDir=...` if the game isn't at the Linux Steam default).

## License

MIT, see [LICENSE](LICENSE).
