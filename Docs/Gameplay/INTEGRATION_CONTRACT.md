# Santa's Christmas Rush: Gameplay Integration Contract

Owner: Devin A (gameplay & engineering). Consumers: Devin B (world, presentation, UI, audio).

**Rule:** presentation code only depends on the `SantaRush.Interfaces` assembly. Do not reference
`SantaRush.Core` or `SantaRush.Gameplay` types from presentation code, and do not build a second
timer, score, or delivery system. If you need something that isn't here, ask for it in
`Docs/COORDINATION.md` under *Interface requests*. Changes to this contract are logged in
*Changelog* below and in `Docs/COORDINATION.md`.

## 1. Assemblies and ownership

| Assembly | Folder | Owner | May reference |
|---|---|---|---|
| `SantaRush.Interfaces` | `Assets/Scripts/Interfaces/` | A | UnityEngine only |
| `SantaRush.Core` | `Assets/Scripts/Core/` | A | Interfaces. Plain C#, no MonoBehaviours, unit-testable |
| `SantaRush.Gameplay` | `Assets/Scripts/Gameplay/` | A | Interfaces, Core, Unity.InputSystem |
| `SantaRush.Presentation` | `Assets/Scripts/Presentation/` | B | Interfaces, Unity.InputSystem, UnityEngine.UI, Unity.TextMeshPro, URP |
| `SantaRush.Tests.Gameplay.*` | `Assets/Tests/Gameplay/` | A | Everything above |

Folder ownership:

| Path | Owner |
|---|---|
| `Assets/Scripts/{Core,Gameplay,Interfaces}`, `Assets/Tests/Gameplay`, `Docs/Gameplay` | A |
| `Assets/Prefabs/Gameplay/` (graybox Santa and house used by tests and the graybox scene) | A |
| `Assets/Scenes/Gameplay_Graybox.unity` | A |
| `Assets/Scripts/Presentation`, `Assets/{Art,Materials,Environment,UI,Audio}`, `Assets/Prefabs/` (except `Gameplay/`), `Docs/World` | B |
| `Assets/Scenes/Main.unity` (final playable scene) | B dresses it. A only adds or wires gameplay components, coordinated through `COORDINATION.md` |
| `ProjectSettings/`, `Packages/`, `Assets/Settings/`, `Tools/`, `.github/` | A. B requests changes in `COORDINATION.md` |
| `Docs/COORDINATION.md`, `README.md` | Shared. Pull before editing and edit only your own sections |

## 2. Public components (`SantaRush.Gameplay`)

| Component | Implements | Put it on |
|---|---|---|
| `GameManager` | `ISantaRushGame` | One empty `GameManager` object per scene |
| `PlayerController` | `IPlayerFlight`, `IBoostSource`, `IGiftCarrier` | Player (Santa + sleigh) root |
| `FlightInput` | — | Player root. Reads the `Flight` action map |
| `HouseDeliveryPoint` | `IDeliveryPoint` | Each house root |
| `DeliveryTrigger` | — | Trigger child of a house. Forwards trigger events to its `HouseDeliveryPoint` |

Plain C# types in `SantaRush.Core`: `GameSettings`, `GameSession` (state machine, timer, delivery
tracking), `FlightSettings`, `FlightModel`, `BoostModel`. Presentation must not use these.

## 3. Player prefab requirements

- Root object tagged `Player`, with `Rigidbody`, `PlayerController`, `FlightInput`, and one solid
  collider (`CapsuleCollider` or `BoxCollider`, roughly covering the sleigh).
- `PlayerController` sets the Rigidbody up itself: `useGravity = false`, interpolation on, rotation
  frozen (rotation is driven by code), continuous collision detection.
- Visual meshes (Santa, sleigh, reindeer) live in child objects and have **no colliders**, or only
  trigger colliders. B owns visual children and may animate them freely. Use `IPlayerFlight.BankAngle`
  and `NormalizedSpeed` to drive animation; don't move the root.
- Forward is +Z. The pivot sits at the sleigh's center.
- `FlightSettings` defaults:

  | Field | Default | Meaning |
  |---|---:|---|
  | `maxSpeed` | 20 | Forward speed in m/s |
  | `reverseMaxSpeed` | 8 | Reverse speed in m/s |
  | `acceleration` | 14 | Normal acceleration in m/s² |
  | `deceleration` | 10 | No-input deceleration in m/s² |
  | `brakeDeceleration` | 24 | Deceleration when braking against motion in m/s² |
  | `turnRate` | 90 | Yaw rate in degrees/s |
  | `maxBankAngle` | 30 | Visual bank limit in degrees |
  | `bankResponsiveness` | 6 | Exponential response rate in 1/s |
  | `verticalSpeed` | 9 | Target vertical speed in m/s |
  | `verticalAcceleration` | 18 | Vertical acceleration in m/s² |
  | `minAltitude` / `maxAltitude` | 6 / 60 | World-space altitude limits in m |
  | `boostSpeedMultiplier` | 1.75 | Forward speed multiplier while boosting |
  | `boostAcceleration` | 30 | Forward boost acceleration in m/s² |
  | `boostDuration` | 2.5 | Seconds to drain a full charge |
  | `boostRechargeTime` | 4 | Seconds to recharge empty to full |
  | `boostCooldown` | 1.5 | Delay before recharge after boost ends |

- Boost starts full. Holding Boost drains charge at `1 / boostDuration` while charge remains and
  cooldown is zero. Releasing or exhausting charge ends the boost and starts the cooldown; recharge
  begins after it at `1 / boostRechargeTime`. After a boost ends, release Shift and press again to
  re-boost.
- Graybox reference: `Assets/Prefabs/Gameplay/Santa_Graybox.prefab`.

## 4. House prefab requirements

- Root has `HouseDeliveryPoint`, with a **unique** `houseId` (for example `house_01` … `house_08`).
  `GameManager` logs an error for duplicate or empty IDs at start.
- Child `DeliveryZone`: `BoxCollider` with `isTrigger = true`, plus `DeliveryTrigger`.
- Child `DeliveryPoint` (an empty Transform at the chimney or roof center). Effects spawn here
  (`GiftDeliveredEvent.Position`).
- Building and roof colliders are solid and non-trigger. Santa can bump into them. There is no
  landing.
- Graybox reference: `Assets/Prefabs/Gameplay/House_Graybox.prefab`.

## 5. Delivery trigger requirements

- The trigger box sits **above** the roof. Its bottom is at least 1 m above the highest roof or
  chimney point. Default size is 6 × 4 × 6 m, centered over the roof.
- Delivery happens automatically when a collider belonging to the `IGiftCarrier` (Santa) enters the
  trigger. There's no button press.
- On entry, the checks run in this order. The first failing check raises
  `DeliveryRejected(reason)`:
  1. The game is `Playing`. Otherwise `GameNotRunning`. Not raised in MainMenu or ended states;
     only while `Paused`, which is effectively never because physics is paused.
  2. The house hasn't been delivered yet. Otherwise `AlreadyDelivered`, raised once per entry.
  3. Gifts remain. Otherwise `NoGiftsRemaining`.
  4. Success: the house is marked delivered, progress updates, and events fire (§6).
- An unregistered house raises `UnknownHouse`, which means a setup bug.

## 6. Events (`IGameEvents` via `SantaRushServices.Game`)

All events are raised on the main thread from `Update`/`FixedUpdate`. Payloads are immutable
structs from `SantaRush.Interfaces`.

| Event | Signature | When |
|---|---|---|
| Game started | `event Action GameStarted` | After a round starts or restarts (state is already `Playing`) |
| Game state changed | `event Action<GameStateChange> GameStateChanged` | Every transition (`Previous`, `Current`) |
| Timer updated | `event Action<TimerUpdate> TimerUpdated` | Every frame while `Playing`, plus once on start or reset |
| Delivery progress changed | `event Action<DeliveryProgress> DeliveryProgressChanged` | After each delivery, plus once on start or reset |
| Gift delivered | `event Action<GiftDeliveredEvent> GiftDelivered` | Successful delivery (`HouseId`, `Position`, `Progress`, `TimeRemaining`) |
| Delivery rejected | `event Action<DeliveryRejectedEvent> DeliveryRejected` | Rejected delivery attempt (`HouseId`, `Position`, `Reason`) |
| Game ended | `event Action<GameEndedEvent> GameEnded` | Exactly once per round (`Result` = `Won`/`Lost`, `Progress`, `TimeRemaining`, `ElapsedTime`) |
| Boost state changed | `event Action<BoostState> BoostStateChanged` on `IBoostSource` (`SantaRushServices.Player as IBoostSource`) | When boost starts or ends, cooldown finishes, or charge changes by 1% or more |

Event order guarantees:

- **Start or restart:** `GameStateChanged(→Playing)` → `TimerUpdated` → `DeliveryProgressChanged` → `GameStarted`.
- **Delivery:** `GiftDelivered` → `DeliveryProgressChanged`. If that delivery reaches the target:
  `GameStateChanged(Playing→Won)` → `GameEnded(Won)`. Both happen in the same frame as the
  delivery.
- **Time-out:** `TimerUpdated(0)` → `GameStateChanged(Playing→Lost)` → `GameEnded(Lost)`.
- **Pause:** `GameStateChanged(Playing→Paused)`. Resume: `GameStateChanged(Paused→Playing)`. No
  `GameStarted`.

`DeliveryProgress`: `Delivered`, `Required` (6), `TotalHouses` (8), `GiftsRemaining`, `Normalized`
(Delivered / Required, clamped 0..1).

## 7. Game manager API

```csharp
public interface ISantaRushGame : IGameEvents, IGameCommands { }

// IGameEvents: read-only state
GameState State { get; }               // MainMenu, Playing, Paused, Won, Lost
float TimeRemaining { get; }           // seconds, >= 0
float TimeLimit { get; }               // 90 by default
DeliveryProgress Progress { get; }

// IGameCommands: what UI buttons call
void StartGame();        // MainMenu → Playing. Ignored in other states.
void PauseGame();        // Playing → Paused (Time.timeScale = 0)
void ResumeGame();       // Paused → Playing (Time.timeScale = 1)
void TogglePause();
void RestartGame();      // From Playing, Paused, Won, or Lost: reset everything → Playing
void ReturnToMainMenu(); // From any state: reset everything → MainMenu
```

Reset clears all houses, delivery progress, gift supply, and the timer. It also moves the player to
its spawn pose, zeroes velocity, refills boost, and sets `Time.timeScale = 1`.

`GameSettings` defaults (on the `GameManager` inspector): `totalHouses = 8`,
`requiredDeliveries = 6`, `timeLimitSeconds = 90`, `giftsPerHouse = 1`. Gift supply is
`totalHouses × giftsPerHouse`. If the scene contains a different number of houses, the actual count
is used for `TotalHouses` and a warning is logged.

Built-in keyboard/gamepad commands, handled by `GameManager` through the `Flight` action map:
`Confirm` (Enter) starts from MainMenu, `Pause` (Esc) toggles pause, and `Restart` (R) restarts
from Paused, Won, or Lost. UI buttons should call the same commands.

## 8. UI integration API

Get services through `SantaRush.Interfaces.SantaRushServices`. Never use `FindObjectOfType<GameManager>`.

```csharp
using SantaRush.Interfaces;

void OnEnable()
{
    if (SantaRushServices.Game != null) Bind(SantaRushServices.Game);
    SantaRushServices.GameRegistered += Bind;           // handles any script execution order
}

void Bind(ISantaRushGame game)
{
    game.TimerUpdated += t => timerLabel.text = $"{Mathf.CeilToInt(t.TimeRemaining)}";
    game.DeliveryProgressChanged += p => giftsLabel.text = $"{p.Delivered}/{p.Required}";
    game.GameEnded += e => ShowEndScreen(e.Result == GameResult.Won);
    // Unsubscribe in OnDisable.
}

startButton.onClick.AddListener(() => SantaRushServices.Game.StartGame());
```

Also available: `SantaRushServices.Player` (`IPlayerFlight`: `Transform`, `Velocity`, `Speed`,
`NormalizedSpeed`, `Altitude`, `BankAngle`, `ControlsEnabled`; cast to `IBoostSource` for boost),
`SantaRushServices.DeliveryPoints` (`IDeliveryPoint`: `HouseId`, `IsDelivered`,
`DeliveryPosition`, `DeliveredStateChanged`), which you can use for minimap markers or rooftop
beacons. `PlayerRegistered`, `DeliveryPointRegistered`, and `DeliveryPointUnregistered` work the
same way as `GameRegistered`.

## 9. Scene requirements

A playable scene contains:

- Exactly one `GameManager`. It registers itself in `Awake` and unregisters in `OnDestroy`.
- Exactly one Player prefab instance (§3) at the desired spawn pose. The spawn pose is recorded in
  `Awake`.
- Houses (§4) with unique IDs. The default rules expect 8.
- A camera. The follow camera belongs to B (Presentation) and uses `SantaRushServices.Player.Transform`.
  The graybox scene has a temporary gameplay follow camera and event-driven debug HUD; B replaces
  both with presentation-owned equivalents.
- An `EventSystem` with `InputSystemUIInputModule` (B) if there is UI.
- The scene is listed in Build Settings. `Gameplay_Graybox.unity` is index 0 for the gameplay
  validation build.
- Physics: default layers. The player collider must not be a trigger. Delivery zones must be
  triggers.

## 10. Inspector references

| Component | Field | Value |
|---|---|---|
| `GameManager` | `settings` | `GameSettings` (defaults above) |
| `GameManager` | `player` | Scene Player `PlayerController`. Auto-found by tag `Player` if empty |
| `GameManager` | `inputActions` | `Assets/Settings/InputSystem_Actions.inputactions` |
| `GameManager` | `houses` | Optional explicit list. If empty, all `HouseDeliveryPoint`s in the scene |
| `GameManager` | `startInMainMenu` | `true` for `Main.unity`. `false` jumps straight to `Playing` (graybox, testing) |
| `PlayerController` | `flightSettings` | `FlightSettings` (speeds, accel, turn rate, bank, altitude limits, boost) |
| `FlightInput` | `inputActions` | Same `.inputactions` asset |
| `HouseDeliveryPoint` | `houseId` | Unique string |
| `HouseDeliveryPoint` | `deliveryTrigger` | The `DeliveryZone` child's `BoxCollider` |
| `HouseDeliveryPoint` | `deliveryPoint` | The `DeliveryPoint` child Transform |

Controls (`Flight` map): `Move` (WASD / left stick), `Vertical` (Space = up, Left Ctrl = down /
triggers), `Boost` (Left Shift / gamepad South), `Pause` (Esc / Start), `Confirm` (Enter / East),
`Restart` (R / Select).

`FlightInput.SetSimulatedInput(move, vertical, boost)` overrides device input for deterministic
tests; call `ClearSimulatedInput()` to return to the configured action asset or keyboard fallback.

## 11. Testing

- **In the Unity Editor (6000.3.30f1):** Window → General → Test Runner → run EditMode and PlayMode.
  Open `Assets/Scenes/Gameplay_Graybox.unity` and press Play to fly. WASD moves, Space/Ctrl change
  altitude, and Shift boosts. Fly through the boxes above the roofs.
- **Without a Unity license (CI and Linux):**
  ```bash
  Tools/CompileCheck/fetch_unity.sh                 # caches Unity 6.3 reference DLLs (no license)
  python3 Tools/CompileCheck/compile_check.py       # compiles every asmdef for the player and editor
  Tools/CompileCheck/run_tests.sh                   # runs EditMode NUnit tests offline
  python3 Tools/generate_meta.py --check            # every asset has a .meta file
  ```
  GitHub Actions runs the same steps (`.github/workflows/compile-check.yml`) on every push and PR.
  Tests that need the Unity runtime (physics, `[UnityTest]`) are PlayMode-only or tagged
  `[Category("RequiresUnity")]`. The offline runner skips them.

## Changelog

- v1 (bootstrap): initial contract.
- v1.1: document flight tuning and boost behavior, simulated input, and the temporary graybox debug
  camera/HUD.
