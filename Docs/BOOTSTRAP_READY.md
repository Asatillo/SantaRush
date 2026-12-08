# Bootstrap ready

The Unity project bootstrap is complete and pushed. Devin B can branch from it.

- **Branch:** `chore/unity-project-bootstrap` (PR into `main`). Start world/presentation work on a
  branch created from it, e.g. `feature/world`.
- **Unity version:** 6000.3.30f1 (Unity 6.3 LTS), revision `2fdaaa454674`. Use exactly this version.
- **Opening:** Unity Hub → Add → select the repository root (the folder containing `Assets/`,
  `Packages/`, `ProjectSettings/`). The first import resolves packages from `Packages/packages-lock.json`.
- **Packages:** Universal RP 17.3.0, Input System 1.20.1 (active input handler: Input System only),
  Test Framework 1.6.0, uGUI 2.0.0 (includes TextMeshPro), plus the default IDE packages and modules.
- **Input:** `Assets/Settings/InputSystem_Actions.inputactions`, action map `Flight`
  (Move, Vertical, Boost, Pause, Confirm, Restart).
- **Integration contract:** `Docs/Gameplay/INTEGRATION_CONTRACT.md` (v1). Coordination: `Docs/COORDINATION.md`.
- **Verification:** opened and compiled in the real Unity 6000.3.30f1 editor (batchmode) with no
  errors. The offline compile check and test runner run in GitHub Actions
  (`.github/workflows/compile-check.yml`; see README "Offline checks").

## Known issues

- The gameplay types in `SantaRush.Gameplay` are implemented on `feature/gameplay`, not on this
  branch. Bootstrap only contains the shared interfaces.
- CI does not run the real Unity editor (no license secret in GitHub); it uses the offline
  compile check against Unity 6.3 reference assemblies. PlayMode tests run in Devin A's editor.
- `ProjectSettings/PackageManager.policy` is generated per machine and ignored by git.
