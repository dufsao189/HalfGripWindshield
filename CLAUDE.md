# CLAUDE.md

Windshield Framework: a HalfGripTools source mod (id `windshield`) for Half Grip Demo. Breakable, windable player car glass, and an API for other mods' throwables. `Windshield/` is the folder players install into `BepInEx/HalfGripMods/`. GitHub repo name `HalfGripWindshieldFramework` (title "Half Grip Windshield Framework"); not published yet.

- Compile check: `dotnet build tools/Check.csproj`. Test: copy `Windshield/` into the game, read `BepInEx/LogOutput.log` (`Windshield:` lines).
- The public API is `WindshieldFramework.Api` (Throwing.cs). Client mods cannot compile against it (HalfGripTools references only game/BepInEx/HalfGripTools DLLs), so they use `shim/WindshieldShim.cs` by reflection. Keep every API signature to game/Unity/.NET types. Changing a signature: bump `Api.Version` and the shim's `ApiVersion` together, and update every client's copy (RCXD has one).
- Stock glass meshes are not readable: their triangles are baked in `BakedGlass.cs` by `tools/bake_glass.py` (UnityPy). Re-run after a game update that changes the car models.
- Pane split rule (`GlassMesh.Split`): |normal.x| > 0.6 is a side; touching triangles form a window; the front-most group per side is the front door's. Checked on both stock glass meshes: 6 panes each.
- Design decisions from the user: any shot breaks glass, the windshield included; only the driver breaking their own glass costs HP (flat 5), never anything else, so damage cannot stack. Rear window throws: both the over-the-shoulder toss and the mirror drop.
- Cranks: a 3D model (world layer) in the door card's printed-lever recess (baked in DoorCards.cs by tools/bake_doors.py, keyed by interior mesh Cube.009 vertex count: 384 InteriorCar1, 290 InteriorCar2), with a patch in the door's own material over the printed lever. The grabbable is an invisible interior handle re-placed and re-sized over it every LateUpdate (the game lerps both cameras' FOV with speed). Never anchor cockpit things to the screen.
- Panes use GlassLook's procedural texture (Sprites/Default, planar UVs per pane) unless GlassTexture is off; the game's glass material is nearly invisible.
- Do nothing while `Net.InRoom`.
- The cockpit (InteriorCamera) and world (fpvCamera) cameras render at different sizes: pass points between them in viewport space, never screen pixels.
- The game's CameraSwitch disables the glass renderers in the cockpit view; the panes ignore that and stay visible (user-tested 0.1.2: glass, cranks and winding all good).
