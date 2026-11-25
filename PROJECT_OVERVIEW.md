# Cranium Crashout — Project Overview

*Last updated: 2026-11-18, after the merges into `main` on that day (rotation rework, bug fixes, team VFX). Merge-conflict checks between branches were run in memory with `git merge-tree`.*

**Quick status**
- `main` contains: enemy AI, head throwing, sword combat with blocking, Valheim-style rotation, combat debug overlay, fire/blood/spark VFX, on-damage VFX, skeleton player models.
- **Open branches:** `UI_WORK` (**conflicts with main**, needs an update first), `feature/Head-Stun` (merges cleanly), `Development` (merges cleanly). Details in [section 4](#4-detailed-notes-per-branch).

---

## 1. Project summary

**Cranium Crashout** is a 3D third-person dungeon crawler. You play a skeleton knight whose head can be knocked off, thrown and picked up again. The playable content is the test level `Test_Level`; a first real level (`Level 1`) is on the `Development` branch.

| Item | Value |
|---|---|
| Unity version | **6000.6.5f1** (install exactly this version) |
| Render pipeline | URP 17.6.0 |
| Remote | `https://github.com/Nuraxonion/Cranium-Crashout` |
| Build scenes | `Test_Level` (index 0). `SampleScene` is listed but disabled. |
| Merge tooling | `.gitattributes`: UnityYAMLMerge (Smart Merge) for scenes/prefabs/assets, LF line endings, binary for NavMesh/LightingData, LFS for png/jpg/psd/fbx/wav/mp3. Run `Tools/setup-git-unity.ps1` once after cloning (see README). |

**Key packages:** URP 17.6.0, Input System 1.20.1, AI Navigation 2.0.15 (enemy NavMesh), **Visual Effect Graph 17.6.0** (new: blood/spark VFX), uGUI 2.6.0, Timeline 6.6.0 (unused), Visual Scripting (unused), Test Framework (no tests yet).

Contributors (git author names): Nuraxonion, ZTom2182Z, Alenchlen, pantelis24, jakobdahlkar, Dingle04.

---

## 2. Systems and architecture

### 2.1 Assets folder map (`main`)

| Folder | Ours / Imported | Contents |
|---|---|---|
| `Scripts/` | Ours | Gameplay code (2.2) |
| `Scripts/Prototype/` | Ours | `ThirdPersonCamera` (**the live camera**), plus unused `PlayerMovementProto`, `MovingBar`, `DemoHud` |
| `Scripts/DebugTools/` | Ours | `CombatDebugDraw`: attack sphere and block cone lines in the Game view, toggled with F3, Editor and Development Builds only |
| `Scripts/VFX/` | Ours | `OnDamageVFX`: plays a VisualEffect when a `Health` takes damage |
| `Editor/CraniumSetup/` | Ours | *Tools → Cranium Crashout → Setup Enemy Groundwork / Setup Enemy Test*: one-click setup of the TestDummy, Swordsmen, AttackCoordinator and NavMesh in Test_Level |
| `Scenes/` | Ours / template | `Test_Level` (main playground) + `Test_Level/NavMesh-Plane.asset`; `VFX.unity` (VFX sandbox); `SampleScene` (empty URP template) |
| `VFX/` | Ours | `Blood VFX.vfx`, `SparkVFX.vfx` (VFX Graph) |
| `Characters/Player/` | Imported (CC0 skeleton models) | `Apose_skeleton_CCO.fbx`, `Skeleton_Head_CCO.fbx`, `skeletob_Body_CCO.fbx` (no Animator or animations yet) |
| `Textures/`, `Materials/` | Ours | Fire/flame/blood textures (LFS); placeholder and fire materials |
| `Prefabs/Enemies/` | Ours | `Swordsman.prefab` (now with blood `OnDamageVFX`) |
| `ScriptableObject/` | Ours | `Enemies/SwordsmanData.asset`; `PlayerSettings.asset` (**unused** since 2026-11-18) |
| `Settings/` | Imported (URP template) | URP pipeline assets, plus `PlayerSettings.cs` (ours, misplaced) |
| `InputSystem_Actions.inputactions` | Imported default | Unused by code |

Removed on 2026-11-18: `Assets/TutorialInfo`, `Assets/Readme.asset` (URP template) and `Scripts/CameraController.cs` (legacy, unusable).

### 2.2 Code by system

| System | Main classes | What it does |
|---|---|---|
| **Player movement and rotation** | `PlayerMovement` | CharacterController movement relative to the camera: WASD or the **gamepad left stick** (with a deadzone), Shift to run, Space to jump (with coyote time), Ctrl to crouch. **Rotation:** turns toward the walk direction. While **aiming the head, blocking or attacking**, it faces the camera's yaw at `combatTurnSpeed`, so WASD strafes and walks backwards. Standing still doesn't turn the body, so the camera orbits freely. Right mouse = block. Knockback fades out. |
| **Camera** | `ThirdPersonCamera` | Mouse orbit camera with smooth target switching (body ↔ throw shoulder ↔ flying head) and collision. |
| **Head mechanic** | `HeadController`, `HeadLauncher`, `HeadPickupTrigger`, `TrajectoryPredictor` | Hold F to aim (over-shoulder camera and a dotted trajectory that shows the exact flight path, including running speed), left click to throw with a fixed strength. Walk over the head to pick it up; R respawns it. |
| **Combat and health** | `Health`, `PlayerCombat`, `PlayerHitReaction`, `DamageInfo`, `DamageBox` | 3-hit sword combo. The body turns toward the camera before the hit check, so the swing goes where you look. Frontal block cone. HP and death events (`OnDamaged`, `OnBlocked`, `OnDied`). Player knockback. |
| **Enemy AI** | `EnemyBase`, `SwordsmanEnemy`, `EnemyData`, `AttackCoordinator`, `EnemyOverheadUI` | State machine (wander, combat, return, stagger, stun, dead) with sight cone, group alerts, leash, stagger meter and a telegraphed swing. At most N attackers at once; the rest circle. All values in `EnemyData`. |
| **VFX** | `OnDamageVFX`, VFX Graph assets | Sparks on the player and blood on the Swordsman when damaged; torch fire in `VFX.unity`. |
| **Debug** | `CombatDebugDraw`, `EnemyOverheadUI` | Combat lines (F3); enemy state and stagger labels. |
| **Missing** | — | Game manager (player death/respawn, scene flow), HUD, menu (on `UI_WORK`), audio, a central input layer (scripts read keyboard/mouse/gamepad directly), animations. |

### 2.3 Bugs and unfinished code

**Fixed on 2026-11-18** (`fix/overview-bugs`, one commit each):
- [x] Coyote time never worked (missing braces in `PlayerMovement`)
- [x] Crouch overwrote walk/run speed with hard-coded 6/12 every frame
- [x] `HeadLauncher` retargeted the camera and reparented the head every frame, cutting the camera glide back to the body
- [x] Aim arc ignored the body's running speed
- [x] `CameraController.cs` (class `CameraControl`, couldn't be attached): deleted
- [x] Russian debug log in `PlayerCombat`
- [x] Unused fields `playerSettings`, `lookXLimit`, `hitMarker` (compiler warnings)
- [x] Duplicate `TrajectoryPredictor` on the Player; build settings started in the empty `SampleScene`; URP template files
- [x] Thrown head doesn't stun enemies → **implemented on `feature/Head-Stun`**, not merged yet
- Checked, **not a bug:** `Health` can't fire death twice (`TakeDamage` returns early once `IsDead` is set)

**Still open:**
- `DamageInfo.unblockable` is never read by `Health`.
- `DamageBox` has hard-coded damage `1` and only reacts to `OnTriggerEnter` against the `Player` tag.
- `EnemyBase.DropLoot()` is empty; `PlayerStat` is an unused stub (XP, "bones" currency).
- `EnemyOverheadUI.showDebugInfo` defaults to `true`.
- `ThirdPersonCamera` lives in `Scripts/Prototype/`; `PlayerSettings.cs` lives in `Settings/`; `PlayerSettings` and its asset are unused.
- `Assets/New Render Texture.renderTexture` (from the VFX branch) sits unnamed at the Assets root.
- No animations: with the new models, strafing and walking backwards will need a blend tree with MoveX/MoveY parameters.

---

## 3. Branch table

Ahead/behind relative to `main` after the 2026-11-18 merges.

| Branch | Owner(s) | Last activity | Ahead / Behind | Purpose | Status |
|---|---|---|---|---|---|
| `main` | all (integration) | 2026-11-18 | — | Integration branch | **Active** |
| `origin/UI_WORK` | pantelis24 | 2026-11-11 | 1 / 42 | Main menu scene, TMP, UI Toolkit title | **Open. Conflicts with main**; update from main first |
| `origin/feature/Head-Stun` | ZTom2182Z | 2026-11-17 | 1 / 17 | Thrown head stuns enemies | **Open, merges cleanly** |
| `origin/Development` | Dingle04 | 2026-11-17 | 2 / 14 | `Level 1` scene + test assets (walls, torches, …) | **Open, merges cleanly** |
| `origin/VFX` | jakobdahlkar | 2026-11-17 | 0 / 14 | Fire, blood, sparks VFX | **Merged** (can be deleted) |
| `origin/feature/enemy-ai` | Nuraxonion | 2026-11-11 | 0 / 22 | Enemy AI | **Merged** (can be deleted) |
| `origin/prep/enemy-groundwork` | Nuraxonion | 2026-11-11 | 0 / 31 | Combat prep, editor setup | **Merged** (can be deleted) |
| `origin/feature/Throwing` | ZTom2182Z, Nuraxonion | 2026-11-11 | 0 / 38 | Head throwing, blocking | **Merged** (can be deleted) |
| `origin/combat-system` | Alenchlen | 2026-11-10 | 0 / 42 | First sword combat | **Merged** (can be deleted) |
| `origin/Level` | ZTom2182Z | 2026-11-03 | 0 / 41 | Camera, prototype controls | **Merged** (can be deleted) |
| `origin/Johanna` | ZTom2182Z | 2026-10-20 | 0 / 48 | Basic movement | **Merged** (can be deleted) |

---

## 4. Detailed notes per branch

### `origin/UI_WORK` (pantelis24) — open, **please update from main before merging**
Adds `MENU.unity` (plus a build settings entry), the `MainMenu`/`quitgame` scripts, a UI Toolkit title (`title.uxml`, `PanelSettings`) and TextMesh Pro Essentials (82 imported files incl. the GermaniaOne font).

Problems to fix on the branch:
1. **`PlayerMovement.cs` conflict:** the branch contains an old first-person version of `PlayerMovement`. Merging it causes a conflict and, if resolved in the branch's favour, a compile error (`AddKnockback` is missing), and it would undo the rotation, gamepad, blocking and coyote-time work. **Keep main's `PlayerMovement.cs`**; the menu doesn't need any changes in it.
2. **`ProjectSettings/VersionControlSettings.asset`** switches the project to "Unity Version Control" mode. Please revert that file (we use git with "Visible Meta Files").
3. **Build order:** MENU should be build index 0 and `Test_Level` index 1. Load scenes by name (`SceneManager.LoadScene("Test_Level")`) instead of by index.
4. **`main menu.cs`:** the file name doesn't match the class `MainMenu`, so Unity can't attach it. Rename it to `MainMenu.cs`. `quit.cs` (`quitgame`) duplicates `QuitBtn`; keep one.
5. TMP/uGUI **and** UI Toolkit are both used for one menu. Pick one.
6. The branch predates the LF line-ending rule. Run `Tools/fix-line-endings.ps1` after updating.

### `origin/feature/Head-Stun` (ZTom2182Z) — open, merges cleanly
`HeadController.OnCollisionEnter` calls `EnemyBase.Stun()` when the flying head hits an enemy. Review notes:
- `TryGetComponent<EnemyBase>` only finds enemies whose collider sits on the same object as `EnemyBase`. Use `GetComponentInParent` if enemy colliders ever move to child objects.
- The speed check (`sqrMagnitude > 0.01`, i.e. above 0.1 m/s) reads the velocity *after* the impact, so a slowly rolling head can still stun. Consider a higher threshold or `collision.relativeVelocity`.

### `origin/Development` (Dingle04) — open, merges cleanly
Adds `Assets/Scenes/Level 1.unity` and `Assets/Test Assets/` (FBX models in LFS, materials). It touches no existing scene, prefab, script or setting. Note: the level has **66 separate baked NavMesh assets** (`NavMesh-Floor_001 (1..65)`), probably one NavMeshSurface per floor tile. A single NavMeshSurface on a parent object would give one connected NavMesh, which the enemies need to walk across tiles.

### `origin/VFX` (jakobdahlkar) — merged
Fire, blood and spark VFX are on main. The earlier LFS problem with the textures is solved; they are LFS files now.

### Merged and deletable
`feature/enemy-ai`, `prep/enemy-groundwork`, `feature/Throwing`, `combat-system`, `Level`, `Johanna`, `VFX`: nothing on them is missing from main.

---

## 5. Risks and next steps

**Scene conflicts.** `Test_Level.unity` is the most-edited file in the repo (14 commits by 3 people). On 2026-11-18, two people added a component to the Player at the same time, Unity gave both the same internal ID, and Smart Merge couldn't resolve it. The fix was redoing one side in Unity. To avoid this:
- **Pull before you open `Test_Level`**, and push scene changes soon after making them.
- Say in the group chat when you're editing `Test_Level` (or the Player in it).
- Build new things in your own scene or as a **prefab** and only drop the prefab into `Test_Level`.
- Run `Tools/setup-git-unity.ps1` once so Smart Merge is active.

**Suggested next steps**
1. Merge `feature/Head-Stun` (clean).
2. `UI_WORK`: update from main and fix the points in section 4, then merge.
3. `Development`: merge main into it, consider one NavMeshSurface for `Level 1`, then merge.
4. Delete the merged remote branches listed in section 4.
5. Player model: set up an Animator with a movement blend tree (MoveX/MoveY) for the new strafing.
6. Missing systems: game manager (death/respawn, scene flow), HUD, audio, central input actions.
