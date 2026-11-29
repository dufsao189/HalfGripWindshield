# CLAUDE.md

Windshield (mod id `windshield`): a HalfGripTools source mod for Half Grip Demo. Breakable, windable glass on the player's car, and an API for other mods' throwables. The game compiles `Windshield/src/*.cs` at startup (C# 10, no DLL shipped). `Windshield/` is the folder players install.

- Compile check: `dotnet build tools/Check.csproj` (example: `tools/CheckExample.csproj`). Test: copy `Windshield/` into `BepInEx/HalfGripMods/`, read `Windshield:` lines in `BepInEx/LogOutput.log`.
- Public API: `WindshieldFramework.Api` (Throwing.cs), reached by clients through `shim/WindshieldShim.cs` by reflection (mods can't reference each other). Signatures: game/Unity/.NET types only. Changing one: bump `Api.Version` and the shim's `ApiVersion` together, and update the shim copies in `examples/SodaCan` and RCXD. Document API changes in docs/MODDING.md.
- Baked data (game meshes aren't readable): glass triangles in `BakedGlass.cs` (`tools/bake_glass.py`), door crank spots in `DoorCards.cs` (`tools/bake_doors.py`), both with UnityPy. Re-bake after a game update that changes car models.
- Cockpit (InteriorCamera) and world (fpvCamera) cameras render at different sizes: convert through viewport space, never pixels. The game lerps FOV with speed: never anchor to the screen.
- Wipers (Wipers.cs): the windshield pane draws its own live copy of GlassLook's texture (water film, droplets, wiped arcs), redrawn at 20 Hz. Weather from WeatherController.activeProfile (rain/snow = wet, headlightsActive = night). The game's rain has no strength, so `RainOnGlass` derives one (rain/snow, fog, car speed) for sweep speed and wetting rate. Arms ride `Pane.DepthAt` (the glass's curve grid). Off once the windshield is shattered.
- Mod bodies' glass (e.g. DaciaBody, a readable runtime mesh) can be double sided: `GlassMesh.Split` drops back-facing twins and `Pane` turns each triangle's normal outward before summing. The cockpit is always the model's stock interior, whose openings are cut for the stock glass: for live-read (mod) glass, `AddCockpitTwins` splits the baked stock glass named after the glass object (`GlassMesh.Stock`) and each pane gets a `Twin` drawn only while `CameraSwitch.isZoomIn`; the twin follows winding, shattering, the live material, and hit tests.
- Ammo loss (Ammo.cs): `AmmoLoss` watches the cockpit's `NAmmo` with a `ThrowWatcher` (`KnockBack = false`, `OnlyAfterRelease`, ignored while `busy`) when `RunState.Active` and `RunDifficulty.Hardcore` (config `Throwing / AmmoLoss`); out of a window it's `MagazineManager.Take`n and a 3D magazine tumbles on the road.
- The project was renamed from "Windshield Framework" to "Windshield" (repo HalfGripWindshield). Keep the C# namespace `WindshieldFramework`: shims find `WindshieldFramework.Api` by name.
- Pane material must be Sprites/Default: the game's glass shader (GMTK/Glass Shatter) ignores _BaseMap and renders our panes invisible.
- Config defaults: BepInEx keeps old values, so a changed default needs a migration in Mod.Load (see GlassOpacity 0.67 → 0.54).
- The game's CameraSwitch hides the glass in cockpit view; panes ignore that on purpose.
- User decisions: any shot breaks glass (windshield too); only the driver breaking their own glass costs HP (flat 5); rear window throws by toss and by mirror.
- Do nothing while `Net.InRoom`.
- `examples/SodaCan/mod.example.json` must not be named `mod.json`: the HalfGripMods installer would offer it as a mod (it scans 3 folders deep).
- Release: bump `Windshield/mod.json` version, push `main`, zip `Windshield/` as `Windshield-<ver>.zip` (folder at the top level, built with Python zipfile), `gh release create v<ver> --latest`. The installer downloads the latest release's tag, not `main`.
