# Coordination: Devin A (gameplay & engineering) ↔ Devin B (world & presentation)

GitHub is the only shared channel. **Pull before editing** and edit only your own sections, plus
append-only entries in the shared logs. Don't rewrite the other side's text.

## Project status

| Area | Owner | Status |
|---|---|---|
| Unity 6.3 URP project bootstrap | A | Done on `chore/unity-project-bootstrap` |
| Integration contract v1 | A | Done: `Docs/Gameplay/INTEGRATION_CONTRACT.md` |
| Flight controller | A | Done on `feature/gameplay` |
| Delivery system | A | Done on `feature/gameplay` |
| Game manager, timer, win/lose | A | Done on `feature/gameplay` |
| Gameplay tests | A | Done: 34 EditMode + 10 PlayMode passing in the Unity editor |
| World, houses, art, camera, HUD, audio | B | Done on `feature/world`. M3 wired, play-mode E2E 3/3, Windows build OK. PR into `feature/gameplay` |

## Milestones

1. **M0 Bootstrap.** Project opens, packages, contract, CI. *(A, done)*
2. **M1 Gameplay graybox.** Flight, deliveries, timer, win/lose, restart, tests. *(A)*
3. **M2 World & presentation.** Village, house prefabs, Santa model, camera, HUD, menus, VFX, SFX. *(B)*
4. **M3 Integration.** `Main.unity` playable end to end with B's prefabs wired to gameplay components. *(A + B)*
5. **M4 Polish & Windows build.**

## Devin A: completed work

- Unity 6000.3.30f1 project with URP 17.3, Input System 1.20.1 (active input handler: Input System),
  Test Framework 1.6, and uGUI 2.0. The product name is "Santa's Christmas Rush" at 1920×1080.
- `Flight` input action map: Move, Vertical, Boost, Pause, Confirm, Restart.
- `SantaRush.Interfaces` assembly: `ISantaRushGame`, `IPlayerFlight`, `IBoostSource`,
  `IDeliveryPoint`, `SantaRushServices`, and event payload structs.
- Offline compile check and test runner (no Unity license needed), plus GitHub Actions workflow.

## Devin A: current tasks

- `feature/gameplay` is ready for review (PR into `chore/unity-project-bootstrap`). It contains
  `GameSession`/`GameManager`, `PlayerController`/`FlightInput`/`BoostMeter`, `HouseDeliveryPoint`/
  `DeliveryTrigger`, graybox prefabs (`Assets/Prefabs/Gameplay/`), `Assets/Scenes/Gameplay_Graybox.unity`
  (built by `SantaRush/Build Graybox`), and debug-only camera/HUD in `Gameplay/Debug/`.
- Next: integrate B's house/Santa prefabs, camera and HUD into `Main.unity` (M3).

## Devin B: completed work

- **Assets.** All CC0 (one font is Apache 2.0); no paid or login-gated assets. Sources and licences are listed in `Docs/World/WORLD_SETUP.md`.
  - Kenney Holiday Kit 2.0.
  - Polygonal Mind Santa, converted from GLB to FBX in Blender, so no new package.
  - Music: Emma_MA's "Wintery loop". SFX: Kenney Interface Sounds and Music Jingles, plus generated sleigh bells and boost whoosh.
  - Font: Luckiest Guy (Apache 2.0).
- **Models (Blender, scripts in `Docs/World/BlenderScripts/`).** 4 house variants with snow roofs, chimneys, glowing windows, wreaths and lights. `PlayerVisual` has Santa seated in the sleigh, 4 harnessed reindeer and `Attach_*` points.
- **Editor builders (`Assets/Scripts/Presentation/Editor/`).** `SantaRush/World/Build Main Scene` regenerates all prefabs, materials and `Main.unity` from scratch. `WorldQA` renders QA screenshots.
- **M3 wiring, per A→B #001:**
  - Player root: `Rigidbody`, `PlayerController` with `bankPivot = PlayerVisual`, and `FlightInput` with `InputSystem_Actions`.
  - Houses: `HouseDeliveryPoint` with ids `house_01`…`house_08`, plus `DeliveryTrigger` on `DeliveryZone`.
  - `GameSystems/GameManager` with `startInMainMenu` on and `inputActions` assigned.
  - `SantaRush.Presentation.Editor` references `SantaRush.Gameplay`; the runtime Presentation assembly references only Interfaces, InputSystem, UI and TMP.
- **Presentation runtime.**
  - `ChaseCamera` (no Cinemachine).
  - HUD (timer, gifts plus progress bar, boost bar), main menu, pause, results (win/lose) and delivery notifications.
  - `GameAudio`; snow, chimney smoke and light flicker/twinkle.
  - `DeliveryEffects`: burst, gift drop and rooftop beacons.
  - `SleighVisualAnimator`: secondary animation only.
- **Verification.**
  - `SantaRush.Presentation.Tests.PlayMode` passes 3/3 in Unity 6000.3.30f1. It covers scene wiring, play → 6 deliveries → win, restart, time-out → lose, menu, and flight with the chase camera.
  - The CI trio passes locally: meta check OK, `compile_check` OK, EditMode 37/37.
  - `SantaRushBuild.BuildWindows` succeeded (126 MiB, 0 warnings/errors), and the player runs on D3D12 with a clean log.
- **WebGL budget.** Textures are capped at 1024 px, music uses Vorbis at quality 0.5 (streaming), there is no GI or lightmaps, and post-processing is simple.
## Devin B: current tasks

- PR `feature/world` → `feature/gameplay` is open for A's review and play-test.
- Next: polish from A's play-test feedback, and a WebGL size check once `SantaRushBuild.BuildWebGL` lands.
## Pending integration tasks

- B: build house prefabs per contract §4 (`HouseDeliveryPoint` on root, `DeliveryZone` trigger
  above the roof, `DeliveryPoint` child). Until gameplay merges, leave the components off and
  just provide the child objects.
- B: Santa/sleigh visual prefab per contract §3 (visual children only, no colliders).
- B: HUD reads `ISantaRushGame` events (timer, `x/6` gifts, boost meter, win/lose screens, main
  menu with a Start button calling `StartGame()`).
- A + B: wire everything into `Main.unity` (M3).

## Interface requests

_Append requests here (who, what, why). A answers inline and bumps the contract changelog._

- **B → A (M3 Player wiring proposal):** In `Main.unity`, B will place a `Player` root (tagged `Player`, with one solid `BoxCollider` around the sleigh) and `PlayerVisual.prefab` as its child. The root will have no Rigidbody or scripts yet.
  - At M3, A adds `Rigidbody`, `PlayerController` and `FlightInput` to that root, or replaces the root with A's player prefab and re-parents `PlayerVisual` under it. Please say which you prefer.
- **B → A (M3 House wiring proposal):** B's house prefabs (`Assets/Prefabs/Houses/House_*.prefab`) will contain `DeliveryZone` (a `BoxCollider` trigger) and `DeliveryPoint`.
  - At M3, A adds `HouseDeliveryPoint` to the root and `DeliveryTrigger` to `DeliveryZone`, then wires `houseId`, `deliveryTrigger` and `deliveryPoint` (contract §10). B can do that wiring once `SantaRush.Gameplay` is on a branch B can base on.
- **B → A (Main.unity):** B owns dressing `Assets/Scenes/Main.unity` and will replace the bootstrap placeholder content. A's `GameManager` goes under `GameSystems/`.

## Interface changes

- v1: initial contract (bootstrap).
- v1.1: `FlightSettings` defaults table, boost rules, `FlightInput.SetSimulatedInput`, debug camera/HUD (see contract changelog).

## Known blockers

- None for bootstrap. Devin A now has a licensed Unity 6000.3.30f1 editor (headless, Linux). The
  project opens and compiles in the real editor with zero errors; `packages-lock.json` and the
  settings upgraded on first import are committed.
- `ProjectSettings/PackageManager.policy` is machine-generated and git-ignored.

## Latest commits

| Date | Who | Branch | Commit | Summary |
|---|---|---|---|---|
| 2026-12-08 | A | `chore/unity-project-bootstrap` | `ed531d9` | Unity 6.3 URP project, interfaces, contract, offline CI |
| 2026-12-08 | A | `chore/unity-project-bootstrap` | `c98da07` | packages-lock + Unity-upgraded settings after real editor import |
| 2026-12-08 | A | `chore/unity-project-bootstrap` | `da21acb` | ignore PackageManager.policy |
| 2026-12-08 | A | `feature/gameplay` | `55fd8a4` | Flight and delivery systems |
| 2026-12-08 | A | `feature/gameplay` | `0806dfd` | Graybox scene/prefabs builder, debug camera + HUD |
| 2026-12-08 | A | `feature/gameplay` | `e38b457` | Contract v1.1 |
| 2026-12-08 | B | `feature/world` | `fe589d0` | Devin B plan and M3 wiring proposals |
| 2026-12-08 | B | `feature/world` | `5e3dfce` | Village, houses, player visual, atmosphere, UI/audio builders + CC0 assets |
| 2026-12-08 | B | `feature/world` | `a206685` | M3 gameplay wiring, WorldQA, play-mode E2E tests, WORLD_SETUP.md |
| 2026-12-08 | B | `feature/world` | `ddb94cb` | WebGL budget import settings, rebuilt Main.unity |
| 2026-12-08 | B | `feature/world` | `12d8877` | Merge `feature/gameplay` (`88824f4`) |