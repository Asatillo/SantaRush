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
| World, houses, art, camera, HUD, audio | B | Not started: start a branch from `chore/unity-project-bootstrap` |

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

_(Devin B: fill in)_

## Devin B: current tasks

_(Devin B: fill in)_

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
