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
| World, houses, art, camera, HUD, audio | B | In progress on `feature/world` (merged `feature/gameplay`, wiring M3) |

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

- Asset research done. Everything is CC0, with no paid or login-gated assets. The full table is in `Docs/World/WORLD_SETUP.md`.
  - Kenney Holiday Kit v2: houses, snow roofs, chimneys, trees, lanterns, lights, presents, reindeer.
  - Polygonal Mind's Santa (poly.pizza), converted from GLB to FBX with Blender, so `Packages/` doesn't need glTFast.
  - Music: Emma_MA's "Wintery loop". SFX: Kenney's Interface Sounds and Music Jingles. Sleigh bells and the boost whoosh are generated procedurally.
- `feature/world` created from `chore/unity-project-bootstrap` (`1faf030`).
- `SantaRush.Presentation` asmdef references only Interfaces, InputSystem, UnityEngine.UI and TextMeshPro, with no URP assembly reference. That keeps it compatible with the offline compile check.
  - `SantaRush.Presentation.Editor` asmdef holds the world builders.

## Devin B: current tasks

- **House prefabs (contract §4):** 4 variants built from Kenney modules, 8 instances (`house_01` to `house_08`).
  - Each has a `DeliveryZone` child (a 6 × 4 × 6 m `BoxCollider` trigger whose bottom is at least 1 m above the chimney) and a `DeliveryPoint` child (an empty Transform above the chimney).
  - Until `feature/gameplay` merges, the `HouseDeliveryPoint` and `DeliveryTrigger` components are **left off**, as the contract asks.
- **Player visual (contract §3):** `Assets/Prefabs/Player/PlayerVisual.prefab`, a visual-only child containing Santa, Sleigh, 4 reindeer, a harness and `Attach_*` empties, with **no colliders**.
  - +Z is forward and the pivot is at the sleigh centre. Animation is driven by `IPlayerFlight.BankAngle` and `NormalizedSpeed`; it never moves the root.
- **Main.unity:** environment, lighting, snow, camera, UI and audio. Hierarchy: `Environment/`, `Player/`, `Camera`, `Lighting`, `Audio`, `GameSystems`, `UI/{MainMenu, GameplayHUD, ResultsScreen}`.
- **Camera:** `ChaseCamera` with no Cinemachine and no new package. It follows `SantaRushServices.Player.Transform`.
- **UI and audio:** they bind only through `SantaRushServices.Game` and `GameRegistered`, plus `Player` and `IBoostSource`. No timer, score or delivery logic is duplicated.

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
