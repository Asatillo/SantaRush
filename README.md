# Santa's Christmas Rush

A small 3D Christmas arcade game. Fly Santa's reindeer sleigh over a snowy village and deliver gifts
by passing through the delivery zones above the rooftops. Hit the delivery target before the
countdown runs out. There's no landing; it's an arcade game, not a flight simulator.

- **Engine:** Unity **6000.3.30f1** (Unity 6.3 LTS), Universal Render Pipeline (URP 17.3)
- **Input:** Input System 1.20.1 (`Assets/Settings/InputSystem_Actions.inputactions`, `Flight` map)
- **Target:** Windows desktop (Standalone, x86_64)

## Opening the project

1. Install Unity Hub and editor **6000.3.30f1** with *Windows Build Support (Mono/IL2CPP)*.
2. Unity Hub → *Add* → *Add project from disk* → select this repo's root folder.
3. The first import resolves packages from `Packages/manifest.json` and takes a few minutes.
4. Open `Assets/Scenes/Main.unity`, or `Assets/Scenes/Gameplay_Graybox.unity` for the gameplay
   test scene, and press Play.

## Building

Use **SantaRush → Build → Windows** or **SantaRush → Build → Linux** in the Editor. Both methods
build the enabled scenes in Editor Build Settings. Batch builds can be run with:

```bash
unity-editor -batchmode -nographics -projectPath . \
  -executeMethod SantaRush.Gameplay.Editor.SantaRushBuild.BuildWindows -quit
unity-editor -batchmode -nographics -projectPath . \
  -executeMethod SantaRush.Gameplay.Editor.SantaRushBuild.BuildLinux -quit
unity-editor -batchmode -nographics -projectPath . \
  -executeMethod SantaRush.Gameplay.Editor.SantaRushBuild.BuildWebGL -quit
```

Outputs default to `Builds/Windows/SantaRush.exe` and `Builds/Linux/SantaRush.x86_64`. Pass
`-buildOutput <path>` to override the output file. By default, builds use the enabled scenes in
Editor Build Settings. Pass `-buildScenes <scene path> [<scene path>...]` to select scenes
explicitly; comma-separated paths are also accepted. For a playable graybox build while `Main.unity`
is still a placeholder, run:

```bash
unity-editor -batchmode -nographics -projectPath . \
  -executeMethod SantaRush.Gameplay.Editor.SantaRushBuild.BuildWindows \
  -buildScenes Assets/Scenes/Gameplay_Graybox.unity \
  -buildOutput /out/build-win/SantaRush.exe -quit
```

The Windows build uses
`unityci/editor:ubuntu-6000.3.30f1-windows-mono-4`; the Linux build uses
`unityci/editor:ubuntu-6000.3.30f1-base-4`; the static-hosting WebGL build uses the base image
with the official WebGL module mounted at `/opt/unity/Editor/Data/PlaybackEngines/WebGLSupport`
and writes Gzip-compressed `.unityweb` assets to `Builds/WebGL`, using JavaScript decompression
fallback for hosts without `Content-Encoding` headers. For Arcade, keep the ZIP store-only; do not
deflate the already compressed player assets:

```bash
cd Builds/WebGL && zip -0 -X -qr ../SantaRush-WebGL.zip .
```

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Forward / backward | W / S | Left stick |
| Turn left / right | A / D | Left stick |
| Ascend / descend | Space / Left Ctrl | Right / left trigger |
| Boost | Left Shift | South (A) |
| Pause | Esc | Start |
| Start (menu) | Enter | East (B) |
| Restart | R | Select |

## Rules (defaults)

There are 8 houses, and you need 6 deliveries to win within 90 seconds. Each house takes one gift.
Flying through a house's rooftop zone delivers its gift automatically, and a house can't receive a
second gift. You win the moment the 6th gift lands, and you lose when the timer hits 0.

## Layout

```text
Assets/
  Scenes/        Main.unity (final), Gameplay_Graybox.unity (gameplay test)
  Scripts/
    Interfaces/  SantaRush.Interfaces: shared contract (events, state, DTOs)
    Core/        SantaRush.Core: plain C# rules (session, timer, flight math)
    Gameplay/    SantaRush.Gameplay: MonoBehaviours (GameManager, PlayerController, HouseDeliveryPoint)
    Presentation/ SantaRush.Presentation: camera, HUD, VFX, audio (consumes Interfaces only)
  Prefabs/ Art/ Materials/ Environment/ UI/ Audio/ Settings/
  Tests/         Gameplay EditMode + PlayMode tests
Docs/
  COORDINATION.md                 cross-team status (read this first)
  Gameplay/INTEGRATION_CONTRACT.md how presentation talks to gameplay
  World/                          world and presentation docs
Tools/           .meta generator, offline compile check and test runner
```

## Checks without a Unity license

These run on Linux, macOS, or CI. They need the .NET 8 SDK and Python 3.

```bash
Tools/CompileCheck/fetch_unity.sh             # one-time: caches Unity 6.3 reference assemblies
python3 Tools/CompileCheck/compile_check.py   # compiles all assemblies (player + editor)
Tools/CompileCheck/run_tests.sh               # EditMode tests
python3 Tools/generate_meta.py --check        # all assets have .meta files
```

The same checks run in GitHub Actions on every push and pull request.

## Version control

- Never commit to `main` directly. Use feature branches and pull requests.
- Always commit `.meta` files. Never commit `Library/`, `Temp/`, `Logs/`, `Builds/`, `UserSettings/`.
- Scenes and prefabs are text YAML. `.gitattributes` enables Unity's YAML merge driver
  (`git config merge.unityyamlmerge.driver '<UnityYAMLMerge> merge -p %O %B %A %A'`).
- If you author files outside the editor, run `python3 Tools/generate_meta.py` before committing.
