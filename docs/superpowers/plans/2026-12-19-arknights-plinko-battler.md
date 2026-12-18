# 明日方舟小球阵营模拟战（Unity MVP 通用骨架）实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a complete, config-driven Unity 2020.3 LTS MVP of an automated Arknights-style faction battle simulator combining a mirrored dual-layer 2D Plinko spawner (top screen) with a 1D-logic horizontal lane tug-of-war auto-battler (bottom screen), runnable immediately with procedural placeholders and ready for drop-in Spine 3.8 Arknights enemy assets.

**Architecture:** The project uses two orthographic cameras (`PlinkoCamera` fixed on the upper half, `BattleCamera` tracking the frontline on the lower half) plus an Overlay `HudCanvas`, with Physics2D layers strictly separating left Plinko, right Plinko, and the non-physics 1D battle simulation. Modules are enforced as a strict acyclic `.asmdef` graph (`Data` → `Core` → `Plinko` / `Battle` → `Visual` → `Visual.Spine38` & `UI`), communicating exclusively through an instance-scoped strongly-typed `MatchEventBus`. Core combat runs as deterministic pure C# (`BattleSimulation`) decoupled from Unity visuals via `IUnitVisual`, allowing fast EditMode unit tests and seamless swapping from `PlaceholderUnitVisual` to `Spine38UnitVisual`.

**Tech Stack:** Unity `2020.3.48f1` LTS (2D Built-in Render Pipeline, C# 8.0 / .NET Standard 2.0), official `spine-unity 3.8` (`.unitypackage`, gated via `SPINE_38_ENABLED`), built-in `TextMeshPro`, Unity Test Framework (NUnit EditMode & PlayMode).

## Global Constraints

- **Unity Version & Pipeline:** Unity `2020.3.48f1` LTS, 2D Built-in Render Pipeline, Color Space = `Gamma`, Reference Resolution = `1920x1080` (16:9).
- **C# Compatibility Floor:** Strict C# 8.0 / .NET Standard 2.0 only (no C# 9 `record`, no file-scoped namespaces, no target-typed `new()`).
- **Physics Timing:** `Fixed Timestep = 0.02f` constant across all time scales (`0x`, `1x`, `2x`, `4x`); `maximumDeltaTime = 0.06f * Mathf.Max(1f, timeScale)`.
- **Layer & Collision Isolation:** Layers `8=PlinkoBoardLeft`, `9=PlinkoBallLeft`, `10=PlinkoBoardRight`, `11=PlinkoBallRight`, `12=BattleBackground`, `13=BattleUnit`, `14=BattleVfx`; left Plinko collides only with left, right only with right, battle layers never collide in Physics2D.
- **Dependency Floor:** Only official `spine-unity 3.8` + Unity built-in `TextMeshPro` and `Test Framework`; zero paid third-party libraries; core project MUST compile and run cleanly before `spine-unity 3.8` is imported.
- **Directory Boundary:** All project code and assets live under `Assets/_Project/`; `Assets/Spine/` remains untouched.
- **Non-Commercial Attribution:** Fan/educational project only; all Arknights character art/Spine/audio copyrights belong to Hypergryph.
- **Test Execution Command (Windows PowerShell, after Unity 2020.3.48f1 is installed):**
  - EditMode: `& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testResults "d:\Arknights Idea\Logs\editmode-results.xml" -logFile "d:\Arknights Idea\Logs\editmode.log"`
  - PlayMode: `& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform PlayMode -testResults "d:\Arknights Idea\Logs\playmode-results.xml" -logFile "d:\Arknights Idea\Logs\playmode.log"`
  - Note: Local `git` is not currently installed in PATH; commit steps in each task note using `git` once installed or checkpointing via local backup/Unity project save.

---

## File Structure Map

```text
docs/
└── setup-unity-2020.3-spine38.md                                 # Unity 2020.3.48f1 + spine-unity 3.8 安装手册
Assets/_Project/
├── Scripts/
│   ├── Data/
│   │   ├── ArknightsPlinko.Data.asmdef                           # Level 0 assembly (UnityEngine only)
│   │   ├── Enums.cs                                              # FactionSide, UnitArchetype, MatchPhase, PlinkoSlotType
│   │   ├── UnitTraitSO.cs                                        # Phase 2 abstract trait hook
│   │   ├── SpineAnimationMapSO.cs                                # Spine 3.8 animation name map & impact event name
│   │   ├── UnitDefinitionSO.cs                                   # Unit stats, tier, cost, unlock time, visual refs
│   │   ├── FactionSkillSO.cs                                     # Abstract faction skill base SO
│   │   ├── StatBuffFactionSkillSO.cs                             # MVP buff skill SO (attack/move/duration scaling)
│   │   ├── FactionDefinitionSO.cs                                # Faction color, base HP, 4-slot roster, skill
│   │   ├── PlinkoBoardConfigSO.cs                                # Peg layout, launch physics, limits, anti-stuck params
│   │   └── MatchSetupSO.cs                                       # Left/Right factions, laneLength, seed
│   ├── Core/
│   │   ├── ArknightsPlinko.Core.asmdef                           # Level 1 (refs: Data)
│   │   ├── MatchEvents.cs                                        # 9 strongly-typed readonly struct events
│   │   ├── MatchEventBus.cs                                      # Instance-scoped typed pub/sub event bus
│   │   ├── MatchValidator.cs                                     # Fail-fast Chinese validation of MatchSetupSO
│   │   ├── TimeScaleController.cs                                # 0x/1x/2x/4x scale with constant fixedDeltaTime
│   │   └── DeterministicRng.cs                                   # Seeded System.Random wrapper
│   ├── Battle/
│   │   ├── ArknightsPlinko.Battle.asmdef                         # Level 2 (refs: Data, Core)
│   │   ├── IDamageable.cs                                        # Common damage contract for units & base towers
│   │   ├── BattleUnitState.cs                                    # Pure C# unit FSM, shield-first damage, knockback
│   │   ├── BaseTowerState.cs                                     # Pure C# base tower HP & defeat trigger
│   │   ├── ProjectileState.cs                                    # Pure C# ranged projectile flight & impact
│   │   ├── FactionSkillController.cs                             # 0/10 charge, permanent stack %, active buff multipliers
│   │   └── BattleSimulation.cs                                   # Pure C# 1D-lane combat engine & spawn queue cap
│   ├── Plinko/
│   │   ├── ArknightsPlinko.Plinko.asmdef                         # Level 2 (refs: Data, Core)
│   │   ├── PlinkoBallAgent.cs                                    # Ball motion watchdog (anti-stuck & max lifetime)
│   │   ├── PlinkoBallPool.cs                                     # Zero-GC pooled balls per faction rig
│   │   ├── PlinkoSlotTrigger.cs                                  # Upper SKILL/SPLIT/UNIT & lower Tier 0..3 trigger
│   │   ├── PlinkoSlotGate.cs                                     # LOCKED angled EdgeCollider2D deflector + unlock
│   │   ├── PlinkoBoardGenerator.cs                               # Symmetric mirrored peg & slot builder
│   │   └── FactionPlinkoRig.cs                                   # Dual-layer Delivery + CargoUnits orchestrator
│   ├── Visual/
│   │   ├── ArknightsPlinko.Visual.asmdef                         # Level 3 (refs: Data, Core, Battle)
│   │   ├── IUnitVisual.cs                                        # Visual contract + factory interface
│   │   ├── PlaceholderUnitVisual.cs                              # Built-in 2D geometric visuals per archetype
│   │   ├── UnitVisualFactory.cs                                  # Selects Spine38 adapter if registered else Placeholder
│   │   └── BattleScenePresenter.cs                               # Syncs BattleSimulation to scene visuals/bars/projectiles
│   ├── Visual.Spine38/
│   │   ├── ArknightsPlinko.Visual.Spine38.asmdef                 # Level 4 (defineConstraints: ["SPINE_38_ENABLED"])
│   │   └── Spine38UnitVisual.cs                                  # SkeletonAnimation bridge + EventTimeline impact offset
│   ├── UI/
│   │   ├── ArknightsPlinko.UI.asmdef                             # Level 4 (refs: Data, Core, Plinko, Battle, Visual, TMPro)
│   │   ├── FrontlineCameraController.cs                          # Auto frontline midline SmoothDamp + manual override
│   │   ├── TacticalMapUI.cs                                      # Normalized unit ticks + camera viewport frame
│   │   ├── FloatingDamageTextPool.cs                             # Pooled damage number popups
│   │   ├── MatchHudController.cs                                 # VS banner, Base HP, 0/10 gauge, +XXX%, victory banner
│   │   ├── DebugControlBarUI.cs                                  # H-toggle bar: faction pickers, speed, restart, test spawn
│   │   └── MatchController.cs                                    # Scene composition root wiring Plinko + Battle + UI
│   └── Editor/
│       ├── ArknightsPlinko.Editor.asmdef                         # Editor-only assembly
│       ├── ProjectSettingsBootstrapper.cs                        # Auto-configures Layers 8-14, Physics2D matrix, Gamma, SPINE_38_ENABLED
│       ├── SpineAssetNormalizer.cs                               # Renames .atlas -> .atlas.txt, validates Spine/Skeleton
│       └── MvpSampleAssetsGenerator.cs                           # Generates 2 placeholder factions, prefabs & ArenaMain.unity
└── Tests/
    ├── EditMode/
    │   ├── ArknightsPlinko.Tests.EditMode.asmdef
    │   ├── AssemblyBoundaryTests.cs
    │   ├── MatchValidatorTests.cs
    │   ├── CoreInfrastructureTests.cs
    │   ├── BattleSimulationTests.cs
    │   ├── VisualAdapterTests.cs
    │   └── CameraAndTacticalMapTests.cs
    └── PlayMode/
        ├── ArknightsPlinko.Tests.PlayMode.asmdef
        ├── PlinkoSystemPlayModeTests.cs
        └── FullMatchEndToEndPlayModeTests.cs
```

---

### Task 1: Unity 2020.3.48f1 环境指引、程序集（`.asmdef`）边界与项目设置引导器

**Files:**
- Create: `docs/setup-unity-2020.3-spine38.md`
- Create: `Assets/_Project/Scripts/Data/ArknightsPlinko.Data.asmdef`
- Create: `Assets/_Project/Scripts/Core/ArknightsPlinko.Core.asmdef`
- Create: `Assets/_Project/Scripts/Battle/ArknightsPlinko.Battle.asmdef`
- Create: `Assets/_Project/Scripts/Plinko/ArknightsPlinko.Plinko.asmdef`
- Create: `Assets/_Project/Scripts/Visual/ArknightsPlinko.Visual.asmdef`
- Create: `Assets/_Project/Scripts/Visual.Spine38/ArknightsPlinko.Visual.Spine38.asmdef`
- Create: `Assets/_Project/Scripts/UI/ArknightsPlinko.UI.asmdef`
- Create: `Assets/_Project/Scripts/Editor/ArknightsPlinko.Editor.asmdef`
- Create: `Assets/_Project/Tests/EditMode/ArknightsPlinko.Tests.EditMode.asmdef`
- Create: `Assets/_Project/Tests/PlayMode/ArknightsPlinko.Tests.PlayMode.asmdef`
- Create: `Assets/_Project/Scripts/Editor/ProjectSettingsBootstrapper.cs`
- Test: `Assets/_Project/Tests/EditMode/AssemblyBoundaryTests.cs`

**Interfaces:**
- Consumes: Unity built-in `UnityEditor`, `UnityEngine.Physics2D`, `Unity.TextMeshPro`, `UnityEngine.TestRunner`
- Produces:
  - Assembly names: `ArknightsPlinko.Data`, `ArknightsPlinko.Core`, `ArknightsPlinko.Battle`, `ArknightsPlinko.Plinko`, `ArknightsPlinko.Visual`, `ArknightsPlinko.Visual.Spine38`, `ArknightsPlinko.UI`, `ArknightsPlinko.Editor`
  - `ProjectSettingsBootstrapper.ApplyProjectSettings()` (static Editor method setting Layers 8–14, collision matrix, `Gamma`, `fixedDeltaTime = 0.02f`, and syncing `SPINE_38_ENABLED`)
  - Layer constants in `ProjectSettingsBootstrapper`: `LayerPlinkoBoardLeft = 8`, `LayerPlinkoBallLeft = 9`, `LayerPlinkoBoardRight = 10`, `LayerPlinkoBallRight = 11`, `LayerBattleBackground = 12`, `LayerBattleUnit = 13`, `LayerBattleVfx = 14`

- [ ] **Step 1: Write Unity 2020.3.48f1 + Spine 3.8 setup documentation**

Create `docs/setup-unity-2020.3-spine38.md`:

```markdown
# Unity 2020.3.48f1 LTS + Spine 3.8 环境搭建指引

## 1. 安装 Unity Hub 与 Unity 2020.3.48f1 LTS
1. 下载并安装 **Unity Hub**。
2. 打开浏览器访问 Unity Download Archive（`https://unity.com/releases/editor/archive`），切换到 **Unity 2020.x** 标签页，找到 **2020.3.48f1 (LTS)**，点击 **Unity Hub** 按钮唤起下载。
3. 安装模块勾选：
   - **Microsoft Visual Studio Community**（或使用已安装的 VS Code / Rider）
   - 无需勾选 Android / iOS / WebGL（桌面录屏默认 Windows Build Support 已内置）。

## 2. 创建或打开工程
1. 在 Unity Hub 中选择 **New Project** → 模板选择 **2D（Built-in Render Pipeline，不是 2D URP）**，或直接打开已包含 `Assets/_Project/` 的目录 `d:\Arknights Idea`。
2. 首次打开工程后，在菜单栏点击：
   - `Tools > Arknights Plinko > 1. Apply Project Layers & Physics`
   - 该工具会自动配置 Layer `8..14`、Physics2D 碰撞隔离矩阵、Gamma 色彩空间与 `Fixed Timestep = 0.02s`。
3. 在弹出提示时导入 **TMP Essentials**（`Window > TextMeshPro > Import TMP Essential Resources`）。

## 3. 导入官方 spine-unity 3.8（可随时执行，未导入前占位版可直接运行）
1. 前往 Esoteric Software 官方下载页（`https://esotericsoftware.com/spine-unity-download`），在历史版本区下载 **spine-unity 3.8**（`.unitypackage`）。
2. 将 `.unitypackage` 拖入 Unity Project 窗口并点击 **Import**，保持默认路径 `Assets/Spine/`。
3. 导入完成后，Unity 重新编译时 `ProjectSettingsBootstrapper` 会自动检测 `Assets/Spine/Runtime` 并添加 `SPINE_38_ENABLED` 编译宏，自动启用 `Spine38UnitVisual`。

## 4. 解包与导入明日方舟敌怪 Spine 3.8 素材
1. 使用开源工具 `Ark-Unpacker` 从本地客户端提取目标敌怪的 `.skel`、`.atlas`、`.png`。
2. 将每个敌怪放到独立目录：`Assets/_Project/Art/SpineEnemies/<enemy_id>/`。
3. 点击菜单 `Tools > Arknights Plinko > 3. Normalize Spine 3.8 Assets`，工具会自动把 `.atlas` 重命名为 `.atlas.txt` 并校验贴图/材质参数。
```

- [ ] **Step 2: Create all `.asmdef` files enforcing the acyclic dependency DAG**

Create `Assets/_Project/Scripts/Data/ArknightsPlinko.Data.asmdef`:
```json
{
  "name": "ArknightsPlinko.Data",
  "rootNamespace": "ArknightsPlinko.Data",
  "references": [],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Scripts/Core/ArknightsPlinko.Core.asmdef`:
```json
{
  "name": "ArknightsPlinko.Core",
  "rootNamespace": "ArknightsPlinko.Core",
  "references": [
    "ArknightsPlinko.Data"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Scripts/Battle/ArknightsPlinko.Battle.asmdef`:
```json
{
  "name": "ArknightsPlinko.Battle",
  "rootNamespace": "ArknightsPlinko.Battle",
  "references": [
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Scripts/Plinko/ArknightsPlinko.Plinko.asmdef`:
```json
{
  "name": "ArknightsPlinko.Plinko",
  "rootNamespace": "ArknightsPlinko.Plinko",
  "references": [
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Scripts/Visual/ArknightsPlinko.Visual.asmdef`:
```json
{
  "name": "ArknightsPlinko.Visual",
  "rootNamespace": "ArknightsPlinko.Visual",
  "references": [
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core",
    "ArknightsPlinko.Battle"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Scripts/Visual.Spine38/ArknightsPlinko.Visual.Spine38.asmdef`:
```json
{
  "name": "ArknightsPlinko.Visual.Spine38",
  "rootNamespace": "ArknightsPlinko.Visual.Spine38",
  "references": [
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core",
    "ArknightsPlinko.Battle",
    "ArknightsPlinko.Visual",
    "spine-unity"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [
    "SPINE_38_ENABLED"
  ],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Scripts/UI/ArknightsPlinko.UI.asmdef`:
```json
{
  "name": "ArknightsPlinko.UI",
  "rootNamespace": "ArknightsPlinko.UI",
  "references": [
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core",
    "ArknightsPlinko.Plinko",
    "ArknightsPlinko.Battle",
    "ArknightsPlinko.Visual",
    "UnityEngine.UI",
    "Unity.TextMeshPro"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Scripts/Editor/ArknightsPlinko.Editor.asmdef`:
```json
{
  "name": "ArknightsPlinko.Editor",
  "rootNamespace": "ArknightsPlinko.Editor",
  "references": [
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core",
    "ArknightsPlinko.Plinko",
    "ArknightsPlinko.Battle",
    "ArknightsPlinko.Visual",
    "ArknightsPlinko.UI",
    "UnityEngine.UI",
    "Unity.TextMeshPro"
  ],
  "includePlatforms": [
    "Editor"
  ],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Tests/EditMode/ArknightsPlinko.Tests.EditMode.asmdef`:
```json
{
  "name": "ArknightsPlinko.Tests.EditMode",
  "rootNamespace": "ArknightsPlinko.Tests.EditMode",
  "references": [
    "UnityEngine.TestRunner",
    "UnityEditor.TestRunner",
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core",
    "ArknightsPlinko.Battle",
    "ArknightsPlinko.Plinko",
    "ArknightsPlinko.Visual",
    "ArknightsPlinko.UI",
    "ArknightsPlinko.Editor"
  ],
  "includePlatforms": [
    "Editor"
  ],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": true,
  "precompiledReferences": [
    "nunit.framework.dll"
  ],
  "autoReferenced": false,
  "defineConstraints": [
    "UNITY_INCLUDE_TESTS"
  ],
  "versionDefines": [],
  "noEngineReferences": false
}
```

Create `Assets/_Project/Tests/PlayMode/ArknightsPlinko.Tests.PlayMode.asmdef`:
```json
{
  "name": "ArknightsPlinko.Tests.PlayMode",
  "rootNamespace": "ArknightsPlinko.Tests.PlayMode",
  "references": [
    "UnityEngine.TestRunner",
    "UnityEditor.TestRunner",
    "ArknightsPlinko.Data",
    "ArknightsPlinko.Core",
    "ArknightsPlinko.Battle",
    "ArknightsPlinko.Plinko",
    "ArknightsPlinko.Visual",
    "ArknightsPlinko.UI"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": true,
  "precompiledReferences": [
    "nunit.framework.dll"
  ],
  "autoReferenced": false,
  "defineConstraints": [
    "UNITY_INCLUDE_TESTS"
  ],
  "versionDefines": [],
  "noEngineReferences": false
}
```

- [ ] **Step 3: Write the failing EditMode test for layer & collision matrix isolation**

Create `Assets/_Project/Tests/EditMode/AssemblyBoundaryTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Editor;

namespace ArknightsPlinko.Tests.EditMode
{
    public class AssemblyBoundaryTests
    {
        [Test]
        public void ApplyProjectSettings_ConfiguresExpectedLayersAndIsolatedPhysicsMatrix()
        {
            ProjectSettingsBootstrapper.ApplyProjectSettings();

            Assert.AreEqual("PlinkoBoardLeft", LayerMask.LayerToName(8));
            Assert.AreEqual("PlinkoBallLeft", LayerMask.LayerToName(9));
            Assert.AreEqual("PlinkoBoardRight", LayerMask.LayerToName(10));
            Assert.AreEqual("PlinkoBallRight", LayerMask.LayerToName(11));
            Assert.AreEqual("BattleBackground", LayerMask.LayerToName(12));
            Assert.AreEqual("BattleUnit", LayerMask.LayerToName(13));
            Assert.AreEqual("BattleVfx", LayerMask.LayerToName(14));

            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(8, 9), "Left ball must collide with left board.");
            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(9, 9), "Left balls collide with left balls by default.");
            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(10, 11), "Right ball must collide with right board.");
            Assert.IsFalse(Physics2D.GetIgnoreLayerCollision(11, 11), "Right balls collide with right balls by default.");

            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(9, 10), "Left ball must NOT collide with right board.");
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(9, 11), "Left ball must NOT collide with right ball.");
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(9, 13), "Plinko ball must NOT collide with battle units.");
            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(13, 13), "Battle units do not collide via Physics2D.");
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
        }
    }
}
```

- [ ] **Step 4: Run EditMode tests to verify failure before implementation**

Run in Unity Test Runner (or CLI once Unity 2020.3.48f1 is installed):
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter AssemblyBoundaryTests -testResults "d:\Arknights Idea\Logs\editmode-t1.xml" -logFile "d:\Arknights Idea\Logs\editmode-t1.log"
```
Expected: FAIL (compile error: `ProjectSettingsBootstrapper` does not exist yet).

- [ ] **Step 5: Implement `ProjectSettingsBootstrapper.cs`**

Create `Assets/_Project/Scripts/Editor/ProjectSettingsBootstrapper.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Editor
{
    [InitializeOnLoad]
    public static class ProjectSettingsBootstrapper
    {
        public const int LayerPlinkoBoardLeft = 8;
        public const int LayerPlinkoBallLeft = 9;
        public const int LayerPlinkoBoardRight = 10;
        public const int LayerPlinkoBallRight = 11;
        public const int LayerBattleBackground = 12;
        public const int LayerBattleUnit = 13;
        public const int LayerBattleVfx = 14;

        private const string SpineDefineSymbol = "SPINE_38_ENABLED";

        private static readonly Dictionary<int, string> RequiredLayers = new Dictionary<int, string>
        {
            { LayerPlinkoBoardLeft, "PlinkoBoardLeft" },
            { LayerPlinkoBallLeft, "PlinkoBallLeft" },
            { LayerPlinkoBoardRight, "PlinkoBoardRight" },
            { LayerPlinkoBallRight, "PlinkoBallRight" },
            { LayerBattleBackground, "BattleBackground" },
            { LayerBattleUnit, "BattleUnit" },
            { LayerBattleVfx, "BattleVfx" }
        };

        static ProjectSettingsBootstrapper()
        {
            SyncSpineDefineSymbol();
        }

        [MenuItem("Tools/Arknights Plinko/1. Apply Project Layers & Physics")]
        public static void ApplyProjectSettings()
        {
            ConfigureLayers();
            ConfigurePhysics2DMatrix();
            ConfigureTimeAndColorSpace();
            SyncSpineDefineSymbol();
            AssetDatabase.SaveAssets();
            Debug.Log("[ArknightsPlinko] 已完成 Layer 8-14、Physics2D 隔离矩阵、Gamma 色彩空间与 FixedTimestep=0.02s 配置。");
        }

        public static void ConfigureLayers()
        {
            UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets == null || tagManagerAssets.Length == 0)
            {
                Debug.LogError("[ArknightsPlinko] 无法加载 ProjectSettings/TagManager.asset。");
                return;
            }

            SerializedObject serializedTagManager = new SerializedObject(tagManagerAssets[0]);
            SerializedProperty layersProp = serializedTagManager.FindProperty("layers");
            if (layersProp == null || !layersProp.isArray)
            {
                return;
            }

            foreach (KeyValuePair<int, string> kvp in RequiredLayers)
            {
                if (kvp.Key < layersProp.arraySize)
                {
                    layersProp.GetArrayElementAtIndex(kvp.Key).stringValue = kvp.Value;
                }
            }

            serializedTagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigurePhysics2DMatrix()
        {
            int[] managedLayers =
            {
                LayerPlinkoBoardLeft,
                LayerPlinkoBallLeft,
                LayerPlinkoBoardRight,
                LayerPlinkoBallRight,
                LayerBattleBackground,
                LayerBattleUnit,
                LayerBattleVfx
            };

            for (int i = 0; i < managedLayers.Length; i++)
            {
                int layerA = managedLayers[i];
                for (int layerB = 0; layerB < 32; layerB++)
                {
                    Physics2D.IgnoreLayerCollision(layerA, layerB, true);
                }
            }

            Physics2D.IgnoreLayerCollision(LayerPlinkoBoardLeft, LayerPlinkoBallLeft, false);
            Physics2D.IgnoreLayerCollision(LayerPlinkoBallLeft, LayerPlinkoBallLeft, false);
            Physics2D.IgnoreLayerCollision(LayerPlinkoBoardRight, LayerPlinkoBallRight, false);
            Physics2D.IgnoreLayerCollision(LayerPlinkoBallRight, LayerPlinkoBallRight, false);
        }

        public static void ConfigureTimeAndColorSpace()
        {
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 0.06f;

            UnityEngine.Object[] timeManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (timeManagerAssets != null && timeManagerAssets.Length > 0)
            {
                SerializedObject so = new SerializedObject(timeManagerAssets[0]);
                SerializedProperty fixedProp = so.FindProperty("Fixed Timestep");
                SerializedProperty maxProp = so.FindProperty("Maximum Allowed Timestep");
                if (fixedProp != null) fixedProp.floatValue = 0.02f;
                if (maxProp != null) maxProp.floatValue = 0.06f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static void SyncSpineDefineSymbol()
        {
            bool hasSpineRuntime = Directory.Exists(Path.Combine(Application.dataPath, "Spine", "Runtime"));
            BuildTargetGroup targetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
            if (targetGroup == BuildTargetGroup.Unknown)
            {
                targetGroup = BuildTargetGroup.Standalone;
            }

            string rawDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(targetGroup);
            List<string> defines = rawDefines
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(d => d.Trim())
                .Distinct()
                .ToList();

            bool currentlyDefined = defines.Contains(SpineDefineSymbol);
            if (hasSpineRuntime && !currentlyDefined)
            {
                defines.Add(SpineDefineSymbol);
                PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, string.Join(";", defines));
            }
            else if (!hasSpineRuntime && currentlyDefined)
            {
                defines.Remove(SpineDefineSymbol);
                PlayerSettings.SetScriptingDefineSymbolsForGroup(targetGroup, string.Join(";", defines));
            }
        }
    }
}
```

- [ ] **Step 6: Run EditMode test to verify pass**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter AssemblyBoundaryTests -testResults "d:\Arknights Idea\Logs\editmode-t1.xml" -logFile "d:\Arknights Idea\Logs\editmode-t1.log"
```
Expected: PASS (`AssemblyBoundaryTests.ApplyProjectSettings_ConfiguresExpectedLayersAndIsolatedPhysicsMatrix`).

- [ ] **Step 7: Checkpoint / Commit**

If Git is installed, commit:
```bash
git add docs/setup-unity-2020.3-spine38.md Assets/_Project/Scripts Assets/_Project/Tests
git commit -m "chore: bootstrap Unity 2020.3 asmdef graph and project settings"
```

---

### Task 2: 数据驱动配置层（`ArknightsPlinko.Data`）与启动校验器（`MatchValidator`）

**Files:**
- Create: `Assets/_Project/Scripts/Data/Enums.cs`
- Create: `Assets/_Project/Scripts/Data/UnitTraitSO.cs`
- Create: `Assets/_Project/Scripts/Data/SpineAnimationMapSO.cs`
- Create: `Assets/_Project/Scripts/Data/UnitDefinitionSO.cs`
- Create: `Assets/_Project/Scripts/Data/FactionSkillSO.cs`
- Create: `Assets/_Project/Scripts/Data/StatBuffFactionSkillSO.cs`
- Create: `Assets/_Project/Scripts/Data/FactionDefinitionSO.cs`
- Create: `Assets/_Project/Scripts/Data/PlinkoBoardConfigSO.cs`
- Create: `Assets/_Project/Scripts/Data/MatchSetupSO.cs`
- Create: `Assets/_Project/Scripts/Core/MatchValidator.cs`
- Test: `Assets/_Project/Tests/EditMode/MatchValidatorTests.cs`

**Interfaces:**
- Consumes: `UnityEngine`
- Produces:
  - Enums: `FactionSide { Left = 0, Right = 1 }`, `UnitArchetype { Melee, Ranged, ShieldTank, Boss }`, `MatchPhase { Setup, Running, Ended }`, `PlinkoSlotType { Skill, Split, Unit }`
  - ScriptableObjects: `UnitTraitSO`, `SpineAnimationMapSO`, `UnitDefinitionSO`, `FactionSkillSO` (`FactionSkillActivationResult EvaluateActivation(float stackPercent)`), `StatBuffFactionSkillSO`, `FactionDefinitionSO`, `PlinkoBoardConfigSO`, `MatchSetupSO`
  - Validator: `MatchValidator.Validate(MatchSetupSO setup, out List<string> errors)` returning `bool`

- [ ] **Step 1: Write the failing EditMode test for `MatchValidator`**

Create `Assets/_Project/Tests/EditMode/MatchValidatorTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Tests.EditMode
{
    public class MatchValidatorTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        [Test]
        public void Validate_ValidSetup_ReturnsTrueWithNoErrors()
        {
            MatchSetupSO setup = CreateValidMatchSetup();

            bool isValid = MatchValidator.Validate(setup, out List<string> errors);

            Assert.IsTrue(isValid, string.Join("\n", errors));
            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void Validate_NullFactionOrWrongRosterLength_ReturnsFalseWithChineseErrors()
        {
            MatchSetupSO setup = CreateValidMatchSetup();
            setup.leftFaction.roster = new UnitDefinitionSO[3];

            bool isValid = MatchValidator.Validate(setup, out List<string> errors);

            Assert.IsFalse(isValid);
            Assert.IsTrue(errors.Count > 0);
        }

        [Test]
        public void Validate_NonPositiveUnitHpOrInvalidAttackInterval_ReturnsFalse()
        {
            MatchSetupSO setup = CreateValidMatchSetup();
            setup.rightFaction.roster[0].maxHp = 0f;
            setup.rightFaction.roster[1].attackInterval = 0.05f;

            bool isValid = MatchValidator.Validate(setup, out List<string> errors);

            Assert.IsFalse(isValid);
            Assert.GreaterOrEqual(errors.Count, 2);
        }

        private MatchSetupSO CreateValidMatchSetup()
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.leftFaction = CreateValidFaction("left", Color.green);
            setup.rightFaction = CreateValidFaction("right", Color.yellow);
            setup.plinkoConfig = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            setup.laneLength = 40f;
            setup.maxUnitsPerSide = 120;
            return setup;
        }

        private FactionDefinitionSO CreateValidFaction(string id, Color color)
        {
            FactionDefinitionSO faction = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            faction.factionId = id;
            faction.factionName = id;
            faction.themeColor = color;
            faction.baseMaxHp = 2500f;
            faction.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            faction.roster = new UnitDefinitionSO[4];

            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO unit = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                unit.unitId = id + "_t" + (i + 1);
                unit.displayName = unit.unitId;
                unit.tier = i + 1;
                unit.archetype = (UnitArchetype)i;
                unit.plinkoBallCost = i == 0 ? 1 : i == 1 ? 2 : i == 2 ? 7 : 15;
                unit.unlockAtSeconds = i < 2 ? 0f : i == 2 ? 120f : 180f;
                unit.maxHp = 200f * (i + 1);
                unit.attackDamage = 30f * (i + 1);
                unit.attackInterval = 2f;
                unit.attackWindupRatio = 0.4f;
                unit.attackRange = i == 1 ? 7.5f : 1.5f;
                unit.maxTargets = i >= 2 ? 3 : 1;
                unit.moveSpeed = 1.5f;
                unit.visualScale = 1f;
                faction.roster[i] = unit;
            }

            return faction;
        }

        private T Track<T>(T obj) where T : Object
        {
            _createdObjects.Add(obj);
            return obj;
        }
    }
}
```

- [ ] **Step 2: Run EditMode tests to confirm expected failure**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter MatchValidatorTests -testResults "d:\Arknights Idea\Logs\editmode-t2.xml" -logFile "d:\Arknights Idea\Logs\editmode-t2.log"
```
Expected: FAIL (missing `Data` types and `MatchValidator`).

- [ ] **Step 3: Implement all `ArknightsPlinko.Data` ScriptableObjects and enums**

Create `Assets/_Project/Scripts/Data/Enums.cs`:
```csharp
namespace ArknightsPlinko.Data
{
    public enum FactionSide
    {
        Left = 0,
        Right = 1
    }

    public enum UnitArchetype
    {
        Melee = 0,
        Ranged = 1,
        ShieldTank = 2,
        Boss = 3
    }

    public enum MatchPhase
    {
        Setup = 0,
        Running = 1,
        Ended = 2
    }

    public enum PlinkoSlotType
    {
        Skill = 0,
        Split = 1,
        Unit = 2
    }
}
```

Create `Assets/_Project/Scripts/Data/UnitTraitSO.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Data
{
    /// <summary>
    /// Phase 2 扩展基类：用于挂载阵营专属被动/光环/召唤特性，MVP 阶段保留为空扩展点。
    /// </summary>
    public abstract class UnitTraitSO : ScriptableObject
    {
        public string traitId = string.Empty;
        [TextArea] public string description = string.Empty;
    }
}
```

Create `Assets/_Project/Scripts/Data/SpineAnimationMapSO.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Spine Animation Map", fileName = "SpineAnimMap_")]
    public class SpineAnimationMapSO : ScriptableObject
    {
        [Tooltip("拖入 Spine 3.8 生成的 SkeletonDataAsset（使用 Object 避免 Data 层硬依赖 Spine 插件）")]
        public Object skeletonDataAsset;

        [Header("动作名映射（按实际方舟敌怪 Spine 动作填写）")]
        public string idleAnimation = "Idle";
        public string moveAnimation = "Move";
        public string attackAnimation = "Attack";
        public string dieAnimation = "Die";

        [Header("攻击命中事件帧（可选；未命中时自动回退到 attackWindupRatio）")]
        public string impactEventName = "OnAttack";

        [Header("默认朝向修正")]
        [Tooltip("若原 Spine 模型默认朝左，请勾选此项")]
        public bool defaultFacesLeft = false;
    }
}
```

Create `Assets/_Project/Scripts/Data/UnitDefinitionSO.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Unit Definition", fileName = "Unit_")]
    public class UnitDefinitionSO : ScriptableObject
    {
        [Header("基础信息")]
        public string unitId = "unit_default";
        public string displayName = "新单位";
        [Range(1, 4)] public int tier = 1;
        public UnitArchetype archetype = UnitArchetype.Melee;

        [Header("下层弹珠出兵参数")]
        [Min(1)] public int plinkoBallCost = 1;
        [Min(0f)] public float unlockAtSeconds = 0f;

        [Header("战斗核心数值")]
        [Min(1f)] public float maxHp = 220f;
        [Min(0f)] public float initialShield = 0f;
        [Min(0f)] public float attackDamage = 35f;
        [Min(0.15f)] public float attackInterval = 2.0f;
        [Range(0.1f, 0.9f)] public float attackWindupRatio = 0.4f;
        [Min(0.2f)] public float attackRange = 1.4f;
        [Min(1)] public int maxTargets = 1;
        [Min(0f)] public float moveSpeed = 1.6f;
        [Min(0f)] public float knockbackForce = 0.25f;
        [Range(0f, 1f)] public float knockbackResist = 0f;
        [Min(0f)] public float projectileSpeed = 0f;

        [Header("视觉表现")]
        [Min(0.1f)] public float visualScale = 1.0f;
        public Color placeholderColor = Color.white;
        public SpineAnimationMapSO spineAnimationMap;

        [Header("Phase 2 扩展特性插槽")]
        public List<UnitTraitSO> traits = new List<UnitTraitSO>();
    }
}
```

Create `Assets/_Project/Scripts/Data/FactionSkillSO.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Data
{
    public readonly struct FactionSkillActivationResult
    {
        public readonly float DurationSeconds;
        public readonly float AttackMultiplier;
        public readonly float MoveSpeedMultiplier;

        public FactionSkillActivationResult(float durationSeconds, float attackMultiplier, float moveSpeedMultiplier)
        {
            DurationSeconds = durationSeconds;
            AttackMultiplier = attackMultiplier;
            MoveSpeedMultiplier = moveSpeedMultiplier;
        }
    }

    public abstract class FactionSkillSO : ScriptableObject
    {
        public string skillName = "战术指令";
        [Min(1)] public int ballsRequired = 10;
        [Min(0f)] public float stackPercentPerBall = 2f;
        [Min(0.5f)] public float baseDurationSeconds = 5f;

        public abstract FactionSkillActivationResult EvaluateActivation(float currentStackPercent);
    }
}
```

Create `Assets/_Project/Scripts/Data/StatBuffFactionSkillSO.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Faction Skill (Stat Buff)", fileName = "Skill_")]
    public class StatBuffFactionSkillSO : FactionSkillSO
    {
        [Header("激活期属性加成")]
        [Min(0f)] public float baseAttackBonusPercent = 20f;
        [Min(0f)] public float stackToAttackRatio = 0.5f;
        [Min(0f)] public float stackToDurationRatio = 1.0f;
        [Min(0f)] public float moveSpeedBonusPercent = 15f;

        public override FactionSkillActivationResult EvaluateActivation(float currentStackPercent)
        {
            float clampedStack = Mathf.Max(0f, currentStackPercent);
            float duration = baseDurationSeconds * (1f + (clampedStack / 100f) * stackToDurationRatio);
            float attackMult = 1f + (baseAttackBonusPercent + clampedStack * stackToAttackRatio) / 100f;
            float moveMult = 1f + moveSpeedBonusPercent / 100f;
            return new FactionSkillActivationResult(duration, attackMult, moveMult);
        }
    }
}
```

Create `Assets/_Project/Scripts/Data/FactionDefinitionSO.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Faction Definition", fileName = "Faction_")]
    public class FactionDefinitionSO : ScriptableObject
    {
        public string factionId = "faction_default";
        public string factionName = "未命名阵营";
        public Color themeColor = new Color(0.55f, 0.75f, 0.35f, 1f);
        public Sprite flagshipSprite;
        [Min(100f)] public float baseMaxHp = 2500f;

        [Tooltip("固定 4 个兵种槽位，按 1 阶 → 4 阶顺序排列")]
        public UnitDefinitionSO[] roster = new UnitDefinitionSO[4];

        public FactionSkillSO factionSkill;
    }
}
```

Create `Assets/_Project/Scripts/Data/PlinkoBoardConfigSO.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Plinko Board Config", fileName = "PlinkoConfig_")]
    public class PlinkoBoardConfigSO : ScriptableObject
    {
        [Header("上层 DeliveryBoard")]
        [Min(0.1f)] public float upperSupplyInterval = 1.6f;
        [Min(1)] public int upperInitialSupply = 6;
        [Min(1)] public int splitMultiplier = 2;
        [Range(2, 6)] public int upperPegRows = 3;
        [Range(4, 12)] public int upperPegCols = 8;
        [Min(1f)] public float upperLaunchSpeed = 7.5f;
        [Range(0f, 35f)] public float launcherSwingAngle = 16f;
        [Min(0.1f)] public float launcherSwingSpeed = 2.2f;

        [Header("下层 CargoUnitsBoard")]
        [Min(0.05f)] public float lowerLaunchInterval = 0.25f;
        [Range(2, 5)] public int lowerPegRows = 2;
        [Range(4, 10)] public int lowerPegCols = 7;
        [Min(1f)] public float lowerLaunchSpeed = 7.8f;

        [Header("物理稳定与上限保护")]
        [Min(5)] public int maxActiveBallsPerSide = 60;
        [Min(10)] public int maxQueuedBallsPerSide = 80;
        [Range(0.1f, 0.95f)] public float ballBounciness = 0.55f;
        [Min(0.01f)] public float stuckVelocityThreshold = 0.15f;
        [Min(0.1f)] public float stuckDurationSeconds = 0.8f;
        [Min(2f)] public float ballMaxLifetimeSeconds = 12f;
        [Min(0.1f)] public float stuckNudgeImpulse = 1.6f;
    }
}
```

Create `Assets/_Project/Scripts/Data/MatchSetupSO.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Data
{
    [CreateAssetMenu(menuName = "Arknights Plinko/Match Setup", fileName = "MatchSetup_")]
    public class MatchSetupSO : ScriptableObject
    {
        public FactionDefinitionSO leftFaction;
        public FactionDefinitionSO rightFaction;
        public PlinkoBoardConfigSO plinkoConfig;

        [Min(10f)] public float laneLength = 40f;
        [Min(10)] public int maxUnitsPerSide = 120;

        [Header("确定性随机（方便复盘调平衡）")]
        public bool useFixedSeed = false;
        public int randomSeed = 20261219;
    }
}
```

- [ ] **Step 4: Implement `MatchValidator.cs`**

Create `Assets/_Project/Scripts/Core/MatchValidator.cs`:

```csharp
using System.Collections.Generic;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Core
{
    public static class MatchValidator
    {
        public static bool Validate(MatchSetupSO setup, out List<string> errors)
        {
            errors = new List<string>();
            if (setup == null)
            {
                errors.Add("MatchSetupSO 不能为空。");
                return false;
            }

            if (setup.laneLength <= 0f)
            {
                errors.Add("战场长度 laneLength 必须大于 0。");
            }

            if (setup.maxUnitsPerSide <= 0)
            {
                errors.Add("单边最大同屏单位数 maxUnitsPerSide 必须大于 0。");
            }

            ValidatePlinkoConfig(setup.plinkoConfig, errors);
            ValidateFaction(setup.leftFaction, "左阵营", errors);
            ValidateFaction(setup.rightFaction, "右阵营", errors);

            return errors.Count == 0;
        }

        private static void ValidatePlinkoConfig(PlinkoBoardConfigSO config, List<string> errors)
        {
            if (config == null)
            {
                errors.Add("缺少 PlinkoBoardConfigSO 配置。");
                return;
            }

            if (config.upperSupplyInterval <= 0f) errors.Add("Plinko upperSupplyInterval 必须大于 0。");
            if (config.maxActiveBallsPerSide <= 0) errors.Add("Plinko maxActiveBallsPerSide 必须大于 0。");
            if (config.maxQueuedBallsPerSide <= 0) errors.Add("Plinko maxQueuedBallsPerSide 必须大于 0。");
            if (config.ballMaxLifetimeSeconds <= config.stuckDurationSeconds)
            {
                errors.Add("Plinko ballMaxLifetimeSeconds 必须大于 stuckDurationSeconds。");
            }
        }

        private static void ValidateFaction(FactionDefinitionSO faction, string label, List<string> errors)
        {
            if (faction == null)
            {
                errors.Add(label + " 未配置 FactionDefinitionSO。");
                return;
            }

            if (faction.baseMaxHp <= 0f)
            {
                errors.Add(label + "(" + faction.factionName + ") 基地血量必须大于 0。");
            }

            if (faction.factionSkill == null)
            {
                errors.Add(label + "(" + faction.factionName + ") 缺少阵营技能 FactionSkillSO。");
            }
            else if (faction.factionSkill.ballsRequired <= 0)
            {
                errors.Add(label + "(" + faction.factionName + ") 阵营技能所需球数必须大于 0。");
            }

            if (faction.roster == null || faction.roster.Length != 4)
            {
                errors.Add(label + "(" + faction.factionName + ") 兵种编队 roster 长度必须严格为 4。");
                return;
            }

            for (int i = 0; i < faction.roster.Length; i++)
            {
                UnitDefinitionSO unit = faction.roster[i];
                if (unit == null)
                {
                    errors.Add(label + " 第 " + (i + 1) + " 槽位兵种为空。");
                    continue;
                }

                if (unit.maxHp <= 0f) errors.Add(unit.displayName + " maxHp 必须大于 0。");
                if (unit.attackInterval <= 0.1f) errors.Add(unit.displayName + " attackInterval 必须大于 0.1 秒。");
                if (unit.attackRange <= 0f) errors.Add(unit.displayName + " attackRange 必须大于 0。");
                if (unit.plinkoBallCost < 1) errors.Add(unit.displayName + " plinkoBallCost 必须 >= 1。");
                if (unit.maxTargets < 1) errors.Add(unit.displayName + " maxTargets 必须 >= 1。");
                if (unit.visualScale <= 0f) errors.Add(unit.displayName + " visualScale 必须大于 0。");
            }
        }
    }
}
```

- [ ] **Step 5: Run EditMode tests to verify pass**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter MatchValidatorTests -testResults "d:\Arknights Idea\Logs\editmode-t2.xml" -logFile "d:\Arknights Idea\Logs\editmode-t2.log"
```
Expected: PASS (3 tests passed).

- [ ] **Step 6: Checkpoint / Commit**

```bash
git add Assets/_Project/Scripts/Data Assets/_Project/Scripts/Core/MatchValidator.cs Assets/_Project/Tests/EditMode/MatchValidatorTests.cs
git commit -m "feat(data): add ScriptableObject configs and MatchValidator"
```

---

### Task 3: 核心事件总线、时间倍速与确定性随机（`ArknightsPlinko.Core`）

**Files:**
- Create: `Assets/_Project/Scripts/Core/MatchEvents.cs`
- Create: `Assets/_Project/Scripts/Core/MatchEventBus.cs`
- Create: `Assets/_Project/Scripts/Core/TimeScaleController.cs`
- Create: `Assets/_Project/Scripts/Core/DeterministicRng.cs`
- Test: `Assets/_Project/Tests/EditMode/CoreInfrastructureTests.cs`

**Interfaces:**
- Consumes: `ArknightsPlinko.Data` (`FactionSide`, `UnitDefinitionSO`)
- Produces:
  - Events in `MatchEvents.cs`: `SkillBallScoredEvent`, `UnitChargeChangedEvent`, `UnitSpawnRequestedEvent`, `UnitSpawnedEvent`, `UnitDamagedEvent`, `UnitDiedEvent`, `BaseDamagedEvent`, `FactionSkillStateChangedEvent`, `MatchEndedEvent`
  - `MatchEventBus`: `Subscribe<T>(Action<T>)`, `Unsubscribe<T>(Action<T>)`, `Publish<T>(T)`, `Clear()`
  - `TimeScaleController`: `SetScale(float scale)` (`0f`, `1f`, `2f`, `4f`), `CurrentScale`, `Reset()`
  - `DeterministicRng`: `DeterministicRng(int seed)`, `NextFloat(float min, float max)`, `NextRange(int minInclusive, int maxExclusive)`

- [ ] **Step 1: Write the failing EditMode tests for Core infrastructure**

Create `Assets/_Project/Tests/EditMode/CoreInfrastructureTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Tests.EditMode
{
    public class CoreInfrastructureTests
    {
        [TearDown]
        public void TearDown()
        {
            TimeScaleController.ResetGlobalTime();
        }

        [Test]
        public void EventBus_PublishDeliversToSubscribersAndStopsAfterUnsubscribe()
        {
            MatchEventBus bus = new MatchEventBus();
            int count = 0;
            FactionSide lastSide = FactionSide.Right;

            void Handler(SkillBallScoredEvent evt)
            {
                count++;
                lastSide = evt.Side;
            }

            bus.Subscribe<SkillBallScoredEvent>(Handler);
            bus.Publish(new SkillBallScoredEvent(FactionSide.Left));
            Assert.AreEqual(1, count);
            Assert.AreEqual(FactionSide.Left, lastSide);

            bus.Unsubscribe<SkillBallScoredEvent>(Handler);
            bus.Publish(new SkillBallScoredEvent(FactionSide.Right));
            Assert.AreEqual(1, count);
        }

        [Test]
        public void TimeScaleController_FourXSpeedKeepsFixedDeltaTimeConstantAndScalesMaxDelta()
        {
            TimeScaleController controller = new TimeScaleController();
            controller.SetScale(4f);

            Assert.AreEqual(4f, controller.CurrentScale, 0.0001f);
            Assert.AreEqual(4f, Time.timeScale, 0.0001f);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
            Assert.AreEqual(0.24f, Time.maximumDeltaTime, 0.0001f);

            controller.SetScale(0f);
            Assert.AreEqual(0f, Time.timeScale, 0.0001f);
            Assert.AreEqual(0.02f, Time.fixedDeltaTime, 0.0001f);
        }

        [Test]
        public void DeterministicRng_SameSeedProducesIdenticalSequence()
        {
            DeterministicRng a = new DeterministicRng(12345);
            DeterministicRng b = new DeterministicRng(12345);

            for (int i = 0; i < 16; i++)
            {
                Assert.AreEqual(a.NextFloat(-1f, 1f), b.NextFloat(-1f, 1f), 0.00001f);
            }
        }
    }
}
```

- [ ] **Step 2: Run EditMode tests to verify failure**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter CoreInfrastructureTests -testResults "d:\Arknights Idea\Logs\editmode-t3.xml" -logFile "d:\Arknights Idea\Logs\editmode-t3.log"
```
Expected: FAIL (missing `MatchEventBus`, `TimeScaleController`, `DeterministicRng`).

- [ ] **Step 3: Implement `MatchEvents.cs`, `MatchEventBus.cs`, `TimeScaleController.cs`, `DeterministicRng.cs`**

Create `Assets/_Project/Scripts/Core/MatchEvents.cs`:
```csharp
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Core
{
    public readonly struct SkillBallScoredEvent
    {
        public readonly FactionSide Side;
        public SkillBallScoredEvent(FactionSide side) { Side = side; }
    }

    public readonly struct UnitChargeChangedEvent
    {
        public readonly FactionSide Side;
        public readonly int SlotIndex;
        public readonly int CurrentBalls;
        public readonly int CostBalls;
        public readonly bool IsLocked;
        public readonly float UnlockProgress;

        public UnitChargeChangedEvent(FactionSide side, int slotIndex, int currentBalls, int costBalls, bool isLocked, float unlockProgress)
        {
            Side = side;
            SlotIndex = slotIndex;
            CurrentBalls = currentBalls;
            CostBalls = costBalls;
            IsLocked = isLocked;
            UnlockProgress = unlockProgress;
        }
    }

    public readonly struct UnitSpawnRequestedEvent
    {
        public readonly FactionSide Side;
        public readonly UnitDefinitionSO Definition;

        public UnitSpawnRequestedEvent(FactionSide side, UnitDefinitionSO definition)
        {
            Side = side;
            Definition = definition;
        }
    }

    public readonly struct UnitSpawnedEvent
    {
        public readonly int UnitId;
        public readonly FactionSide Side;
        public readonly UnitDefinitionSO Definition;
        public readonly float X;
        public readonly float VisualYOffset;

        public UnitSpawnedEvent(int unitId, FactionSide side, UnitDefinitionSO definition, float x, float visualYOffset)
        {
            UnitId = unitId;
            Side = side;
            Definition = definition;
            X = x;
            VisualYOffset = visualYOffset;
        }
    }

    public readonly struct UnitDamagedEvent
    {
        public readonly int UnitId;
        public readonly FactionSide VictimSide;
        public readonly float DamageDealt;
        public readonly float ShieldAbsorbed;
        public readonly float X;
        public readonly float VisualYOffset;

        public UnitDamagedEvent(int unitId, FactionSide victimSide, float damageDealt, float shieldAbsorbed, float x, float visualYOffset)
        {
            UnitId = unitId;
            VictimSide = victimSide;
            DamageDealt = damageDealt;
            ShieldAbsorbed = shieldAbsorbed;
            X = x;
            VisualYOffset = visualYOffset;
        }
    }

    public readonly struct UnitDiedEvent
    {
        public readonly int UnitId;
        public readonly FactionSide Side;

        public UnitDiedEvent(int unitId, FactionSide side)
        {
            UnitId = unitId;
            Side = side;
        }
    }

    public readonly struct BaseDamagedEvent
    {
        public readonly FactionSide Side;
        public readonly float CurrentHp;
        public readonly float MaxHp;
        public readonly float DamageDealt;

        public BaseDamagedEvent(FactionSide side, float currentHp, float maxHp, float damageDealt)
        {
            Side = side;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            DamageDealt = damageDealt;
        }
    }

    public readonly struct FactionSkillStateChangedEvent
    {
        public readonly FactionSide Side;
        public readonly int CurrentCharge;
        public readonly int RequiredCharge;
        public readonly float StackPercent;
        public readonly bool IsActive;
        public readonly float RemainingSeconds;

        public FactionSkillStateChangedEvent(FactionSide side, int currentCharge, int requiredCharge, float stackPercent, bool isActive, float remainingSeconds)
        {
            Side = side;
            CurrentCharge = currentCharge;
            RequiredCharge = requiredCharge;
            StackPercent = stackPercent;
            IsActive = isActive;
            RemainingSeconds = remainingSeconds;
        }
    }

    public readonly struct MatchEndedEvent
    {
        public readonly FactionSide Winner;
        public MatchEndedEvent(FactionSide winner) { Winner = winner; }
    }
}
```

Create `Assets/_Project/Scripts/Core/MatchEventBus.cs`:
```csharp
using System;
using System.Collections.Generic;

namespace ArknightsPlinko.Core
{
    public sealed class MatchEventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        public void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            Type type = typeof(T);
            if (!_handlers.TryGetValue(type, out List<Delegate> list))
            {
                list = new List<Delegate>();
                _handlers[type] = list;
            }

            if (!list.Contains(handler))
            {
                list.Add(handler);
            }
        }

        public void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            if (_handlers.TryGetValue(typeof(T), out List<Delegate> list))
            {
                list.Remove(handler);
            }
        }

        public void Publish<T>(T evt) where T : struct
        {
            if (!_handlers.TryGetValue(typeof(T), out List<Delegate> list) || list.Count == 0)
            {
                return;
            }

            Delegate[] snapshot = list.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                ((Action<T>)snapshot[i]).Invoke(evt);
            }
        }

        public void Clear()
        {
            _handlers.Clear();
        }
    }
}
```

Create `Assets/_Project/Scripts/Core/TimeScaleController.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Core
{
    public sealed class TimeScaleController
    {
        public const float BaseFixedDeltaTime = 0.02f;
        public const float BaseMaxDeltaTime = 0.06f;

        public float CurrentScale { get; private set; } = 1f;

        public void SetScale(float scale)
        {
            float clamped = Mathf.Clamp(scale, 0f, 4f);
            CurrentScale = clamped;
            Time.timeScale = clamped;
            Time.fixedDeltaTime = BaseFixedDeltaTime;
            Time.maximumDeltaTime = BaseMaxDeltaTime * Mathf.Max(1f, clamped);
        }

        public void Reset()
        {
            SetScale(1f);
        }

        public static void ResetGlobalTime()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = BaseFixedDeltaTime;
            Time.maximumDeltaTime = BaseMaxDeltaTime;
        }
    }
}
```

Create `Assets/_Project/Scripts/Core/DeterministicRng.cs`:
```csharp
using System;

namespace ArknightsPlinko.Core
{
    public sealed class DeterministicRng
    {
        private readonly Random _random;

        public DeterministicRng(int seed)
        {
            _random = new Random(seed);
        }

        public float NextFloat(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }

        public int NextRange(int minInclusive, int maxExclusive)
        {
            return _random.Next(minInclusive, maxExclusive);
        }
    }
}
```

- [ ] **Step 4: Run EditMode tests to verify pass**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter CoreInfrastructureTests -testResults "d:\Arknights Idea\Logs\editmode-t3.xml" -logFile "d:\Arknights Idea\Logs\editmode-t3.log"
```
Expected: PASS (3 tests passed).

- [ ] **Step 5: Checkpoint / Commit**

```bash
git add Assets/_Project/Scripts/Core Assets/_Project/Tests/EditMode/CoreInfrastructureTests.cs
git commit -m "feat(core): add typed event bus, time scale controller, and deterministic rng"
```

---

### Task 4: 纯 C# 横版战斗模拟核心（`ArknightsPlinko.Battle`）

**Files:**
- Create: `Assets/_Project/Scripts/Battle/IDamageable.cs`
- Create: `Assets/_Project/Scripts/Battle/BattleUnitState.cs`
- Create: `Assets/_Project/Scripts/Battle/BaseTowerState.cs`
- Create: `Assets/_Project/Scripts/Battle/ProjectileState.cs`
- Create: `Assets/_Project/Scripts/Battle/FactionSkillController.cs`
- Create: `Assets/_Project/Scripts/Battle/BattleSimulation.cs`
- Test: `Assets/_Project/Tests/EditMode/BattleSimulationTests.cs`

**Interfaces:**
- Consumes: `ArknightsPlinko.Data`, `ArknightsPlinko.Core` (`MatchEventBus`, `DeterministicRng`, all `MatchEvents`)
- Produces:
  - `IDamageable`: `FactionSide Side`, `float X`, `bool IsAlive`, `DamageResult ApplyDamage(float rawDamage)`, `void ApplyKnockback(float pushDelta, float laneLength)`
  - `UnitActionPhase`: `Move`, `Windup`, `Cooldown`, `Dead`
  - `BattleUnitState`: read-only inspection properties (`UnitId`, `Side`, `Definition`, `X`, `VisualYOffset`, `CurrentHp`, `MaxHp`, `CurrentShield`, `MaxShield`, `Phase`, `AttackCycleId`, `WindupSeconds`)
  - `ProjectileState`: `ProjectileId`, `Side`, `X`, `TargetX`, `VisualYOffset`, `Damage`, `KnockbackForce`, `TargetUnitId`, `IsAlive`
  - `FactionSkillController`: `Tick(float dt)`, `AddSkillBall()`, `AttackMultiplier`, `MoveSpeedMultiplier`, `IsActive`, `CurrentCharge`, `StackPercent`, `RemainingSeconds`
  - `BattleSimulation`: `BattleSimulation(MatchSetupSO setup, MatchEventBus bus, DeterministicRng rng)`, `void Tick(float dt)`, `void EnqueueSpawn(FactionSide side, UnitDefinitionSO def, float? customWindupSeconds = null)`, `void Dispose()`, read-only collections `Units`, `Projectiles`, `LeftBase`, `RightBase`, `LeftSkill`, `RightSkill`, `IsEnded`

- [ ] **Step 1: Write the failing EditMode unit tests covering all 5 battle spec suites**

Create `Assets/_Project/Tests/EditMode/BattleSimulationTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Tests.EditMode
{
    public class BattleSimulationTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
        }

        [Test]
        public void ShieldTank_DamageAbsorbedByShieldFirstThenOverflowsToHp()
        {
            UnitDefinitionSO tankDef = CreateUnit("tank", UnitArchetype.ShieldTank, 500f, 100f, 10f, 2f, 1.5f, 1, 1f, 0f, 0.5f, 0f);
            BattleUnitState tank = new BattleUnitState(1, FactionSide.Left, tankDef, 5f, 0f, 0.8f);

            DamageResult first = tank.ApplyDamage(60f);
            Assert.AreEqual(60f, first.ShieldAbsorbed, 0.001f);
            Assert.AreEqual(0f, first.HpDamage, 0.001f);
            Assert.AreEqual(40f, tank.CurrentShield, 0.001f);
            Assert.AreEqual(500f, tank.CurrentHp, 0.001f);

            DamageResult second = tank.ApplyDamage(70f);
            Assert.AreEqual(40f, second.ShieldAbsorbed, 0.001f);
            Assert.AreEqual(30f, second.HpDamage, 0.001f);
            Assert.AreEqual(0f, tank.CurrentShield, 0.001f);
            Assert.AreEqual(470f, tank.CurrentHp, 0.001f);
        }

        [Test]
        public void MeleeMultiTargetAndKnockback_HitsNearestNAndClampsWithinLane()
        {
            MatchSetupSO setup = CreateMatchSetup(20f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(7));

            UnitDefinitionSO boss = CreateUnit("boss", UnitArchetype.Boss, 2000f, 0f, 100f, 1f, 4f, 2, 10f, 5f, 0f, 0f);
            UnitDefinitionSO grunt = CreateUnit("grunt", UnitArchetype.Melee, 500f, 0f, 1f, 5f, 1f, 1, 0f, 0f, 0.5f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, boss);
            sim.EnqueueSpawn(FactionSide.Right, grunt);
            sim.EnqueueSpawn(FactionSide.Right, grunt);
            sim.EnqueueSpawn(FactionSide.Right, grunt);

            // Step until boss reaches right side (x=20) and lands one attack
            for (int i = 0; i < 150; i++)
            {
                sim.Tick(0.02f);
            }

            int damagedCount = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                BattleUnitState u = sim.Units[i];
                if (u.Side == FactionSide.Right)
                {
                    Assert.LessOrEqual(u.X, 20f, "Knockback must clamp within laneLength.");
                    Assert.GreaterOrEqual(u.X, 0f);
                    if (u.CurrentHp < 500f) damagedCount++;
                }
            }

            Assert.AreEqual(2, damagedCount, "maxTargets=2 must damage only 2 of the 3 stacked targets.");
            sim.Dispose();
        }

        [Test]
        public void RangedUnit_SpawnsProjectileThatTravelsAndDamagesOnArrival()
        {
            MatchSetupSO setup = CreateMatchSetup(15f, 2500f);
            MatchEventBus bus = new MatchEventBus();
            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(11));

            UnitDefinitionSO sniper = CreateUnit("sniper", UnitArchetype.Ranged, 200f, 0f, 50f, 1f, 20f, 1, 0f, 0f, 0f, 10f);
            UnitDefinitionSO dummy = CreateUnit("dummy", UnitArchetype.Melee, 300f, 0f, 0f, 5f, 1f, 1, 0f, 0f, 0f, 0f);

            sim.EnqueueSpawn(FactionSide.Left, sniper);
            sim.EnqueueSpawn(FactionSide.Right, dummy);

            // Advance just past windup (0.4s) so projectile spawns but hasn't crossed 15 units yet (needs 1.5s flight)
            for (int i = 0; i < 25; i++) sim.Tick(0.02f);
            Assert.GreaterOrEqual(sim.Projectiles.Count, 1, "Projectile should be in flight.");
            Assert.AreEqual(300f, sim.Units[1].CurrentHp, 0.001f, "Target must not take instant damage before projectile arrives.");

            // Advance 1.6s more so projectile hits
            for (int i = 0; i < 80; i++) sim.Tick(0.02f);
            Assert.Less(sim.Units[1].CurrentHp, 300f, "Target must take damage upon projectile impact.");
            sim.Dispose();
        }

        [Test]
        public void FactionSkill_TenSkillBallsStackAndActivateBuffThenExpire()
        {
            MatchEventBus bus = new MatchEventBus();
            StatBuffFactionSkillSO skill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            skill.ballsRequired = 10;
            skill.stackPercentPerBall = 2f;
            skill.baseDurationSeconds = 5f;
            skill.baseAttackBonusPercent = 20f;
            skill.stackToAttackRatio = 0.5f;
            skill.stackToDurationRatio = 1.0f;
            skill.moveSpeedBonusPercent = 15f;

            FactionSkillController ctrl = new FactionSkillController(FactionSide.Left, skill, bus);

            for (int i = 0; i < 9; i++)
            {
                ctrl.AddSkillBall();
                Assert.IsFalse(ctrl.IsActive);
            }

            ctrl.AddSkillBall();
            Assert.IsTrue(ctrl.IsActive);
            Assert.AreEqual(0, ctrl.CurrentCharge);
            Assert.AreEqual(20f, ctrl.StackPercent, 0.001f);
            // Attack mult = 1 + (20 + 20 * 0.5)/100 = 1.30; Duration = 5 * (1 + 0.2) = 6.0s
            Assert.AreEqual(1.30f, ctrl.AttackMultiplier, 0.001f);
            Assert.AreEqual(1.15f, ctrl.MoveSpeedMultiplier, 0.001f);
            Assert.AreEqual(6.0f, ctrl.RemainingSeconds, 0.001f);

            ctrl.Tick(6.1f);
            Assert.IsFalse(ctrl.IsActive);
            Assert.AreEqual(1f, ctrl.AttackMultiplier, 0.001f);
            Assert.AreEqual(1f, ctrl.MoveSpeedMultiplier, 0.001f);
        }

        [Test]
        public void BaseTowerDefeat_EmitsMatchEndedAndFreezesFurtherDamage()
        {
            MatchSetupSO setup = CreateMatchSetup(6f, 100f);
            MatchEventBus bus = new MatchEventBus();
            bool ended = false;
            FactionSide winner = FactionSide.Right;
            bus.Subscribe<MatchEndedEvent>(e => { ended = true; winner = e.Winner; });

            BattleSimulation sim = new BattleSimulation(setup, bus, new DeterministicRng(3));
            UnitDefinitionSO siege = CreateUnit("siege", UnitArchetype.Boss, 500f, 0f, 120f, 1f, 3f, 1, 5f, 0f, 0f, 0f);
            sim.EnqueueSpawn(FactionSide.Left, siege);

            for (int i = 0; i < 200; i++)
            {
                sim.Tick(0.02f);
            }

            Assert.IsTrue(ended);
            Assert.IsTrue(sim.IsEnded);
            Assert.AreEqual(FactionSide.Left, winner);
            Assert.AreEqual(0f, sim.RightBase.CurrentHp, 0.001f);
            sim.Dispose();
        }

        private MatchSetupSO CreateMatchSetup(float laneLength, float baseHp)
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.laneLength = laneLength;
            setup.maxUnitsPerSide = 120;
            setup.leftFaction = CreateMinimalFaction("L", baseHp);
            setup.rightFaction = CreateMinimalFaction("R", baseHp);
            setup.plinkoConfig = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            return setup;
        }

        private FactionDefinitionSO CreateMinimalFaction(string id, float baseHp)
        {
            FactionDefinitionSO f = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            f.factionId = id;
            f.factionName = id;
            f.baseMaxHp = baseHp;
            f.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            f.roster = new UnitDefinitionSO[4];
            for (int i = 0; i < 4; i++)
            {
                f.roster[i] = CreateUnit(id + i, (UnitArchetype)i, 100f, 0f, 10f, 2f, 1.5f, 1, 1f, 0f, 0f, 0f);
            }
            return f;
        }

        private UnitDefinitionSO CreateUnit(string id, UnitArchetype arch, float hp, float shield, float atk, float interval, float range, int targets, float speed, float kb, float kbRes, float projSpeed)
        {
            UnitDefinitionSO u = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
            u.unitId = id;
            u.displayName = id;
            u.archetype = arch;
            u.maxHp = hp;
            u.initialShield = shield;
            u.attackDamage = atk;
            u.attackInterval = interval;
            u.attackWindupRatio = 0.4f;
            u.attackRange = range;
            u.maxTargets = targets;
            u.moveSpeed = speed;
            u.knockbackForce = kb;
            u.knockbackResist = kbRes;
            u.projectileSpeed = projSpeed;
            u.visualScale = 1f;
            return u;
        }

        private T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }
    }
}
```

- [ ] **Step 2: Run EditMode tests to confirm failure**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter BattleSimulationTests -testResults "d:\Arknights Idea\Logs\editmode-t4.xml" -logFile "d:\Arknights Idea\Logs\editmode-t4.log"
```
Expected: FAIL (Battle namespace classes not yet implemented).

- [ ] **Step 3: Implement `IDamageable.cs`, `BattleUnitState.cs`, `BaseTowerState.cs`, `ProjectileState.cs`, `FactionSkillController.cs`, `BattleSimulation.cs`**

Create `Assets/_Project/Scripts/Battle/IDamageable.cs`:
```csharp
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public readonly struct DamageResult
    {
        public readonly float HpDamage;
        public readonly float ShieldAbsorbed;
        public readonly bool Killed;

        public DamageResult(float hpDamage, float shieldAbsorbed, bool killed)
        {
            HpDamage = hpDamage;
            ShieldAbsorbed = shieldAbsorbed;
            Killed = killed;
        }
    }

    public interface IDamageable
    {
        FactionSide Side { get; }
        float X { get; }
        bool IsAlive { get; }
        DamageResult ApplyDamage(float rawDamage);
        void ApplyKnockback(float signedPushDelta, float laneLength);
    }
}
```

Create `Assets/_Project/Scripts/Battle/BattleUnitState.cs`:
```csharp
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public enum UnitActionPhase
    {
        Move = 0,
        Windup = 1,
        Cooldown = 2,
        Dead = 3
    }

    public sealed class BattleUnitState : IDamageable
    {
        public int UnitId { get; }
        public FactionSide Side { get; }
        public UnitDefinitionSO Definition { get; }
        public float X { get; private set; }
        public float VisualYOffset { get; }
        public float MaxHp { get; }
        public float CurrentHp { get; private set; }
        public float MaxShield { get; }
        public float CurrentShield { get; private set; }
        public UnitActionPhase Phase { get; private set; } = UnitActionPhase.Move;
        public float PhaseTimer { get; private set; }
        public float WindupSeconds { get; }
        public float CooldownSeconds { get; }
        public int AttackCycleId { get; private set; }
        public float DeathElapsed { get; private set; }
        public bool IsAlive => Phase != UnitActionPhase.Dead && CurrentHp > 0f;
        public int ForwardDirection => Side == FactionSide.Left ? 1 : -1;

        public BattleUnitState(int unitId, FactionSide side, UnitDefinitionSO definition, float startX, float visualYOffset, float windupSeconds)
        {
            UnitId = unitId;
            Side = side;
            Definition = definition;
            X = startX;
            VisualYOffset = visualYOffset;
            MaxHp = definition.maxHp;
            CurrentHp = definition.maxHp;
            MaxShield = definition.initialShield;
            CurrentShield = definition.initialShield;

            float clampedWindup = Mathf.Clamp(windupSeconds, 0.05f, Mathf.Max(0.05f, definition.attackInterval - 0.05f));
            WindupSeconds = clampedWindup;
            CooldownSeconds = Mathf.Max(0.05f, definition.attackInterval - clampedWindup);
        }

        public void MoveForward(float speedMultiplier, float dt, float laneLength)
        {
            if (!IsAlive) return;
            Phase = UnitActionPhase.Move;
            X = Mathf.Clamp(X + ForwardDirection * Definition.moveSpeed * speedMultiplier * dt, 0f, laneLength);
        }

        public void BeginWindup()
        {
            if (!IsAlive) return;
            Phase = UnitActionPhase.Windup;
            PhaseTimer = 0f;
            AttackCycleId++;
        }

        public bool AdvanceWindup(float dt)
        {
            PhaseTimer += dt;
            if (PhaseTimer >= WindupSeconds)
            {
                Phase = UnitActionPhase.Cooldown;
                PhaseTimer = 0f;
                return true;
            }
            return false;
        }

        public bool AdvanceCooldown(float dt)
        {
            PhaseTimer += dt;
            if (PhaseTimer >= CooldownSeconds)
            {
                PhaseTimer = 0f;
                return true;
            }
            return false;
        }

        public void AdvanceDeath(float dt)
        {
            DeathElapsed += dt;
        }

        public DamageResult ApplyDamage(float rawDamage)
        {
            if (!IsAlive || rawDamage <= 0f)
            {
                return new DamageResult(0f, 0f, false);
            }

            float shieldAbsorbed = Mathf.Min(CurrentShield, rawDamage);
            CurrentShield -= shieldAbsorbed;
            float remaining = rawDamage - shieldAbsorbed;

            float hpLoss = Mathf.Min(CurrentHp, remaining);
            CurrentHp -= hpLoss;

            bool killed = CurrentHp <= 0f;
            if (killed)
            {
                CurrentHp = 0f;
                Phase = UnitActionPhase.Dead;
                DeathElapsed = 0f;
            }

            return new DamageResult(hpLoss, shieldAbsorbed, killed);
        }

        public void ApplyKnockback(float signedPushDelta, float laneLength)
        {
            if (!IsAlive) return;
            float effective = signedPushDelta * (1f - Mathf.Clamp01(Definition.knockbackResist));
            X = Mathf.Clamp(X + effective, 0f, laneLength);
        }
    }
}
```

Create `Assets/_Project/Scripts/Battle/BaseTowerState.cs`:
```csharp
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class BaseTowerState : IDamageable
    {
        public FactionSide Side { get; }
        public float X { get; }
        public float MaxHp { get; }
        public float CurrentHp { get; private set; }
        public bool IsAlive => CurrentHp > 0f;

        public BaseTowerState(FactionSide side, float x, float maxHp)
        {
            Side = side;
            X = x;
            MaxHp = maxHp;
            CurrentHp = maxHp;
        }

        public DamageResult ApplyDamage(float rawDamage)
        {
            if (!IsAlive || rawDamage <= 0f)
            {
                return new DamageResult(0f, 0f, false);
            }

            float loss = Mathf.Min(CurrentHp, rawDamage);
            CurrentHp -= loss;
            bool killed = CurrentHp <= 0f;
            if (killed) CurrentHp = 0f;
            return new DamageResult(loss, 0f, killed);
        }

        public void ApplyKnockback(float signedPushDelta, float laneLength)
        {
            // 基地免疫击退
        }
    }
}
```

Create `Assets/_Project/Scripts/Battle/ProjectileState.cs`:
```csharp
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class ProjectileState
    {
        public int ProjectileId { get; }
        public FactionSide Side { get; }
        public float X { get; private set; }
        public float TargetX { get; }
        public float VisualYOffset { get; }
        public float Speed { get; }
        public float Damage { get; }
        public float KnockbackForce { get; }
        public int TargetUnitId { get; }
        public bool TargetsBase { get; }
        public bool IsAlive { get; private set; } = true;
        public int Direction => Side == FactionSide.Left ? 1 : -1;

        public ProjectileState(int id, FactionSide side, float startX, float targetX, float visualYOffset, float speed, float damage, float knockbackForce, int targetUnitId, bool targetsBase)
        {
            ProjectileId = id;
            Side = side;
            X = startX;
            TargetX = targetX;
            VisualYOffset = visualYOffset;
            Speed = Mathf.Max(0.5f, speed);
            Damage = damage;
            KnockbackForce = knockbackForce;
            TargetUnitId = targetUnitId;
            TargetsBase = targetsBase;
        }

        public bool Advance(float dt)
        {
            if (!IsAlive) return false;
            float step = Speed * dt;
            float dist = Mathf.Abs(TargetX - X);
            if (step >= dist)
            {
                X = TargetX;
                IsAlive = false;
                return true;
            }

            X += Mathf.Sign(TargetX - X) * step;
            return false;
        }
    }
}
```

Create `Assets/_Project/Scripts/Battle/FactionSkillController.cs`:
```csharp
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class FactionSkillController
    {
        private readonly FactionSide _side;
        private readonly FactionSkillSO _skill;
        private readonly MatchEventBus _bus;

        public int CurrentCharge { get; private set; }
        public int RequiredCharge => _skill.ballsRequired;
        public float StackPercent { get; private set; }
        public bool IsActive { get; private set; }
        public float RemainingSeconds { get; private set; }
        public float AttackMultiplier { get; private set; } = 1f;
        public float MoveSpeedMultiplier { get; private set; } = 1f;

        public FactionSkillController(FactionSide side, FactionSkillSO skill, MatchEventBus bus)
        {
            _side = side;
            _skill = skill;
            _bus = bus;
            PublishState();
        }

        public void AddSkillBall()
        {
            StackPercent += _skill.stackPercentPerBall;
            CurrentCharge += 1;

            if (CurrentCharge >= _skill.ballsRequired)
            {
                CurrentCharge = 0;
                FactionSkillActivationResult result = _skill.EvaluateActivation(StackPercent);
                IsActive = true;
                RemainingSeconds = result.DurationSeconds;
                AttackMultiplier = result.AttackMultiplier;
                MoveSpeedMultiplier = result.MoveSpeedMultiplier;
            }

            PublishState();
        }

        public void Tick(float dt)
        {
            if (!IsActive) return;

            RemainingSeconds -= dt;
            if (RemainingSeconds <= 0f)
            {
                IsActive = false;
                RemainingSeconds = 0f;
                AttackMultiplier = 1f;
                MoveSpeedMultiplier = 1f;
            }

            PublishState();
        }

        private void PublishState()
        {
            _bus.Publish(new FactionSkillStateChangedEvent(
                _side,
                CurrentCharge,
                _skill.ballsRequired,
                StackPercent,
                IsActive,
                RemainingSeconds));
        }
    }
}
```

Create `Assets/_Project/Scripts/Battle/BattleSimulation.cs`:
```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Battle
{
    public sealed class BattleSimulation : IDisposable
    {
        private struct PendingSpawn
        {
            public FactionSide Side;
            public UnitDefinitionSO Definition;
            public float? CustomWindupSeconds;
        }

        private const float DeadUnitCleanupDelay = 0.75f;
        private const float ProjectileFallbackRadius = 0.5f;

        private readonly MatchSetupSO _setup;
        private readonly MatchEventBus _bus;
        private readonly DeterministicRng _rng;
        private readonly List<BattleUnitState> _units = new List<BattleUnitState>();
        private readonly List<ProjectileState> _projectiles = new List<ProjectileState>();
        private readonly Queue<PendingSpawn> _leftSpawnQueue = new Queue<PendingSpawn>();
        private readonly Queue<PendingSpawn> _rightSpawnQueue = new Queue<PendingSpawn>();
        private readonly List<BattleUnitState> _targetScratch = new List<BattleUnitState>();

        private int _nextUnitId = 1;
        private int _nextProjectileId = 1;

        public IReadOnlyList<BattleUnitState> Units => _units;
        public IReadOnlyList<ProjectileState> Projectiles => _projectiles;
        public BaseTowerState LeftBase { get; }
        public BaseTowerState RightBase { get; }
        public FactionSkillController LeftSkill { get; }
        public FactionSkillController RightSkill { get; }
        public float LaneLength => _setup.laneLength;
        public bool IsEnded { get; private set; }
        public FactionSide? Winner { get; private set; }

        public BattleSimulation(MatchSetupSO setup, MatchEventBus bus, DeterministicRng rng)
        {
            _setup = setup;
            _bus = bus;
            _rng = rng;

            LeftBase = new BaseTowerState(FactionSide.Left, 0f, setup.leftFaction.baseMaxHp);
            RightBase = new BaseTowerState(FactionSide.Right, setup.laneLength, setup.rightFaction.baseMaxHp);
            LeftSkill = new FactionSkillController(FactionSide.Left, setup.leftFaction.factionSkill, bus);
            RightSkill = new FactionSkillController(FactionSide.Right, setup.rightFaction.factionSkill, bus);

            _bus.Subscribe<SkillBallScoredEvent>(HandleSkillBallScored);
            _bus.Subscribe<UnitSpawnRequestedEvent>(HandleUnitSpawnRequested);
        }

        public void Dispose()
        {
            _bus.Unsubscribe<SkillBallScoredEvent>(HandleSkillBallScored);
            _bus.Unsubscribe<UnitSpawnRequestedEvent>(HandleUnitSpawnRequested);
        }

        public void EnqueueSpawn(FactionSide side, UnitDefinitionSO def, float? customWindupSeconds = null)
        {
            if (IsEnded || def == null) return;
            PendingSpawn item = new PendingSpawn { Side = side, Definition = def, CustomWindupSeconds = customWindupSeconds };
            if (side == FactionSide.Left) _leftSpawnQueue.Enqueue(item);
            else _rightSpawnQueue.Enqueue(item);
        }

        public void Tick(float dt)
        {
            if (IsEnded || dt <= 0f) return;

            LeftSkill.Tick(dt);
            RightSkill.Tick(dt);

            DrainSpawnQueue(FactionSide.Left, _leftSpawnQueue);
            DrainSpawnQueue(FactionSide.Right, _rightSpawnQueue);

            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState unit = _units[i];
                if (!unit.IsAlive)
                {
                    unit.AdvanceDeath(dt);
                    continue;
                }

                TickAliveUnit(unit, dt);
                if (IsEnded) return;
            }

            TickProjectiles(dt);
            CleanupExpiredDeadUnits();
        }

        private void HandleSkillBallScored(SkillBallScoredEvent evt)
        {
            if (IsEnded) return;
            if (evt.Side == FactionSide.Left) LeftSkill.AddSkillBall();
            else RightSkill.AddSkillBall();
        }

        private void HandleUnitSpawnRequested(UnitSpawnRequestedEvent evt)
        {
            EnqueueSpawn(evt.Side, evt.Definition);
        }

        private void DrainSpawnQueue(FactionSide side, Queue<PendingSpawn> queue)
        {
            int aliveCount = CountAliveUnits(side);
            while (queue.Count > 0 && aliveCount < _setup.maxUnitsPerSide)
            {
                PendingSpawn req = queue.Dequeue();
                float startX = side == FactionSide.Left ? 0.25f : (_setup.laneLength - 0.25f);
                float yOffset = _rng.NextFloat(-0.6f, 0.6f);
                float windup = req.CustomWindupSeconds ?? (req.Definition.attackInterval * req.Definition.attackWindupRatio);
                BattleUnitState unit = new BattleUnitState(_nextUnitId++, side, req.Definition, startX, yOffset, windup);
                _units.Add(unit);
                aliveCount++;

                _bus.Publish(new UnitSpawnedEvent(unit.UnitId, side, req.Definition, unit.X, unit.VisualYOffset));
            }
        }

        private void TickAliveUnit(BattleUnitState unit, float dt)
        {
            FactionSkillController skill = unit.Side == FactionSide.Left ? LeftSkill : RightSkill;

            switch (unit.Phase)
            {
                case UnitActionPhase.Move:
                    if (HasTargetInRange(unit))
                    {
                        unit.BeginWindup();
                    }
                    else
                    {
                        unit.MoveForward(skill.MoveSpeedMultiplier, dt, _setup.laneLength);
                    }
                    break;

                case UnitActionPhase.Windup:
                    if (unit.AdvanceWindup(dt))
                    {
                        ExecuteUnitAttack(unit, skill.AttackMultiplier);
                    }
                    break;

                case UnitActionPhase.Cooldown:
                    if (unit.AdvanceCooldown(dt))
                    {
                        if (HasTargetInRange(unit)) unit.BeginWindup();
                        else unit.MoveForward(skill.MoveSpeedMultiplier, 0f, _setup.laneLength);
                    }
                    break;
            }
        }

        private bool HasTargetInRange(BattleUnitState attacker)
        {
            float range = attacker.Definition.attackRange;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState candidate = _units[i];
                if (candidate.Side == attacker.Side || !candidate.IsAlive) continue;
                float signedDist = (candidate.X - attacker.X) * attacker.ForwardDirection;
                if (signedDist >= -0.35f && signedDist <= range) return true;
            }

            BaseTowerState enemyBase = attacker.Side == FactionSide.Left ? RightBase : LeftBase;
            float baseDist = (enemyBase.X - attacker.X) * attacker.ForwardDirection;
            return enemyBase.IsAlive && baseDist <= range;
        }

        private void ExecuteUnitAttack(BattleUnitState attacker, float attackMultiplier)
        {
            float damage = attacker.Definition.attackDamage * attackMultiplier;
            CollectNearestTargets(attacker, _targetScratch);

            if (_targetScratch.Count > 0)
            {
                if (attacker.Definition.archetype == UnitArchetype.Ranged && attacker.Definition.projectileSpeed > 0f)
                {
                    for (int i = 0; i < _targetScratch.Count; i++)
                    {
                        BattleUnitState t = _targetScratch[i];
                        _projectiles.Add(new ProjectileState(
                            _nextProjectileId++, attacker.Side, attacker.X, t.X, attacker.VisualYOffset,
                            attacker.Definition.projectileSpeed, damage, attacker.Definition.knockbackForce,
                            t.UnitId, false));
                    }
                }
                else
                {
                    for (int i = 0; i < _targetScratch.Count; i++)
                    {
                        ApplyHitToUnit(_targetScratch[i], damage, attacker.ForwardDirection * attacker.Definition.knockbackForce);
                    }
                }
                return;
            }

            BaseTowerState enemyBase = attacker.Side == FactionSide.Left ? RightBase : LeftBase;
            float baseDist = (enemyBase.X - attacker.X) * attacker.ForwardDirection;
            if (!enemyBase.IsAlive || baseDist > attacker.Definition.attackRange) return;

            if (attacker.Definition.archetype == UnitArchetype.Ranged && attacker.Definition.projectileSpeed > 0f)
            {
                _projectiles.Add(new ProjectileState(
                    _nextProjectileId++, attacker.Side, attacker.X, enemyBase.X, attacker.VisualYOffset,
                    attacker.Definition.projectileSpeed, damage, 0f, -1, true));
            }
            else
            {
                ApplyHitToBase(enemyBase, damage);
            }
        }

        private void CollectNearestTargets(BattleUnitState attacker, List<BattleUnitState> output)
        {
            output.Clear();
            float range = attacker.Definition.attackRange;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState c = _units[i];
                if (c.Side == attacker.Side || !c.IsAlive) continue;
                float signedDist = (c.X - attacker.X) * attacker.ForwardDirection;
                if (signedDist >= -0.35f && signedDist <= range)
                {
                    output.Add(c);
                }
            }

            output.Sort((a, b) =>
            {
                float da = Mathf.Abs(a.X - attacker.X);
                float db = Mathf.Abs(b.X - attacker.X);
                int cmp = da.CompareTo(db);
                return cmp != 0 ? cmp : a.UnitId.CompareTo(b.UnitId);
            });

            int max = attacker.Definition.maxTargets;
            if (output.Count > max)
            {
                output.RemoveRange(max, output.Count - max);
            }
        }

        private void TickProjectiles(float dt)
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                ProjectileState proj = _projectiles[i];
                if (!proj.Advance(dt)) continue;

                if (proj.TargetsBase)
                {
                    BaseTowerState enemyBase = proj.Side == FactionSide.Left ? RightBase : LeftBase;
                    ApplyHitToBase(enemyBase, proj.Damage);
                }
                else
                {
                    BattleUnitState victim = FindAliveUnitById(proj.TargetUnitId) ?? FindNearestEnemyNearX(proj.Side, proj.TargetX, ProjectileFallbackRadius);
                    if (victim != null)
                    {
                        ApplyHitToUnit(victim, proj.Damage, proj.Direction * proj.KnockbackForce);
                    }
                }

                _projectiles.RemoveAt(i);
                if (IsEnded) return;
            }
        }

        private void ApplyHitToUnit(BattleUnitState victim, float damage, float signedKnockback)
        {
            if (!victim.IsAlive) return;
            DamageResult res = victim.ApplyDamage(damage);
            victim.ApplyKnockback(signedKnockback, _setup.laneLength);

            _bus.Publish(new UnitDamagedEvent(victim.UnitId, victim.Side, res.HpDamage + res.ShieldAbsorbed, res.ShieldAbsorbed, victim.X, victim.VisualYOffset));
            if (res.Killed)
            {
                _bus.Publish(new UnitDiedEvent(victim.UnitId, victim.Side));
            }
        }

        private void ApplyHitToBase(BaseTowerState enemyBase, float damage)
        {
            if (!enemyBase.IsAlive) return;
            DamageResult res = enemyBase.ApplyDamage(damage);
            _bus.Publish(new BaseDamagedEvent(enemyBase.Side, enemyBase.CurrentHp, enemyBase.MaxHp, res.HpDamage));

            if (res.Killed)
            {
                IsEnded = true;
                Winner = enemyBase.Side == FactionSide.Left ? FactionSide.Right : FactionSide.Left;
                _bus.Publish(new MatchEndedEvent(Winner.Value));
            }
        }

        private BattleUnitState FindAliveUnitById(int id)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].UnitId == id && _units[i].IsAlive) return _units[i];
            }
            return null;
        }

        private BattleUnitState FindNearestEnemyNearX(FactionSide attackerSide, float x, float radius)
        {
            BattleUnitState best = null;
            float bestDist = radius;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnitState u = _units[i];
                if (u.Side == attackerSide || !u.IsAlive) continue;
                float d = Mathf.Abs(u.X - x);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = u;
                }
            }
            return best;
        }

        private int CountAliveUnits(FactionSide side)
        {
            int count = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].Side == side && _units[i].IsAlive) count++;
            }
            return count;
        }

        private void CleanupExpiredDeadUnits()
        {
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                if (!_units[i].IsAlive && _units[i].DeathElapsed >= DeadUnitCleanupDelay)
                {
                    _units.RemoveAt(i);
                }
            }
        }
    }
}
```

- [ ] **Step 4: Run EditMode tests to verify pass**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter BattleSimulationTests -testResults "d:\Arknights Idea\Logs\editmode-t4.xml" -logFile "d:\Arknights Idea\Logs\editmode-t4.log"
```
Expected: PASS (5 tests passed).

- [ ] **Step 5: Checkpoint / Commit**

```bash
git add Assets/_Project/Scripts/Battle Assets/_Project/Tests/EditMode/BattleSimulationTests.cs
git commit -m "feat(battle): implement pure C# 1D-lane combat engine and skill controller"
```

---

### Task 5: 上半屏双层弹珠物理系统（`ArknightsPlinko.Plinko`）

**Files:**
- Create: `Assets/_Project/Scripts/Plinko/PlinkoBallAgent.cs`
- Create: `Assets/_Project/Scripts/Plinko/PlinkoBallPool.cs`
- Create: `Assets/_Project/Scripts/Plinko/PlinkoSlotTrigger.cs`
- Create: `Assets/_Project/Scripts/Plinko/PlinkoSlotGate.cs`
- Create: `Assets/_Project/Scripts/Plinko/PlinkoBoardGenerator.cs`
- Create: `Assets/_Project/Scripts/Plinko/FactionPlinkoRig.cs`
- Test: `Assets/_Project/Tests/PlayMode/PlinkoSystemPlayModeTests.cs`

**Interfaces:**
- Consumes: `ArknightsPlinko.Data` (`FactionSide`, `PlinkoSlotType`, `FactionDefinitionSO`, `PlinkoBoardConfigSO`), `ArknightsPlinko.Core` (`MatchEventBus`, `DeterministicRng`, `SkillBallScoredEvent`, `UnitChargeChangedEvent`, `UnitSpawnRequestedEvent`)
- Produces:
  - `PlinkoBallAgent`: `Configure(bool isUpperBoard, PlinkoBoardConfigSO config, DeterministicRng rng, Action<PlinkoBallAgent, bool> onExpired)`, `Launch(Vector2 worldPos, Vector2 velocity)`
  - `PlinkoBallPool`: `Initialize(Transform parent, int ballLayer, Color tint, PhysicsMaterial2D bounceMat, int prewarmCount)`, `PlinkoBallAgent Rent()`, `void Return(PlinkoBallAgent ball)`, `int ActiveCount`, `int TotalCreatedCount`
  - `PlinkoSlotGate`: `Initialize(int slotIndex, float unlockAtSeconds, EdgeCollider2D blockerCollider, SpriteRenderer lockOverlay)`, `void UpdateUnlock(float elapsedSeconds)`, `bool IsLocked`, `float UnlockProgress`
  - `FactionPlinkoRig`: `Initialize(FactionSide side, FactionDefinitionSO faction, PlinkoBoardConfigSO config, MatchEventBus bus, DeterministicRng rng)`, `void SetRunning(bool running)`, `void ResetBoard()`, `void ForceSpawnUpperBall(Vector2 localPos, Vector2 velocity)`, `void ForceSpawnLowerBall(Vector2 localPos, Vector2 velocity)`, `PlinkoSlotGate GetUnitGate(int slotIndex)`, `int ActiveBallCount`, `int UpperQueuedCount`, `int LowerQueuedCount`, `int TotalPooledBalls`

- [ ] **Step 1: Write the failing PlayMode tests for the dual-layer Plinko system**

Create `Assets/_Project/Tests/PlayMode/PlinkoSystemPlayModeTests.cs`:

```csharp
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;

namespace ArknightsPlinko.Tests.PlayMode
{
    public class PlinkoSystemPlayModeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TimeScaleController.ResetGlobalTime();
            for (int i = 0; i < _cleanup.Count; i++)
            {
                if (_cleanup[i] != null) Object.Destroy(_cleanup[i]);
            }
            _cleanup.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator UpperSlots_RouteSkillSplitAndUnitBallsCorrectly()
        {
            MatchEventBus bus = new MatchEventBus();
            int skillScored = 0;
            bus.Subscribe<SkillBallScoredEvent>(_ => skillScored++);

            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO _);
            rig.SetRunning(true);

            // Drop directly into left-side SKILL slot (x = -2.2), SPLIT (x = 0), UNIT (x = +2.2) in upper board
            int initialUpperQueue = rig.UpperQueuedCount;
            rig.ForceSpawnUpperBall(new Vector2(-2.2f, 1.3f), Vector2.down * 4f);
            rig.ForceSpawnUpperBall(new Vector2(0.0f, 1.3f), Vector2.down * 4f);
            rig.ForceSpawnUpperBall(new Vector2(2.2f, 1.3f), Vector2.down * 4f);

            float waited = 0f;
            while (waited < 1.5f)
            {
                waited += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(skillScored, 1, "Ball dropped into SKILL slot must emit SkillBallScoredEvent.");
            Assert.GreaterOrEqual(rig.UpperQueuedCount, initialUpperQueue + cfg.splitMultiplier - 1, "SPLIT slot must refill upper queue.");
            Assert.GreaterOrEqual(rig.LowerQueuedCount + rig.ActiveBallCount, 1, "UNIT slot must feed lower CargoUnits queue.");
        }

        [UnityTest]
        public IEnumerator LowerUnitSlot_LockedGateBlocksUntilUnlockThenSpawnsAtCost()
        {
            MatchEventBus bus = new MatchEventBus();
            List<UnitSpawnRequestedEvent> spawns = new List<UnitSpawnRequestedEvent>();
            bus.Subscribe<UnitSpawnRequestedEvent>(e => spawns.Add(e));

            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO _, out FactionDefinitionSO faction);
            // Tier 1 (slot 0) unlocked at 0s cost=1; Tier 4 (slot 3) locked until 0.4s cost=1
            faction.roster[0].unlockAtSeconds = 0f;
            faction.roster[0].plinkoBallCost = 1;
            faction.roster[3].unlockAtSeconds = 0.4f;
            faction.roster[3].plinkoBallCost = 1;
            rig.ResetBoard();
            rig.SetRunning(true);

            Assert.IsTrue(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must start locked.");

            // Wait past 0.5s unlock time
            float t = 0f;
            while (t < 0.55f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsFalse(rig.GetUnitGate(3).IsLocked, "Tier 4 gate must unlock after unlockAtSeconds.");

            // Drop directly above unlocked Tier 4 slot (outermost left in lower board: x = -2.475, y = -2.1)
            rig.ForceSpawnLowerBall(new Vector2(-2.475f, -2.1f), Vector2.down * 5f);

            t = 0f;
            while (t < 1.0f && spawns.Count == 0)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(spawns.Count, 1, "Unlocked slot reaching cost must emit UnitSpawnRequestedEvent.");
        }

        [UnityTest]
        public IEnumerator AntiStuckWatchdog_NudgesStationaryBallAndPoolReusesWithoutGrowth()
        {
            MatchEventBus bus = new MatchEventBus();
            FactionPlinkoRig rig = CreateTestRig(bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO _);
            cfg.stuckDurationSeconds = 0.25f;
            cfg.stuckVelocityThreshold = 0.2f;
            cfg.ballMaxLifetimeSeconds = 1.0f;
            rig.ResetBoard();
            rig.SetRunning(true);

            int createdBefore = rig.TotalPooledBalls;
            // Create a flat ledge right under a ball to hold it stationary until watchdog nudges it
            GameObject shelf = Track(new GameObject("TempShelf"));
            shelf.layer = 8;
            shelf.transform.position = rig.transform.position + new Vector3(0f, 2.2f, 0f);
            BoxCollider2D col = shelf.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.8f, 0.1f);

            rig.ForceSpawnUpperBall(new Vector2(0f, 2.45f), Vector2.zero);

            float t = 0f;
            while (t < 1.3f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            Assert.AreEqual(createdBefore, rig.TotalPooledBalls, "Pool must reuse prewarmed balls without allocating new GameObjects.");
        }

        private FactionPlinkoRig CreateTestRig(MatchEventBus bus, out PlinkoBoardConfigSO cfg, out FactionDefinitionSO faction)
        {
            cfg = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            cfg.upperSupplyInterval = 99f; // disable auto-supply noise in deterministic slot tests
            cfg.upperInitialSupply = 0;
            cfg.lowerLaunchInterval = 99f;
            cfg.maxActiveBallsPerSide = 20;

            faction = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            faction.factionId = "test_left";
            faction.factionName = "Test";
            faction.themeColor = Color.green;
            faction.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            faction.roster = new UnitDefinitionSO[4];
            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO u = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                u.unitId = "u" + i;
                u.displayName = "U" + i;
                u.tier = i + 1;
                u.plinkoBallCost = 2;
                u.unlockAtSeconds = i < 2 ? 0f : 5f;
                faction.roster[i] = u;
            }

            GameObject go = Track(new GameObject("LeftPlinkoRig"));
            FactionPlinkoRig rig = go.AddComponent<FactionPlinkoRig>();
            rig.Initialize(FactionSide.Left, faction, cfg, bus, new DeterministicRng(42));
            return rig;
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }
    }
}
```

- [ ] **Step 2: Run PlayMode test to confirm failure**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform PlayMode -testFilter PlinkoSystemPlayModeTests -testResults "d:\Arknights Idea\Logs\playmode-t5.xml" -logFile "d:\Arknights Idea\Logs\playmode-t5.log"
```
Expected: FAIL (Plinko classes not yet implemented).

- [ ] **Step 3: Implement `PlinkoBallAgent.cs`, `PlinkoBallPool.cs`, `PlinkoSlotTrigger.cs`, `PlinkoSlotGate.cs`, `PlinkoBoardGenerator.cs`, `FactionPlinkoRig.cs`**

Create `Assets/_Project/Scripts/Plinko/PlinkoBallAgent.cs`:
```csharp
using System;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class PlinkoBallAgent : MonoBehaviour
    {
        private Rigidbody2D _rb;
        private TrailRenderer _trail;
        private PlinkoBoardConfigSO _config;
        private DeterministicRng _rng;
        private Action<PlinkoBallAgent, bool> _onExpired;

        private float _aliveTimer;
        private float _stuckTimer;
        private Vector3 _originPosition;
        private bool _active;

        public bool IsUpperBoard { get; private set; }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _trail = GetComponent<TrailRenderer>();
        }

        public void Configure(bool isUpperBoard, Vector3 boardOrigin, PlinkoBoardConfigSO config, DeterministicRng rng, Action<PlinkoBallAgent, bool> onExpired)
        {
            IsUpperBoard = isUpperBoard;
            _originPosition = boardOrigin;
            _config = config;
            _rng = rng;
            _onExpired = onExpired;
            _aliveTimer = 0f;
            _stuckTimer = 0f;
            _active = true;
        }

        public void Launch(Vector2 worldPos, Vector2 velocity)
        {
            transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            if (_trail != null) _trail.Clear();
            _rb.velocity = velocity;
            _rb.angularVelocity = 0f;
        }

        public void Deactivate()
        {
            _active = false;
            if (_rb != null)
            {
                _rb.velocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }
            if (_trail != null) _trail.Clear();
            gameObject.SetActive(false);
        }

        private void FixedUpdate()
        {
            if (!_active || _config == null) return;

            float dt = Time.fixedDeltaTime;
            _aliveTimer += dt;

            Vector3 delta = transform.position - _originPosition;
            if (_aliveTimer >= _config.ballMaxLifetimeSeconds || Mathf.Abs(delta.x) > 8f || Mathf.Abs(delta.y) > 8f)
            {
                _active = false;
                _onExpired?.Invoke(this, IsUpperBoard);
                return;
            }

            if (_rb.velocity.magnitude < _config.stuckVelocityThreshold)
            {
                _stuckTimer += dt;
                if (_stuckTimer >= _config.stuckDurationSeconds)
                {
                    _stuckTimer = 0f;
                    float dirX = _rng != null && _rng.NextRange(0, 2) == 0 ? -1f : 1f;
                    _rb.AddForce(new Vector2(dirX * _config.stuckNudgeImpulse, _config.stuckNudgeImpulse * 0.5f), ForceMode2D.Impulse);
                }
            }
            else
            {
                _stuckTimer = 0f;
            }
        }
    }
}
```

Create `Assets/_Project/Scripts/Plinko/PlinkoBallPool.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoBallPool
    {
        private readonly Stack<PlinkoBallAgent> _inactive = new Stack<PlinkoBallAgent>();
        private readonly HashSet<PlinkoBallAgent> _active = new HashSet<PlinkoBallAgent>();

        private Transform _parent;
        private int _ballLayer;
        private Color _tint;
        private PhysicsMaterial2D _bounceMaterial;
        private Sprite _ballSprite;

        public int ActiveCount => _active.Count;
        public int TotalCreatedCount { get; private set; }

        public void Initialize(Transform parent, int ballLayer, Color tint, PhysicsMaterial2D bounceMat, int prewarmCount)
        {
            _parent = parent;
            _ballLayer = ballLayer;
            _tint = tint;
            _bounceMaterial = bounceMat;
            _ballSprite = CreateCircleSprite();

            for (int i = 0; i < prewarmCount; i++)
            {
                PlinkoBallAgent agent = CreateBallObject();
                agent.Deactivate();
                _inactive.Push(agent);
            }
        }

        public PlinkoBallAgent Rent()
        {
            PlinkoBallAgent agent = _inactive.Count > 0 ? _inactive.Pop() : CreateBallObject();
            agent.gameObject.SetActive(true);
            _active.Add(agent);
            return agent;
        }

        public void Return(PlinkoBallAgent agent)
        {
            if (agent == null || !_active.Remove(agent)) return;
            agent.Deactivate();
            _inactive.Push(agent);
        }

        public void ReturnAll()
        {
            List<PlinkoBallAgent> snapshot = new List<PlinkoBallAgent>(_active);
            for (int i = 0; i < snapshot.Count; i++)
            {
                Return(snapshot[i]);
            }
        }

        private PlinkoBallAgent CreateBallObject()
        {
            TotalCreatedCount++;
            GameObject go = new GameObject("PlinkoBall_" + TotalCreatedCount);
            go.transform.SetParent(_parent, false);
            go.layer = _ballLayer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _ballSprite;
            sr.color = _tint;
            sr.sortingOrder = 10;
            go.transform.localScale = Vector3.one * 0.24f;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 1.6f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sharedMaterial = _bounceMaterial;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.5f;
            col.sharedMaterial = _bounceMaterial;

            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.14f;
            trail.startWidth = 0.18f;
            trail.endWidth = 0.02f;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(_tint.r, _tint.g, _tint.b, 0.7f);
            trail.endColor = new Color(_tint.r, _tint.g, _tint.b, 0f);
            trail.sortingOrder = 9;

            return go.AddComponent<PlinkoBallAgent>();
        }

        private static Sprite CreateCircleSprite()
        {
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r;
                    float dy = y + 0.5f - r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((r - dist) * 1.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
```

Create `Assets/_Project/Scripts/Plinko/PlinkoSlotTrigger.cs`:
```csharp
using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class PlinkoSlotTrigger : MonoBehaviour
    {
        public bool IsUpperSlot { get; private set; }
        public PlinkoSlotType UpperSlotType { get; private set; }
        public int UnitSlotIndex { get; private set; }

        private Action<PlinkoSlotTrigger, PlinkoBallAgent> _onBallEntered;

        public void ConfigureUpper(PlinkoSlotType slotType, Action<PlinkoSlotTrigger, PlinkoBallAgent> callback)
        {
            IsUpperSlot = true;
            UpperSlotType = slotType;
            UnitSlotIndex = -1;
            _onBallEntered = callback;
        }

        public void ConfigureLower(int unitSlotIndex, Action<PlinkoSlotTrigger, PlinkoBallAgent> callback)
        {
            IsUpperSlot = false;
            UnitSlotIndex = unitSlotIndex;
            _onBallEntered = callback;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            PlinkoBallAgent ball = other.GetComponent<PlinkoBallAgent>();
            if (ball == null) return;
            if (ball.IsUpperBoard != IsUpperSlot) return;
            _onBallEntered?.Invoke(this, ball);
        }
    }
}
```

Create `Assets/_Project/Scripts/Plinko/PlinkoSlotGate.cs`:
```csharp
using UnityEngine;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoSlotGate : MonoBehaviour
    {
        public int SlotIndex { get; private set; }
        public float UnlockAtSeconds { get; private set; }
        public bool IsLocked { get; private set; }
        public float UnlockProgress { get; private set; }

        private Collider2D _blockerCollider;
        private SpriteRenderer _overlayRenderer;

        public void Initialize(int slotIndex, float unlockAtSeconds, Collider2D blockerCollider, SpriteRenderer overlayRenderer)
        {
            SlotIndex = slotIndex;
            UnlockAtSeconds = Mathf.Max(0f, unlockAtSeconds);
            _blockerCollider = blockerCollider;
            _overlayRenderer = overlayRenderer;
            UpdateUnlock(0f);
        }

        public void ResetUnlock(float unlockAtSeconds)
        {
            UnlockAtSeconds = Mathf.Max(0f, unlockAtSeconds);
            UpdateUnlock(0f);
        }

        public void UpdateUnlock(float elapsedSeconds)
        {
            if (UnlockAtSeconds <= 0f)
            {
                IsLocked = false;
                UnlockProgress = 1f;
            }
            else
            {
                UnlockProgress = Mathf.Clamp01(elapsedSeconds / UnlockAtSeconds);
                IsLocked = elapsedSeconds < UnlockAtSeconds;
            }

            if (_blockerCollider != null) _blockerCollider.enabled = IsLocked;
            if (_overlayRenderer != null) _overlayRenderer.enabled = IsLocked;
        }
    }
}
```

Create `Assets/_Project/Scripts/Plinko/PlinkoBoardGenerator.cs`:
```csharp
using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoBoardBuildResult
    {
        public Vector2 UpperLauncherLocalPos;
        public Vector2 LowerLauncherLocalPos;
        public PlinkoSlotGate[] UnitGates = new PlinkoSlotGate[4];
    }

    public static class PlinkoBoardGenerator
    {
        public const float BoardWidth = 6.6f;
        public const float UpperCenterY = 2.0f;
        public const float UpperHeight = 2.6f;
        public const float LowerCenterY = -1.6f;
        public const float LowerHeight = 2.6f;

        public static PlinkoBoardBuildResult Build(
            Transform parent,
            float mirrorX,
            int boardLayer,
            PlinkoBoardConfigSO config,
            FactionDefinitionSO faction,
            PhysicsMaterial2D bounceMat,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit)
        {
            Sprite squareSprite = CreateSquareSprite();
            PlinkoBoardBuildResult result = new PlinkoBoardBuildResult();

            BuildChamberBox(parent, "UpperChamber", UpperCenterY, UpperHeight, boardLayer, squareSprite, bounceMat);
            BuildPegGrid(parent, "UpperPeg", UpperCenterY + 0.55f, config.upperPegRows, config.upperPegCols, 0.72f, 0.48f, mirrorX, boardLayer, squareSprite, bounceMat);
            BuildUpperSlots(parent, mirrorX, boardLayer, squareSprite, onSlotHit);
            result.UpperLauncherLocalPos = new Vector2(-3.0f * mirrorX, UpperCenterY + 0.80f);

            BuildChamberBox(parent, "LowerChamber", LowerCenterY, LowerHeight, boardLayer, squareSprite, bounceMat);
            BuildPegGrid(parent, "LowerPeg", LowerCenterY + 0.60f, config.lowerPegRows, config.lowerPegCols, 0.78f, 0.50f, mirrorX, boardLayer, squareSprite, bounceMat);
            BuildLowerUnitSlots(parent, mirrorX, boardLayer, faction, squareSprite, bounceMat, onSlotHit, result.UnitGates);
            // Lower cannon sits on inner side (near Tier 1 cheap unit)
            result.LowerLauncherLocalPos = new Vector2(3.0f * mirrorX, LowerCenterY + 0.80f);

            return result;
        }

        private static void BuildChamberBox(Transform parent, string name, float centerY, float height, int layer, Sprite sprite, PhysicsMaterial2D mat)
        {
            float halfW = BoardWidth * 0.5f;
            float halfH = height * 0.5f;
            CreateWall(parent, name + "_Top", new Vector2(0f, centerY + halfH), new Vector2(BoardWidth + 0.2f, 0.16f), layer, sprite, mat);
            CreateWall(parent, name + "_Bottom", new Vector2(0f, centerY - halfH), new Vector2(BoardWidth + 0.2f, 0.16f), layer, sprite, mat);
            CreateWall(parent, name + "_Left", new Vector2(-halfW, centerY), new Vector2(0.16f, height + 0.2f), layer, sprite, mat);
            CreateWall(parent, name + "_Right", new Vector2(halfW, centerY), new Vector2(0.16f, height + 0.2f), layer, sprite, mat);
        }

        private static void BuildPegGrid(Transform parent, string prefix, float topY, int rows, int cols, float spacingX, float spacingY, float mirrorX, int layer, Sprite sprite, PhysicsMaterial2D mat)
        {
            for (int r = 0; r < rows; r++)
            {
                int rowCols = r % 2 == 0 ? cols : Mathf.Max(2, cols - 1);
                float totalW = (rowCols - 1) * spacingX;
                for (int c = 0; c < rowCols; c++)
                {
                    float x = (-totalW * 0.5f + c * spacingX) * mirrorX;
                    float y = topY - r * spacingY;
                    GameObject peg = new GameObject(prefix + "_" + r + "_" + c);
                    peg.transform.SetParent(parent, false);
                    peg.transform.localPosition = new Vector3(x, y, 0f);
                    peg.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    peg.transform.localScale = Vector3.one * 0.22f;
                    peg.layer = layer;

                    SpriteRenderer sr = peg.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.color = new Color(0.24f, 0.30f, 0.35f, 1f);
                    sr.sortingOrder = 5;

                    BoxCollider2D col = peg.AddComponent<BoxCollider2D>();
                    col.sharedMaterial = mat;
                }
            }
        }

        private static void BuildUpperSlots(Transform parent, float mirrorX, int layer, Sprite sprite, Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit)
        {
            float slotW = BoardWidth / 3f;
            float slotY = UpperCenterY - UpperHeight * 0.5f + 0.32f;
            PlinkoSlotType[] types = { PlinkoSlotType.Skill, PlinkoSlotType.Split, PlinkoSlotType.Unit };
            Color[] colors =
            {
                new Color(0.25f, 0.52f, 0.85f, 0.35f),
                new Color(0.85f, 0.65f, 0.20f, 0.35f),
                new Color(0.32f, 0.72f, 0.42f, 0.35f)
            };

            for (int i = 0; i < 3; i++)
            {
                float localX = (-slotW + i * slotW) * mirrorX;
                GameObject slotObj = new GameObject("UpperSlot_" + types[i]);
                slotObj.transform.SetParent(parent, false);
                slotObj.transform.localPosition = new Vector3(localX, slotY, 0f);
                slotObj.layer = layer;

                SpriteRenderer sr = slotObj.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = colors[i];
                slotObj.transform.localScale = new Vector3(slotW - 0.12f, 0.48f, 1f);
                sr.sortingOrder = 2;

                BoxCollider2D col = slotObj.AddComponent<BoxCollider2D>();
                col.isTrigger = true;

                PlinkoSlotTrigger trig = slotObj.AddComponent<PlinkoSlotTrigger>();
                trig.ConfigureUpper(types[i], onSlotHit);
            }
        }

        private static void BuildLowerUnitSlots(
            Transform parent,
            float mirrorX,
            int layer,
            FactionDefinitionSO faction,
            Sprite sprite,
            PhysicsMaterial2D mat,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit,
            PlinkoSlotGate[] outGates)
        {
            float slotW = BoardWidth / 4f;
            float slotY = LowerCenterY - LowerHeight * 0.5f + 0.36f;

            // Slot 0 (Tier 1) sits closest to inner cannon (+2.475 * mirrorX); Slot 3 (Tier 4) sits outermost (-2.475 * mirrorX)
            for (int i = 0; i < 4; i++)
            {
                float localX = ((1.5f - i) * slotW) * mirrorX;
                GameObject slotObj = new GameObject("UnitSlot_T" + (i + 1));
                slotObj.transform.SetParent(parent, false);
                slotObj.transform.localPosition = new Vector3(localX, slotY, 0f);
                slotObj.layer = layer;

                SpriteRenderer sr = slotObj.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(0.18f, 0.22f, 0.26f, 0.65f);
                slotObj.transform.localScale = new Vector3(slotW - 0.12f, 0.55f, 1f);
                sr.sortingOrder = 2;

                BoxCollider2D triggerCol = slotObj.AddComponent<BoxCollider2D>();
                triggerCol.isTrigger = true;
                PlinkoSlotTrigger trig = slotObj.AddComponent<PlinkoSlotTrigger>();
                trig.ConfigureLower(i, onSlotHit);

                // Angled lock gate deflecting balls inward toward unlocked low-tier slots
                // Keep gateObj at Vector3.one scale so EdgeCollider2D points are unstretched; place visual on child.
                GameObject gateObj = new GameObject("LockGate_T" + (i + 1));
                gateObj.transform.SetParent(parent, false);
                gateObj.transform.localPosition = new Vector3(localX, slotY + 0.38f, 0f);
                gateObj.transform.localScale = Vector3.one;
                gateObj.layer = layer;

                EdgeCollider2D blocker = gateObj.AddComponent<EdgeCollider2D>();
                blocker.points = new[]
                {
                    new Vector2(-slotW * 0.48f * mirrorX, 0.16f),
                    new Vector2(slotW * 0.48f * mirrorX, -0.08f)
                };
                blocker.sharedMaterial = mat;

                GameObject overlayGo = new GameObject("LockOverlay");
                overlayGo.transform.SetParent(gateObj.transform, false);
                overlayGo.transform.localScale = new Vector3(slotW - 0.1f, 0.12f, 1f);
                overlayGo.layer = layer;
                SpriteRenderer overlay = overlayGo.AddComponent<SpriteRenderer>();
                overlay.sprite = sprite;
                overlay.color = new Color(0.1f, 0.1f, 0.12f, 0.72f);
                overlay.sortingOrder = 6;

                PlinkoSlotGate gate = gateObj.AddComponent<PlinkoSlotGate>();
                float unlockSec = faction != null && faction.roster != null && i < faction.roster.Length && faction.roster[i] != null
                    ? faction.roster[i].unlockAtSeconds
                    : 0f;
                gate.Initialize(i, unlockSec, blocker, overlay);
                outGates[i] = gate;
            }
        }

        private static void CreateWall(Transform parent, string name, Vector2 pos, Vector2 size, int layer, Sprite sprite, PhysicsMaterial2D mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.layer = layer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(0.15f, 0.18f, 0.21f, 1f);
            sr.sortingOrder = 4;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.sharedMaterial = mat;
        }

        private static Sprite CreateSquareSprite()
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[16];
            for (int i = 0; i < 16; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }
    }
}
```

Create `Assets/_Project/Scripts/Plinko/FactionPlinkoRig.cs`:
```csharp
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    public sealed class FactionPlinkoRig : MonoBehaviour
    {
        private FactionSide _side;
        private FactionDefinitionSO _faction;
        private PlinkoBoardConfigSO _config;
        private MatchEventBus _bus;
        private DeterministicRng _rng;
        private PlinkoBallPool _pool;
        private PlinkoBoardBuildResult _board;
        private Transform _geometryRoot;

        private readonly int[] _unitSlotCharges = new int[4];
        private bool _isRunning;
        private float _elapsedSeconds;
        private float _supplyTimer;
        private float _upperLaunchTimer;
        private float _lowerLaunchTimer;
        private float _mirrorX;

        public int UpperQueuedCount { get; private set; }
        public int LowerQueuedCount { get; private set; }
        public int ActiveBallCount => _pool != null ? _pool.ActiveCount : 0;
        public int TotalPooledBalls => _pool != null ? _pool.TotalCreatedCount : 0;

        public void Initialize(FactionSide side, FactionDefinitionSO faction, PlinkoBoardConfigSO config, MatchEventBus bus, DeterministicRng rng)
        {
            _side = side;
            _faction = faction;
            _config = config;
            _bus = bus;
            _rng = rng;
            _mirrorX = side == FactionSide.Left ? 1f : -1f;

            if (_geometryRoot != null) Destroy(_geometryRoot.gameObject);
            _geometryRoot = new GameObject("BoardGeometry").transform;
            _geometryRoot.SetParent(transform, false);

            int boardLayer = side == FactionSide.Left ? 8 : 10;
            int ballLayer = side == FactionSide.Left ? 9 : 11;

            PhysicsMaterial2D bounceMat = new PhysicsMaterial2D("PlinkoBounce_" + side)
            {
                bounciness = config.ballBounciness,
                friction = 0.05f
            };

            _board = PlinkoBoardGenerator.Build(_geometryRoot, _mirrorX, boardLayer, config, faction, bounceMat, HandleSlotHit);
            _pool = new PlinkoBallPool();
            _pool.Initialize(_geometryRoot, ballLayer, faction.themeColor, bounceMat, Mathf.Min(24, config.maxActiveBallsPerSide));

            ResetBoard();
        }

        public void SetRunning(bool running)
        {
            _isRunning = running;
        }

        public void ResetBoard()
        {
            _pool?.ReturnAll();
            _elapsedSeconds = 0f;
            _supplyTimer = 0f;
            _upperLaunchTimer = 0f;
            _lowerLaunchTimer = 0f;
            UpperQueuedCount = _config != null ? _config.upperInitialSupply : 0;
            LowerQueuedCount = 0;

            for (int i = 0; i < 4; i++)
            {
                _unitSlotCharges[i] = 0;
                if (_board != null && _board.UnitGates[i] != null)
                {
                    float unlock = _faction.roster[i].unlockAtSeconds;
                    _board.UnitGates[i].ResetUnlock(unlock);
                    PublishSlotCharge(i);
                }
            }
        }

        public PlinkoSlotGate GetUnitGate(int slotIndex)
        {
            return _board != null && slotIndex >= 0 && slotIndex < 4 ? _board.UnitGates[slotIndex] : null;
        }

        public void ForceSpawnUpperBall(Vector2 localPos, Vector2 velocity)
        {
            SpawnBallInternal(true, transform.TransformPoint(localPos), velocity);
        }

        public void ForceSpawnLowerBall(Vector2 localPos, Vector2 velocity)
        {
            SpawnBallInternal(false, transform.TransformPoint(localPos), velocity);
        }

        private void FixedUpdate()
        {
            if (!_isRunning || _config == null || _board == null) return;

            float dt = Time.fixedDeltaTime;
            _elapsedSeconds += dt;

            for (int i = 0; i < 4; i++)
            {
                bool wasLocked = _board.UnitGates[i].IsLocked;
                _board.UnitGates[i].UpdateUnlock(_elapsedSeconds);
                if (wasLocked) PublishSlotCharge(i);
            }

            _supplyTimer += dt;
            if (_supplyTimer >= _config.upperSupplyInterval)
            {
                _supplyTimer -= _config.upperSupplyInterval;
                UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + 1);
            }

            _upperLaunchTimer += dt;
            if (UpperQueuedCount > 0 && _upperLaunchTimer >= 0.35f && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                _upperLaunchTimer = 0f;
                UpperQueuedCount--;
                LaunchFromCannon(true);
            }

            _lowerLaunchTimer += dt;
            if (LowerQueuedCount > 0 && _lowerLaunchTimer >= _config.lowerLaunchInterval && ActiveBallCount < _config.maxActiveBallsPerSide)
            {
                _lowerLaunchTimer = 0f;
                LowerQueuedCount--;
                LaunchFromCannon(false);
            }
        }

        private void LaunchFromCannon(bool isUpper)
        {
            Vector2 localOrigin = isUpper ? _board.UpperLauncherLocalPos : _board.LowerLauncherLocalPos;
            float baseDirX = isUpper ? _mirrorX : -_mirrorX;
            float swing = Mathf.Sin(_elapsedSeconds * _config.launcherSwingSpeed + (isUpper ? 0f : 1.7f)) * _config.launcherSwingAngle;
            float jitter = _rng.NextFloat(-6f, 6f);
            float rad = (swing + jitter) * Mathf.Deg2Rad;

            Vector2 dir = new Vector2(baseDirX * Mathf.Cos(rad), Mathf.Sin(rad) + 0.12f).normalized;
            float speed = isUpper ? _config.upperLaunchSpeed : _config.lowerLaunchSpeed;
            SpawnBallInternal(isUpper, transform.TransformPoint(localOrigin), dir * speed);
        }

        private void SpawnBallInternal(bool isUpper, Vector2 worldPos, Vector2 velocity)
        {
            PlinkoBallAgent ball = _pool.Rent();
            ball.Configure(isUpper, transform.position, _config, _rng, HandleBallExpired);
            ball.Launch(worldPos, velocity);
        }

        private void HandleBallExpired(PlinkoBallAgent ball, bool wasUpper)
        {
            _pool.Return(ball);
            if (wasUpper) UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + 1);
            else LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
        }

        private void HandleSlotHit(PlinkoSlotTrigger slot, PlinkoBallAgent ball)
        {
            _pool.Return(ball);
            if (!_isRunning) return;

            if (slot.IsUpperSlot)
            {
                switch (slot.UpperSlotType)
                {
                    case PlinkoSlotType.Skill:
                        _bus.Publish(new SkillBallScoredEvent(_side));
                        break;
                    case PlinkoSlotType.Split:
                        UpperQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, UpperQueuedCount + _config.splitMultiplier);
                        break;
                    case PlinkoSlotType.Unit:
                        LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                        break;
                }
                return;
            }

            int idx = slot.UnitSlotIndex;
            if (idx < 0 || idx >= 4) return;
            if (_board.UnitGates[idx].IsLocked)
            {
                // Safety fallback: refund locked hit back to lower queue
                LowerQueuedCount = Mathf.Min(_config.maxQueuedBallsPerSide, LowerQueuedCount + 1);
                return;
            }

            UnitDefinitionSO unitDef = _faction.roster[idx];
            _unitSlotCharges[idx]++;
            if (_unitSlotCharges[idx] >= unitDef.plinkoBallCost)
            {
                _unitSlotCharges[idx] = 0;
                _bus.Publish(new UnitSpawnRequestedEvent(_side, unitDef));
            }
            PublishSlotCharge(idx);
        }

        private void PublishSlotCharge(int idx)
        {
            UnitDefinitionSO unitDef = _faction.roster[idx];
            PlinkoSlotGate gate = _board.UnitGates[idx];
            _bus.Publish(new UnitChargeChangedEvent(
                _side, idx, _unitSlotCharges[idx], unitDef.plinkoBallCost, gate.IsLocked, gate.UnlockProgress));
        }
    }
}
```

- [ ] **Step 4: Run PlayMode tests to verify pass**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform PlayMode -testFilter PlinkoSystemPlayModeTests -testResults "d:\Arknights Idea\Logs\playmode-t5.xml" -logFile "d:\Arknights Idea\Logs\playmode-t5.log"
```
Expected: PASS (3 PlayMode tests passed).

- [ ] **Step 5: Checkpoint / Commit**

```bash
git add Assets/_Project/Scripts/Plinko Assets/_Project/Tests/PlayMode/PlinkoSystemPlayModeTests.cs
git commit -m "feat(plinko): implement dual-layer mirrored Plinko board, lock gates, pool, and anti-stuck watchdog"
```

---

### Task 6: 视觉适配层（`PlaceholderUnitVisual`、`Spine38UnitVisual`、`BattleScenePresenter` 与方舟素材规范化工具）

**Files:**
- Modify: `Assets/_Project/Scripts/Battle/BattleSimulation.cs` (add `public Func<UnitDefinitionSO, float?> CustomWindupResolver { get; set; }`)
- Create: `Assets/_Project/Scripts/Visual/IUnitVisual.cs`
- Create: `Assets/_Project/Scripts/Visual/PlaceholderUnitVisual.cs`
- Create: `Assets/_Project/Scripts/Visual/UnitVisualFactory.cs`
- Create: `Assets/_Project/Scripts/Visual/BattleScenePresenter.cs`
- Create: `Assets/_Project/Scripts/Visual.Spine38/Spine38UnitVisual.cs`
- Create: `Assets/_Project/Scripts/Editor/SpineAssetNormalizer.cs`
- Test: `Assets/_Project/Tests/EditMode/VisualAdapterTests.cs`

**Interfaces:**
- Consumes: `ArknightsPlinko.Data`, `ArknightsPlinko.Core`, `ArknightsPlinko.Battle`
- Produces:
  - `IUnitVisual`: `GameObject RootObject`, `Initialize(UnitDefinitionSO, FactionSide)`, `SetFacing(int)`, `PlayMove()`, `PlayIdle()`, `PlayAttack(float)`, `PlayDie()`, `SetBuffHighlight(bool)`, `SetWorldPosition(float, float)`, `bool TryGetImpactTimeOffset(out float seconds)`
  - `UnitVisualFactory`: `RegisterSpineProvider(Func<Transform, UnitDefinitionSO, IUnitVisual> creator, Func<UnitDefinitionSO, float?> windupResolver)`, `IUnitVisual CreateVisual(Transform parent, UnitDefinitionSO def, FactionSide side)`, `float? ResolveWindupSeconds(UnitDefinitionSO def)`
  - `BattleScenePresenter`: `Initialize(BattleSimulation sim, MatchEventBus bus, Color leftColor, Color rightColor, float laneOriginX = 0f, float laneBaseY = 0f)`, `void SyncFromSimulation()`, `void ClearAll()`
  - `SpineAssetNormalizer`: `NormalizeAtlasFileName(string fullPath)` + menu item `Tools/Arknights Plinko/3. Normalize Spine 3.8 Assets`

- [ ] **Step 1: Add `CustomWindupResolver` property to `BattleSimulation.cs`**

Modify `Assets/_Project/Scripts/Battle/BattleSimulation.cs` — add property and use it in `DrainSpawnQueue`:
```csharp
public Func<UnitDefinitionSO, float?> CustomWindupResolver { get; set; }
```
Inside `DrainSpawnQueue`:
```csharp
float? resolvedWindup = req.CustomWindupSeconds ?? CustomWindupResolver?.Invoke(req.Definition);
float windup = resolvedWindup ?? (req.Definition.attackInterval * req.Definition.attackWindupRatio);
```

- [ ] **Step 2: Write the failing EditMode tests for visual adapter selection and `.atlas` normalizer**

Create `Assets/_Project/Tests/EditMode/VisualAdapterTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Data;
using ArknightsPlinko.Editor;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Tests.EditMode
{
    public class VisualAdapterTests
    {
        [Test]
        public void UnitVisualFactory_FallsBackToPlaceholderWhenNoSpineAssetAssigned()
        {
            GameObject root = new GameObject("VisualTestRoot");
            UnitDefinitionSO def = ScriptableObject.CreateInstance<UnitDefinitionSO>();
            def.archetype = UnitArchetype.ShieldTank;
            def.placeholderColor = Color.cyan;
            def.visualScale = 1.2f;

            IUnitVisual visual = UnitVisualFactory.CreateVisual(root.transform, def, FactionSide.Left);

            Assert.IsNotNull(visual);
            Assert.IsInstanceOf<PlaceholderUnitVisual>(visual);
            Assert.IsFalse(visual.TryGetImpactTimeOffset(out float _));

            Object.DestroyImmediate(root);
            Object.DestroyImmediate(def);
        }

        [Test]
        public void SpineAssetNormalizer_ComputesAtlasTxtTargetPathCorrectly()
        {
            string renamed = SpineAssetNormalizer.GetNormalizedAtlasPath("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas");
            string unchanged = SpineAssetNormalizer.GetNormalizedAtlasPath("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas.txt");

            Assert.AreEqual("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas.txt", renamed);
            Assert.AreEqual("Assets/_Project/Art/SpineEnemies/enemy_1001/enemy_1001.atlas.txt", unchanged);
        }
    }
}
```

- [ ] **Step 3: Run EditMode test to verify expected failure**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter VisualAdapterTests -testResults "d:\Arknights Idea\Logs\editmode-t6.xml" -logFile "d:\Arknights Idea\Logs\editmode-t6.log"
```
Expected: FAIL (`IUnitVisual`, `UnitVisualFactory`, `SpineAssetNormalizer` not yet created).

- [ ] **Step 4: Implement `IUnitVisual.cs`, `PlaceholderUnitVisual.cs`, `UnitVisualFactory.cs`, `BattleScenePresenter.cs`, `Spine38UnitVisual.cs`, `SpineAssetNormalizer.cs`**

Create `Assets/_Project/Scripts/Visual/IUnitVisual.cs`:
```csharp
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public interface IUnitVisual
    {
        GameObject RootObject { get; }
        void Initialize(UnitDefinitionSO def, FactionSide side);
        void SetFacing(int direction);
        void PlayMove();
        void PlayIdle();
        void PlayAttack(float attackDuration);
        void PlayDie();
        void SetBuffHighlight(bool active);
        void SetWorldPosition(float x, float yOffset);
        bool TryGetImpactTimeOffset(out float seconds);
    }
}
```

Create `Assets/_Project/Scripts/Visual/PlaceholderUnitVisual.cs`:
```csharp
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed class PlaceholderUnitVisual : MonoBehaviour, IUnitVisual
    {
        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _buffRingRenderer;
        private Vector3 _baseScale = Vector3.one;
        private int _facing = 1;
        private float _attackPulseTimer;
        private bool _isDead;

        public GameObject RootObject => gameObject;

        public void Initialize(UnitDefinitionSO def, FactionSide side)
        {
            gameObject.layer = 13; // BattleUnit
            Sprite square = CreateWhiteSprite();

            GameObject body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            body.layer = 13;
            _bodyRenderer = body.AddComponent<SpriteRenderer>();
            _bodyRenderer.sprite = square;
            _bodyRenderer.color = def.placeholderColor;

            Vector2 size = GetArchetypeSize(def.archetype) * def.visualScale;
            _baseScale = new Vector3(size.x, size.y, 1f);
            body.transform.localScale = _baseScale;
            body.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);

            GameObject ring = new GameObject("BuffHighlight");
            ring.transform.SetParent(transform, false);
            ring.layer = 13;
            _buffRingRenderer = ring.AddComponent<SpriteRenderer>();
            _buffRingRenderer.sprite = square;
            _buffRingRenderer.color = new Color(1f, 0.25f, 0.2f, 0.65f);
            ring.transform.localScale = new Vector3(size.x * 1.18f, size.y * 1.12f, 1f);
            ring.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            _buffRingRenderer.enabled = false;

            SetFacing(side == FactionSide.Left ? 1 : -1);
        }

        public void SetFacing(int direction)
        {
            _facing = direction >= 0 ? 1 : -1;
            transform.localScale = new Vector3(_facing, 1f, 1f);
        }

        public void PlayMove() { }
        public void PlayIdle() { }

        public void PlayAttack(float attackDuration)
        {
            _attackPulseTimer = Mathf.Min(0.22f, attackDuration * 0.4f);
        }

        public void PlayDie()
        {
            _isDead = true;
            if (_bodyRenderer != null)
            {
                Color c = _bodyRenderer.color;
                _bodyRenderer.color = new Color(c.r * 0.4f, c.g * 0.4f, c.b * 0.4f, 0.5f);
            }
        }

        public void SetBuffHighlight(bool active)
        {
            if (_buffRingRenderer != null) _buffRingRenderer.enabled = active && !_isDead;
        }

        public void SetWorldPosition(float x, float yOffset)
        {
            transform.position = new Vector3(x, yOffset, 0f);
            int order = Mathf.RoundToInt((10f - yOffset) * 20f);
            if (_bodyRenderer != null) _bodyRenderer.sortingOrder = order;
            if (_buffRingRenderer != null) _buffRingRenderer.sortingOrder = order - 1;
        }

        public bool TryGetImpactTimeOffset(out float seconds)
        {
            seconds = 0f;
            return false;
        }

        private void Update()
        {
            if (_bodyRenderer == null || _isDead) return;
            if (_attackPulseTimer > 0f)
            {
                _attackPulseTimer -= Time.deltaTime;
                float pulse = 1f + Mathf.Clamp01(_attackPulseTimer * 4f) * 0.22f;
                _bodyRenderer.transform.localScale = new Vector3(_baseScale.x * pulse, _baseScale.y, 1f);
            }
            else
            {
                _bodyRenderer.transform.localScale = _baseScale;
            }
        }

        private static Vector2 GetArchetypeSize(UnitArchetype arch)
        {
            switch (arch)
            {
                case UnitArchetype.Ranged: return new Vector2(0.55f, 0.85f);
                case UnitArchetype.ShieldTank: return new Vector2(0.95f, 1.15f);
                case UnitArchetype.Boss: return new Vector2(1.35f, 1.65f);
                default: return new Vector2(0.65f, 0.85f);
            }
        }

        private static Sprite CreateWhiteSprite()
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }
    }
}
```

Create `Assets/_Project/Scripts/Visual/UnitVisualFactory.cs`:
```csharp
using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public static class UnitVisualFactory
    {
        private static Func<Transform, UnitDefinitionSO, IUnitVisual> _spineCreator;
        private static Func<UnitDefinitionSO, float?> _spineWindupResolver;

        public static void RegisterSpineProvider(
            Func<Transform, UnitDefinitionSO, IUnitVisual> creator,
            Func<UnitDefinitionSO, float?> windupResolver)
        {
            _spineCreator = creator;
            _spineWindupResolver = windupResolver;
        }

        public static IUnitVisual CreateVisual(Transform parent, UnitDefinitionSO def, FactionSide side)
        {
            if (_spineCreator != null && def != null && def.spineAnimationMap != null && def.spineAnimationMap.skeletonDataAsset != null)
            {
                IUnitVisual spineVisual = _spineCreator(parent, def);
                if (spineVisual != null)
                {
                    spineVisual.Initialize(def, side);
                    return spineVisual;
                }
            }

            GameObject go = new GameObject("UnitVisual_" + (def != null ? def.unitId : "Unknown"));
            go.transform.SetParent(parent, false);
            PlaceholderUnitVisual placeholder = go.AddComponent<PlaceholderUnitVisual>();
            placeholder.Initialize(def, side);
            return placeholder;
        }

        public static float? ResolveWindupSeconds(UnitDefinitionSO def)
        {
            if (_spineWindupResolver != null && def != null && def.spineAnimationMap != null && def.spineAnimationMap.skeletonDataAsset != null)
            {
                return _spineWindupResolver(def);
            }
            return null;
        }
    }
}
```

Create `Assets/_Project/Scripts/Visual/BattleScenePresenter.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Visual
{
    public sealed class BattleScenePresenter : MonoBehaviour
    {
        private sealed class UnitViewEntry
        {
            public IUnitVisual Visual;
            public SpriteRenderer HpFill;
            public SpriteRenderer ShieldFill;
            public UnitActionPhase LastPhase;
            public int LastAttackCycle;
        }

        private BattleSimulation _sim;
        private MatchEventBus _bus;
        private float _laneOriginX;
        private float _laneBaseY;
        private Sprite _whiteSprite;

        private readonly Dictionary<int, UnitViewEntry> _unitViews = new Dictionary<int, UnitViewEntry>();
        private readonly Dictionary<int, GameObject> _projectileViews = new Dictionary<int, GameObject>();
        private readonly HashSet<int> _seenScratch = new HashSet<int>();
        private GameObject _leftBaseObj;
        private GameObject _rightBaseObj;

        public void Initialize(BattleSimulation sim, MatchEventBus bus, Color leftColor, Color rightColor, float laneOriginX = 0f, float laneBaseY = 0f)
        {
            ClearAll();
            _sim = sim;
            _bus = bus;
            _laneOriginX = laneOriginX;
            _laneBaseY = laneBaseY;
            _whiteSprite = CreateWhiteSprite();

            _leftBaseObj = BuildBaseMarker("LeftBaseTower", _laneOriginX, _laneBaseY, leftColor);
            _rightBaseObj = BuildBaseMarker("RightBaseTower", _laneOriginX + sim.LaneLength, _laneBaseY, rightColor);
        }

        public void SyncFromSimulation()
        {
            if (_sim == null) return;

            SyncUnits();
            SyncProjectiles();
        }

        public void ClearAll()
        {
            foreach (KeyValuePair<int, UnitViewEntry> kvp in _unitViews)
            {
                if (kvp.Value.Visual != null && kvp.Value.Visual.RootObject != null)
                {
                    Destroy(kvp.Value.Visual.RootObject);
                }
            }
            _unitViews.Clear();

            foreach (KeyValuePair<int, GameObject> kvp in _projectileViews)
            {
                if (kvp.Value != null) Destroy(kvp.Value);
            }
            _projectileViews.Clear();

            if (_leftBaseObj != null) Destroy(_leftBaseObj);
            if (_rightBaseObj != null) Destroy(_rightBaseObj);
        }

        private void SyncUnits()
        {
            _seenScratch.Clear();
            IReadOnlyList<BattleUnitState> units = _sim.Units;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnitState u = units[i];
                _seenScratch.Add(u.UnitId);

                if (!_unitViews.TryGetValue(u.UnitId, out UnitViewEntry entry))
                {
                    entry = CreateUnitEntry(u);
                    _unitViews[u.UnitId] = entry;
                }

                entry.Visual.SetWorldPosition(_laneOriginX + u.X, _laneBaseY + u.VisualYOffset);
                bool skillActive = u.Side == FactionSide.Left ? _sim.LeftSkill.IsActive : _sim.RightSkill.IsActive;
                entry.Visual.SetBuffHighlight(skillActive);

                if (u.AttackCycleId != entry.LastAttackCycle)
                {
                    entry.LastAttackCycle = u.AttackCycleId;
                    entry.Visual.PlayAttack(u.Definition.attackInterval);
                }
                else if (u.Phase != entry.LastPhase)
                {
                    if (u.Phase == UnitActionPhase.Move) entry.Visual.PlayMove();
                    else if (u.Phase == UnitActionPhase.Dead) entry.Visual.PlayDie();
                }

                entry.LastPhase = u.Phase;
                UpdateUnitBars(entry, u);
            }

            List<int> toRemove = new List<int>();
            foreach (int id in _unitViews.Keys)
            {
                if (!_seenScratch.Contains(id)) toRemove.Add(id);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                UnitViewEntry entry = _unitViews[toRemove[i]];
                if (entry.Visual != null && entry.Visual.RootObject != null) Destroy(entry.Visual.RootObject);
                _unitViews.Remove(toRemove[i]);
            }
        }

        private void SyncProjectiles()
        {
            _seenScratch.Clear();
            IReadOnlyList<ProjectileState> projectiles = _sim.Projectiles;

            for (int i = 0; i < projectiles.Count; i++)
            {
                ProjectileState p = projectiles[i];
                _seenScratch.Add(p.ProjectileId);
                if (!_projectileViews.TryGetValue(p.ProjectileId, out GameObject obj))
                {
                    obj = new GameObject("Projectile_" + p.ProjectileId);
                    obj.transform.SetParent(transform, false);
                    obj.layer = 14; // BattleVfx
                    SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
                    sr.sprite = _whiteSprite;
                    sr.color = p.Side == FactionSide.Left ? new Color(0.8f, 1f, 0.4f) : new Color(1f, 0.72f, 0.25f);
                    sr.sortingOrder = 400;
                    obj.transform.localScale = new Vector3(0.45f, 0.1f, 1f);
                    _projectileViews[p.ProjectileId] = obj;
                }

                obj.transform.position = new Vector3(_laneOriginX + p.X, _laneBaseY + p.VisualYOffset + 0.55f, 0f);
            }

            List<int> toRemove = new List<int>();
            foreach (int id in _projectileViews.Keys)
            {
                if (!_seenScratch.Contains(id)) toRemove.Add(id);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_projectileViews[toRemove[i]] != null) Destroy(_projectileViews[toRemove[i]]);
                _projectileViews.Remove(toRemove[i]);
            }
        }

        private UnitViewEntry CreateUnitEntry(BattleUnitState u)
        {
            IUnitVisual visual = UnitVisualFactory.CreateVisual(transform, u.Definition, u.Side);
            visual.PlayMove();

            Transform root = visual.RootObject.transform;
            GameObject hpBar = new GameObject("HpBar");
            hpBar.transform.SetParent(root, false);
            hpBar.transform.localPosition = new Vector3(0f, 1.45f * u.Definition.visualScale, 0f);
            hpBar.layer = 14;
            SpriteRenderer hpFill = hpBar.AddComponent<SpriteRenderer>();
            hpFill.sprite = _whiteSprite;
            hpFill.color = u.Side == FactionSide.Left ? new Color(0.35f, 0.85f, 0.4f) : new Color(0.95f, 0.35f, 0.3f);
            hpFill.sortingOrder = 500;

            GameObject shieldBar = new GameObject("ShieldBar");
            shieldBar.transform.SetParent(root, false);
            shieldBar.transform.localPosition = new Vector3(0f, 1.56f * u.Definition.visualScale, 0f);
            shieldBar.layer = 14;
            SpriteRenderer shieldFill = shieldBar.AddComponent<SpriteRenderer>();
            shieldFill.sprite = _whiteSprite;
            shieldFill.color = new Color(0.3f, 0.78f, 1f);
            shieldFill.sortingOrder = 501;

            return new UnitViewEntry
            {
                Visual = visual,
                HpFill = hpFill,
                ShieldFill = shieldFill,
                LastPhase = u.Phase,
                LastAttackCycle = u.AttackCycleId
            };
        }

        private static void UpdateUnitBars(UnitViewEntry entry, BattleUnitState u)
        {
            float hpRatio = u.MaxHp > 0f ? Mathf.Clamp01(u.CurrentHp / u.MaxHp) : 0f;
            entry.HpFill.transform.localScale = new Vector3(0.8f * hpRatio, 0.08f, 1f);
            entry.HpFill.enabled = u.IsAlive;

            float shieldRatio = u.MaxShield > 0f ? Mathf.Clamp01(u.CurrentShield / u.MaxShield) : 0f;
            entry.ShieldFill.transform.localScale = new Vector3(0.8f * shieldRatio, 0.06f, 1f);
            entry.ShieldFill.enabled = u.IsAlive && u.CurrentShield > 0f;
        }

        private GameObject BuildBaseMarker(string name, float x, float y, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, y + 1.4f, 0f);
            go.transform.localScale = new Vector3(1.2f, 2.8f, 1f);
            go.layer = 12; // BattleBackground
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _whiteSprite;
            sr.color = color;
            sr.sortingOrder = 10;
            return go;
        }

        private static Sprite CreateWhiteSprite()
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }
    }
}
```

Create `Assets/_Project/Scripts/Visual.Spine38/Spine38UnitVisual.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;
using Spine;
using Spine.Unity;
using ArknightsPlinko.Data;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Visual.Spine38
{
    public sealed class Spine38UnitVisual : MonoBehaviour, IUnitVisual
    {
        private static readonly HashSet<string> WarnedMissingAnims = new HashSet<string>();

        private SkeletonAnimation _skeletonAnim;
        private MeshRenderer _meshRenderer;
        private SpineAnimationMapSO _map;
        private float _scale = 1f;
        private bool _hasImpactOffset;
        private float _impactOffsetSeconds;

        public GameObject RootObject => gameObject;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
            UnitVisualFactory.RegisterSpineProvider(CreateInstance, ResolveImpactSecondsFromAsset);
        }

        private static IUnitVisual CreateInstance(Transform parent, UnitDefinitionSO def)
        {
            if (def.spineAnimationMap == null || !(def.spineAnimationMap.skeletonDataAsset is SkeletonDataAsset))
            {
                return null;
            }

            GameObject go = new GameObject("SpineUnit_" + def.unitId);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Spine38UnitVisual>();
        }

        private static float? ResolveImpactSecondsFromAsset(UnitDefinitionSO def)
        {
            if (def.spineAnimationMap == null) return null;
            SkeletonDataAsset asset = def.spineAnimationMap.skeletonDataAsset as SkeletonDataAsset;
            if (asset == null) return null;
            SkeletonData data = asset.GetSkeletonData(true);
            if (data == null) return null;

            return ExtractImpactOffset(data, def.spineAnimationMap.attackAnimation, def.spineAnimationMap.impactEventName);
        }

        public void Initialize(UnitDefinitionSO def, FactionSide side)
        {
            gameObject.layer = 13;
            _map = def.spineAnimationMap;
            _scale = def.visualScale;

            SkeletonDataAsset dataAsset = _map.skeletonDataAsset as SkeletonDataAsset;
            _skeletonAnim = SkeletonAnimation.AddToGameObject(gameObject, dataAsset);
            _skeletonAnim.Initialize(true);
            _meshRenderer = GetComponent<MeshRenderer>();

            float? impact = ExtractImpactOffset(_skeletonAnim.Skeleton.Data, _map.attackAnimation, _map.impactEventName);
            _hasImpactOffset = impact.HasValue;
            _impactOffsetSeconds = impact ?? 0f;

            SetFacing(side == FactionSide.Left ? 1 : -1);
            PlayIdle();
        }

        public void SetFacing(int direction)
        {
            float flip = direction >= 0 ? 1f : -1f;
            if (_map != null && _map.defaultFacesLeft) flip = -flip;
            transform.localScale = new Vector3(flip * _scale, _scale, 1f);
        }

        public void PlayMove()
        {
            TrySetAnimation(_map.moveAnimation, true);
        }

        public void PlayIdle()
        {
            TrySetAnimation(_map.idleAnimation, true);
        }

        public void PlayAttack(float attackDuration)
        {
            TrySetAnimation(_map.attackAnimation, false);
        }

        public void PlayDie()
        {
            if (!TrySetAnimation(_map.dieAnimation, false))
            {
                if (_meshRenderer != null) _meshRenderer.enabled = false;
            }
        }

        public void SetBuffHighlight(bool active)
        {
            if (_skeletonAnim == null || _skeletonAnim.Skeleton == null) return;
            _skeletonAnim.Skeleton.SetColor(active ? new Color(1.25f, 0.85f, 0.85f, 1f) : Color.white);
        }

        public void SetWorldPosition(float x, float yOffset)
        {
            transform.position = new Vector3(x, yOffset, 0f);
            if (_meshRenderer != null)
            {
                _meshRenderer.sortingOrder = Mathf.RoundToInt((10f - yOffset) * 20f);
            }
        }

        public bool TryGetImpactTimeOffset(out float seconds)
        {
            seconds = _impactOffsetSeconds;
            return _hasImpactOffset;
        }

        private bool TrySetAnimation(string animName, bool loop)
        {
            if (_skeletonAnim == null || string.IsNullOrEmpty(animName)) return false;
            Spine.Animation found = _skeletonAnim.Skeleton.Data.FindAnimation(animName);
            if (found == null)
            {
                string key = _map.name + ":" + animName;
                if (WarnedMissingAnims.Add(key))
                {
                    Debug.LogWarning("[Spine38UnitVisual] 缺少动作 '" + animName + "'（映射表：" + _map.name + "），已安全降级。");
                }
                return false;
            }

            _skeletonAnim.AnimationState.SetAnimation(0, found, loop);
            return true;
        }

        private static float? ExtractImpactOffset(SkeletonData data, string attackAnimName, string eventName)
        {
            if (data == null || string.IsNullOrEmpty(attackAnimName) || string.IsNullOrEmpty(eventName)) return null;
            Spine.Animation anim = data.FindAnimation(attackAnimName);
            if (anim == null) return null;

            foreach (Timeline timeline in anim.Timelines)
            {
                EventTimeline evtTimeline = timeline as EventTimeline;
                if (evtTimeline == null) continue;
                for (int i = 0; i < evtTimeline.Events.Length; i++)
                {
                    if (evtTimeline.Events[i].Data.Name == eventName)
                    {
                        return evtTimeline.Frames[i];
                    }
                }
            }
            return null;
        }
    }
}
```

Create `Assets/_Project/Scripts/Editor/SpineAssetNormalizer.cs`:
```csharp
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ArknightsPlinko.Editor
{
    public static class SpineAssetNormalizer
    {
        private const string SpineEnemiesRoot = "Assets/_Project/Art/SpineEnemies";

        [MenuItem("Tools/Arknights Plinko/3. Normalize Spine 3.8 Assets")]
        public static void NormalizeAllSpineAssets()
        {
            if (!Directory.Exists(SpineEnemiesRoot))
            {
                Directory.CreateDirectory(SpineEnemiesRoot);
                AssetDatabase.Refresh();
                Debug.Log("[SpineAssetNormalizer] 已创建目录 " + SpineEnemiesRoot + "，请将 Ark-Unpacker 解包文件放入子目录后再运行。");
                return;
            }

            int renamedCount = 0;
            int textureFixedCount = 0;
            int materialFixedCount = 0;

            string[] atlasFiles = Directory.GetFiles(SpineEnemiesRoot, "*.atlas", SearchOption.AllDirectories);
            for (int i = 0; i < atlasFiles.Length; i++)
            {
                string src = atlasFiles[i].Replace("\\", "/");
                string dst = GetNormalizedAtlasPath(src);
                if (src != dst && !File.Exists(dst))
                {
                    File.Move(src, dst);
                    renamedCount++;
                }
            }

            AssetDatabase.Refresh();

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { SpineEnemiesRoot });
            for (int i = 0; i < texGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool changed = false;
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
                if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
                if (changed)
                {
                    importer.SaveAndReimport();
                    textureFixedCount++;
                }
            }

            Shader spineShader = Shader.Find("Spine/Skeleton");
            if (spineShader != null)
            {
                string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { SpineEnemiesRoot });
                for (int i = 0; i < matGuids.Length; i++)
                {
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(matGuids[i]));
                    if (mat != null && mat.shader != spineShader)
                    {
                        mat.shader = spineShader;
                        EditorUtility.SetDirty(mat);
                        materialFixedCount++;
                    }
                }
                AssetDatabase.SaveAssets();
            }

            Debug.Log("[SpineAssetNormalizer] 规范化完成：重命名 .atlas=" + renamedCount + "，修正贴图=" + textureFixedCount + "，修正 Spine/Skeleton 材质=" + materialFixedCount + "。");
        }

        public static string GetNormalizedAtlasPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return assetPath;
            if (assetPath.EndsWith(".atlas.txt")) return assetPath;
            if (assetPath.EndsWith(".atlas")) return assetPath + ".txt";
            return assetPath;
        }
    }
}
```

- [ ] **Step 5: Run EditMode tests to verify pass**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter "VisualAdapterTests|BattleSimulationTests" -testResults "d:\Arknights Idea\Logs\editmode-t6.xml" -logFile "d:\Arknights Idea\Logs\editmode-t6.log"
```
Expected: PASS (all VisualAdapterTests & BattleSimulationTests pass).

- [ ] **Step 6: Checkpoint / Commit**

```bash
git add Assets/_Project/Scripts/Battle/BattleSimulation.cs Assets/_Project/Scripts/Visual Assets/_Project/Scripts/Visual.Spine38 Assets/_Project/Scripts/Editor/SpineAssetNormalizer.cs Assets/_Project/Tests/EditMode/VisualAdapterTests.cs
git commit -m "feat(visual): add IUnitVisual placeholder, Spine 3.8 adapter, presenter, and atlas normalizer"
```

---

### Task 7: 观赏镜头、实时小地图、HUD、录屏调试栏与对局总控（`ArknightsPlinko.UI`）

**Files:**
- Create: `Assets/_Project/Scripts/UI/FrontlineCameraController.cs`
- Create: `Assets/_Project/Scripts/UI/TacticalMapUI.cs`
- Create: `Assets/_Project/Scripts/UI/FloatingDamageTextPool.cs`
- Create: `Assets/_Project/Scripts/UI/MatchHudController.cs`
- Create: `Assets/_Project/Scripts/UI/DebugControlBarUI.cs`
- Create: `Assets/_Project/Scripts/UI/MatchController.cs`
- Test: `Assets/_Project/Tests/EditMode/CameraAndTacticalMapTests.cs`

**Interfaces:**
- Consumes: `ArknightsPlinko.Data`, `ArknightsPlinko.Core`, `ArknightsPlinko.Plinko`, `ArknightsPlinko.Battle`, `ArknightsPlinko.Visual`, `Unity.TextMeshPro`
- Produces:
  - `FrontlineCameraController`: `ComputeClampedFrontlineX(IReadOnlyList<BattleUnitState> units, float laneLength, float halfViewWidth)` (pure static math), `Configure(Camera cam, float laneLength, float laneOriginX = 0f)`, `UpdateTracking(IReadOnlyList<BattleUnitState> units, float unscaledDt)`, `LockToFrontline()`
  - `TacticalMapUI`: `ComputeViewportNormalizedRange(float camLocalX, float halfViewWidth, float laneLength)` (pure static math), `Initialize(RectTransform mapRect, RectTransform viewportFrame, Color leftColor, Color rightColor)`, `Refresh(BattleSimulation sim, Camera battleCamera, float laneOriginX)`
  - `MatchController`: `StartMatch(MatchSetupSO setup)`, `RestartMatch()`, `SetTimeScale(float scale)`, `ManualSpawnUnit(FactionSide side, int slotIndex)`, `MatchPhase Phase`, `BattleSimulation Simulation`

- [ ] **Step 1: Write the failing EditMode tests for frontline camera & tactical map math**

Create `Assets/_Project/Tests/EditMode/CameraAndTacticalMapTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;
using ArknightsPlinko.UI;

namespace ArknightsPlinko.Tests.EditMode
{
    public class CameraAndTacticalMapTests
    {
        [Test]
        public void ComputeClampedFrontlineX_TracksMidpointOfFrontmostUnitsAndClampsBounds()
        {
            UnitDefinitionSO def = ScriptableObject.CreateInstance<UnitDefinitionSO>();
            def.maxHp = 100f;
            def.attackInterval = 2f;

            List<BattleUnitState> units = new List<BattleUnitState>
            {
                new BattleUnitState(1, FactionSide.Left, def, 10f, 0f, 0.5f),
                new BattleUnitState(2, FactionSide.Left, def, 18f, 0f, 0.5f),
                new BattleUnitState(3, FactionSide.Right, def, 26f, 0f, 0.5f),
                new BattleUnitState(4, FactionSide.Right, def, 34f, 0f, 0.5f)
            };

            // Frontmost left = 18, frontmost right = 26 -> midpoint = 22
            float mid = FrontlineCameraController.ComputeClampedFrontlineX(units, 40f, 8f);
            Assert.AreEqual(22f, mid, 0.001f);

            // Push both units near left edge -> clamped to halfViewWidth (8)
            List<BattleUnitState> edgeUnits = new List<BattleUnitState>
            {
                new BattleUnitState(5, FactionSide.Left, def, 1f, 0f, 0.5f),
                new BattleUnitState(6, FactionSide.Right, def, 2f, 0f, 0.5f)
            };
            float clamped = FrontlineCameraController.ComputeClampedFrontlineX(edgeUnits, 40f, 8f);
            Assert.AreEqual(8f, clamped, 0.001f);

            Object.DestroyImmediate(def);
        }

        [Test]
        public void TacticalMap_ComputeViewportNormalizedRange_ReturnsClampedZeroToOneSpan()
        {
            Vector2 range = TacticalMapUI.ComputeViewportNormalizedRange(20f, 8f, 40f);
            Assert.AreEqual(0.3f, range.x, 0.001f);
            Assert.AreEqual(0.7f, range.y, 0.001f);
        }
    }
}
```

- [ ] **Step 2: Run EditMode tests to confirm expected failure**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter CameraAndTacticalMapTests -testResults "d:\Arknights Idea\Logs\editmode-t7.xml" -logFile "d:\Arknights Idea\Logs\editmode-t7.log"
```
Expected: FAIL (`FrontlineCameraController`, `TacticalMapUI` not yet implemented).

- [ ] **Step 3: Implement `FrontlineCameraController.cs`, `TacticalMapUI.cs`, `FloatingDamageTextPool.cs`, `MatchHudController.cs`, `DebugControlBarUI.cs`, `MatchController.cs`**

Create `Assets/_Project/Scripts/UI/FrontlineCameraController.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class FrontlineCameraController : MonoBehaviour
    {
        private Camera _camera;
        private float _laneLength = 40f;
        private float _laneOriginX;
        private float _smoothVel;
        private bool _manualOverride;
        private Vector3 _lastDragPos;
        private bool _isDragging;

        public bool IsManualOverride => _manualOverride;

        public void Configure(Camera cam, float laneLength, float laneOriginX = 0f)
        {
            _camera = cam;
            _laneLength = Mathf.Max(1f, laneLength);
            _laneOriginX = laneOriginX;
            _manualOverride = false;
            if (_camera != null)
            {
                Vector3 pos = _camera.transform.position;
                pos.x = _laneOriginX + _laneLength * 0.5f;
                _camera.transform.position = pos;
            }
        }

        public void LockToFrontline()
        {
            _manualOverride = false;
            _smoothVel = 0f;
        }

        public void UpdateTracking(IReadOnlyList<BattleUnitState> units, float unscaledDt)
        {
            if (_camera == null) return;
            float halfW = _camera.orthographicSize * _camera.aspect;

            if (Input.GetKeyDown(KeyCode.Space))
            {
                LockToFrontline();
            }

            float keyPan = 0f;
            if (Input.GetKey(KeyCode.A)) keyPan -= 1f;
            if (Input.GetKey(KeyCode.D)) keyPan += 1f;
            if (Mathf.Abs(keyPan) > 0.01f)
            {
                _manualOverride = true;
                MoveCameraX(_camera.transform.position.x + keyPan * 14f * unscaledDt, halfW);
                return;
            }

            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                _isDragging = true;
                _manualOverride = true;
                _lastDragPos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                _isDragging = false;
            }

            if (_isDragging)
            {
                Vector3 delta = Input.mousePosition - _lastDragPos;
                _lastDragPos = Input.mousePosition;
                float worldPerPixel = (halfW * 2f) / Mathf.Max(1f, Screen.width);
                MoveCameraX(_camera.transform.position.x - delta.x * worldPerPixel, halfW);
                return;
            }

            if (_manualOverride) return;

            float targetLocalX = ComputeClampedFrontlineX(units, _laneLength, halfW);
            float currentLocalX = _camera.transform.position.x - _laneOriginX;
            float nextLocalX = Mathf.SmoothDamp(currentLocalX, targetLocalX, ref _smoothVel, 0.35f, Mathf.Infinity, Mathf.Max(0.001f, unscaledDt));
            MoveCameraX(_laneOriginX + nextLocalX, halfW);
        }

        private void MoveCameraX(float worldX, float halfW)
        {
            float minX = _laneOriginX + Mathf.Min(halfW, _laneLength * 0.5f);
            float maxX = _laneOriginX + Mathf.Max(_laneLength - halfW, _laneLength * 0.5f);
            Vector3 pos = _camera.transform.position;
            pos.x = Mathf.Clamp(worldX, minX, maxX);
            _camera.transform.position = pos;
        }

        public static float ComputeClampedFrontlineX(IReadOnlyList<BattleUnitState> units, float laneLength, float halfViewWidth)
        {
            float maxLeft = 0f;
            float minRight = laneLength;
            bool hasLeft = false;
            bool hasRight = false;

            if (units != null)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    BattleUnitState u = units[i];
                    if (!u.IsAlive) continue;
                    if (u.Side == FactionSide.Left)
                    {
                        if (!hasLeft || u.X > maxLeft) maxLeft = u.X;
                        hasLeft = true;
                    }
                    else
                    {
                        if (!hasRight || u.X < minRight) minRight = u.X;
                        hasRight = true;
                    }
                }
            }

            float rawMid = (hasLeft || hasRight) ? (maxLeft + minRight) * 0.5f : laneLength * 0.5f;
            if (halfViewWidth * 2f >= laneLength) return laneLength * 0.5f;
            return Mathf.Clamp(rawMid, halfViewWidth, laneLength - halfViewWidth);
        }
    }
}
```

Create `Assets/_Project/Scripts/UI/TacticalMapUI.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class TacticalMapUI : MonoBehaviour
    {
        [SerializeField] private RectTransform mapContainer;
        [SerializeField] private RectTransform viewportFrame;

        private readonly List<Image> _dotPool = new List<Image>();
        private Color _leftColor = Color.green;
        private Color _rightColor = Color.yellow;

        public void Initialize(RectTransform container, RectTransform frame, Color leftColor, Color rightColor)
        {
            mapContainer = container;
            viewportFrame = frame;
            _leftColor = leftColor;
            _rightColor = rightColor;
        }

        public void Refresh(BattleSimulation sim, Camera battleCamera, float laneOriginX)
        {
            if (sim == null || mapContainer == null) return;

            IReadOnlyList<BattleUnitState> units = sim.Units;
            int activeDots = 0;
            float width = mapContainer.rect.width;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnitState u = units[i];
                if (!u.IsAlive) continue;

                Image dot = GetOrCreateDot(activeDots++);
                dot.gameObject.SetActive(true);
                dot.color = u.Side == FactionSide.Left ? _leftColor : _rightColor;
                float nx = Mathf.Clamp01(u.X / Mathf.Max(0.01f, sim.LaneLength));
                dot.rectTransform.anchoredPosition = new Vector2((nx - 0.5f) * width, u.VisualYOffset * 12f);
            }

            for (int i = activeDots; i < _dotPool.Count; i++)
            {
                _dotPool[i].gameObject.SetActive(false);
            }

            if (viewportFrame != null && battleCamera != null)
            {
                float halfW = battleCamera.orthographicSize * battleCamera.aspect;
                Vector2 span = ComputeViewportNormalizedRange(battleCamera.transform.position.x - laneOriginX, halfW, sim.LaneLength);
                viewportFrame.anchorMin = new Vector2(span.x, 0f);
                viewportFrame.anchorMax = new Vector2(span.y, 1f);
                viewportFrame.offsetMin = Vector2.zero;
                viewportFrame.offsetMax = Vector2.zero;
            }
        }

        public static Vector2 ComputeViewportNormalizedRange(float camLocalX, float halfViewWidth, float laneLength)
        {
            float safeLen = Mathf.Max(0.01f, laneLength);
            float minN = Mathf.Clamp01((camLocalX - halfViewWidth) / safeLen);
            float maxN = Mathf.Clamp01((camLocalX + halfViewWidth) / safeLen);
            return new Vector2(minN, maxN);
        }

        private Image GetOrCreateDot(int index)
        {
            while (_dotPool.Count <= index)
            {
                GameObject go = new GameObject("MapDot_" + _dotPool.Count);
                go.transform.SetParent(mapContainer, false);
                Image img = go.AddComponent<Image>();
                img.rectTransform.sizeDelta = new Vector2(4f, 10f);
                _dotPool.Add(img);
            }
            return _dotPool[index];
        }
    }
}
```

Create `Assets/_Project/Scripts/UI/FloatingDamageTextPool.cs`:
```csharp
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ArknightsPlinko.UI
{
    public sealed class FloatingDamageTextPool : MonoBehaviour
    {
        private sealed class ActivePopup
        {
            public TextMeshPro Label;
            public float Elapsed;
            public Vector3 StartPos;
        }

        private readonly Stack<TextMeshPro> _inactive = new Stack<TextMeshPro>();
        private readonly List<ActivePopup> _active = new List<ActivePopup>();

        public void Spawn(Vector3 worldPos, float damage, bool isShielded)
        {
            TextMeshPro label = _inactive.Count > 0 ? _inactive.Pop() : CreatePopup();
            label.gameObject.SetActive(true);
            label.text = Mathf.RoundToInt(damage).ToString();
            label.color = isShielded ? new Color(0.45f, 0.85f, 1f, 1f) : new Color(1f, 0.92f, 0.45f, 1f);
            label.transform.position = worldPos + new Vector3(0f, 1.1f, 0f);
            _active.Add(new ActivePopup { Label = label, Elapsed = 0f, StartPos = label.transform.position });
        }

        public void ClearAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                _active[i].Label.gameObject.SetActive(false);
                _inactive.Push(_active[i].Label);
            }
            _active.Clear();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActivePopup p = _active[i];
                p.Elapsed += dt;
                float t = p.Elapsed / 0.55f;
                if (t >= 1f)
                {
                    p.Label.gameObject.SetActive(false);
                    _inactive.Push(p.Label);
                    _active.RemoveAt(i);
                    continue;
                }

                p.Label.transform.position = p.StartPos + new Vector3(0f, t * 0.9f, 0f);
                Color c = p.Label.color;
                p.Label.color = new Color(c.r, c.g, c.b, 1f - t);
            }
        }

        private TextMeshPro CreatePopup()
        {
            GameObject go = new GameObject("DmgPopup");
            go.transform.SetParent(transform, false);
            go.layer = 14; // BattleVfx
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.fontSize = 3.2f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.sortingOrder = 600;
            return tmp;
        }
    }
}
```

Create `Assets/_Project/Scripts/UI/MatchHudController.cs`:
```csharp
using TMPro;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class MatchHudController : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI leftFactionTitle;
        [SerializeField] private TextMeshProUGUI rightFactionTitle;
        [SerializeField] private TextMeshProUGUI leftBaseHpText;
        [SerializeField] private TextMeshProUGUI rightBaseHpText;
        [SerializeField] private TextMeshProUGUI leftSkillText;
        [SerializeField] private TextMeshProUGUI rightSkillText;
        [SerializeField] private TextMeshProUGUI[] leftSlotChargeTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] rightSlotChargeTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI victoryBannerText;
        [SerializeField] private GameObject victoryBannerRoot;

        private MatchEventBus _bus;
        private MatchSetupSO _setup;

        public void ConfigureReferences(
            TextMeshProUGUI leftTitle, TextMeshProUGUI rightTitle,
            TextMeshProUGUI leftHp, TextMeshProUGUI rightHp,
            TextMeshProUGUI leftSkill, TextMeshProUGUI rightSkill,
            TextMeshProUGUI[] leftSlots, TextMeshProUGUI[] rightSlots,
            GameObject victoryRoot, TextMeshProUGUI victoryText)
        {
            leftFactionTitle = leftTitle;
            rightFactionTitle = rightTitle;
            leftBaseHpText = leftHp;
            rightBaseHpText = rightHp;
            leftSkillText = leftSkill;
            rightSkillText = rightSkill;
            leftSlotChargeTexts = leftSlots;
            rightSlotChargeTexts = rightSlots;
            victoryBannerRoot = victoryRoot;
            victoryBannerText = victoryText;
        }

        public void Bind(MatchSetupSO setup, MatchEventBus bus)
        {
            Unbind();
            _setup = setup;
            _bus = bus;

            if (leftFactionTitle != null) leftFactionTitle.text = setup.leftFaction.factionName;
            if (rightFactionTitle != null) rightFactionTitle.text = setup.rightFaction.factionName;
            if (leftBaseHpText != null) leftBaseHpText.text = Mathf.RoundToInt(setup.leftFaction.baseMaxHp).ToString();
            if (rightBaseHpText != null) rightBaseHpText.text = Mathf.RoundToInt(setup.rightFaction.baseMaxHp).ToString();
            if (victoryBannerRoot != null) victoryBannerRoot.SetActive(false);

            _bus.Subscribe<BaseDamagedEvent>(OnBaseDamaged);
            _bus.Subscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
            _bus.Subscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
            _bus.Subscribe<MatchEndedEvent>(OnMatchEnded);
        }

        public void Unbind()
        {
            if (_bus == null) return;
            _bus.Unsubscribe<BaseDamagedEvent>(OnBaseDamaged);
            _bus.Unsubscribe<FactionSkillStateChangedEvent>(OnSkillChanged);
            _bus.Unsubscribe<UnitChargeChangedEvent>(OnUnitChargeChanged);
            _bus.Unsubscribe<MatchEndedEvent>(OnMatchEnded);
            _bus = null;
        }

        private void OnUnitChargeChanged(UnitChargeChangedEvent evt)
        {
            TextMeshProUGUI[] arr = evt.Side == FactionSide.Left ? leftSlotChargeTexts : rightSlotChargeTexts;
            if (arr == null || evt.SlotIndex < 0 || evt.SlotIndex >= arr.Length || arr[evt.SlotIndex] == null) return;
            arr[evt.SlotIndex].text = evt.IsLocked
                ? "LOCK " + Mathf.RoundToInt(evt.UnlockProgress * 100f) + "%"
                : evt.CurrentBalls + "/" + evt.CostBalls;
        }

        private void OnBaseDamaged(BaseDamagedEvent evt)
        {
            TextMeshProUGUI target = evt.Side == FactionSide.Left ? leftBaseHpText : rightBaseHpText;
            if (target != null) target.text = Mathf.CeilToInt(evt.CurrentHp).ToString();
        }

        private void OnSkillChanged(FactionSkillStateChangedEvent evt)
        {
            TextMeshProUGUI target = evt.Side == FactionSide.Left ? leftSkillText : rightSkillText;
            if (target == null || _setup == null) return;
            string name = evt.Side == FactionSide.Left ? _setup.leftFaction.factionSkill.skillName : _setup.rightFaction.factionSkill.skillName;
            string activeTag = evt.IsActive ? " [激活 " + evt.RemainingSeconds.ToString("0.0") + "s]" : string.Empty;
            target.text = name + " +" + Mathf.RoundToInt(evt.StackPercent) + "%  (" + evt.CurrentCharge + "/" + evt.RequiredCharge + ")" + activeTag;
        }

        private void OnMatchEnded(MatchEndedEvent evt)
        {
            if (victoryBannerRoot != null) victoryBannerRoot.SetActive(true);
            if (victoryBannerText != null && _setup != null)
            {
                string winnerName = evt.Winner == FactionSide.Left ? _setup.leftFaction.factionName : _setup.rightFaction.factionName;
                victoryBannerText.text = winnerName + " 获胜！";
            }
        }
    }
}
```

Create `Assets/_Project/Scripts/UI/DebugControlBarUI.cs`:
```csharp
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.UI
{
    public sealed class DebugControlBarUI : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private MatchController controller;
        [SerializeField] private List<FactionDefinitionSO> availableFactions = new List<FactionDefinitionSO>();
        [SerializeField] private TMP_Dropdown leftFactionDropdown;
        [SerializeField] private TMP_Dropdown rightFactionDropdown;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button speed1xButton;
        [SerializeField] private Button speed2xButton;
        [SerializeField] private Button speed4xButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button[] leftSpawnButtons = new Button[4];
        [SerializeField] private Button[] rightSpawnButtons = new Button[4];

        public void ConfigureReferences(
            GameObject root, MatchController matchController, List<FactionDefinitionSO> factions,
            TMP_Dropdown leftDd, TMP_Dropdown rightDd,
            Button pauseBtn, Button s1Btn, Button s2Btn, Button s4Btn, Button restartBtn,
            Button[] leftSpawns, Button[] rightSpawns)
        {
            panelRoot = root;
            controller = matchController;
            availableFactions = factions;
            leftFactionDropdown = leftDd;
            rightFactionDropdown = rightDd;
            pauseButton = pauseBtn;
            speed1xButton = s1Btn;
            speed2xButton = s2Btn;
            speed4xButton = s4Btn;
            restartButton = restartBtn;
            leftSpawnButtons = leftSpawns;
            rightSpawnButtons = rightSpawns;
        }

        private void Start()
        {
            BindFactionDropdown(leftFactionDropdown, FactionSide.Left, 0);
            BindFactionDropdown(rightFactionDropdown, FactionSide.Right, availableFactions.Count > 1 ? 1 : 0);

            BindSpeedButton(pauseButton, 0f);
            BindSpeedButton(speed1xButton, 1f);
            BindSpeedButton(speed2xButton, 2f);
            BindSpeedButton(speed4xButton, 4f);

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(() => controller?.RestartMatch());
            }

            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                BindSpawnButton(leftSpawnButtons != null && i < leftSpawnButtons.Length ? leftSpawnButtons[i] : null, FactionSide.Left, slot);
                BindSpawnButton(rightSpawnButtons != null && i < rightSpawnButtons.Length ? rightSpawnButtons[i] : null, FactionSide.Right, slot);
            }
        }

        private void BindFactionDropdown(TMP_Dropdown dropdown, FactionSide side, int initialIndex)
        {
            if (dropdown == null || availableFactions == null || availableFactions.Count == 0) return;
            dropdown.ClearOptions();
            List<string> labels = new List<string>(availableFactions.Count);
            for (int i = 0; i < availableFactions.Count; i++)
            {
                labels.Add(availableFactions[i] != null ? availableFactions[i].factionName : "None");
            }
            dropdown.AddOptions(labels);
            dropdown.SetValueWithoutNotify(Mathf.Clamp(initialIndex, 0, availableFactions.Count - 1));
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.onValueChanged.AddListener(index =>
            {
                if (index >= 0 && index < availableFactions.Count)
                {
                    controller?.SelectFactionAndRestart(side, availableFactions[index]);
                }
            });
        }

        private void BindSpeedButton(Button btn, float scale)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => controller?.SetTimeScale(scale));
        }

        private void BindSpawnButton(Button btn, FactionSide side, int slotIndex)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => controller?.ManualSpawnUnit(side, slotIndex));
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.H) && panelRoot != null)
            {
                panelRoot.SetActive(!panelRoot.activeSelf);
            }
        }
    }
}
```

Create `Assets/_Project/Scripts/UI/MatchController.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;
using ArknightsPlinko.Battle;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.UI
{
    public sealed class MatchController : MonoBehaviour
    {
        [SerializeField] private MatchSetupSO defaultMatchSetup;
        [SerializeField] private FactionPlinkoRig leftPlinkoRig;
        [SerializeField] private FactionPlinkoRig rightPlinkoRig;
        [SerializeField] private BattleScenePresenter battlePresenter;
        [SerializeField] private Camera battleCamera;
        [SerializeField] private FrontlineCameraController cameraController;
        [SerializeField] private TacticalMapUI tacticalMap;
        [SerializeField] private FloatingDamageTextPool damagePopups;
        [SerializeField] private MatchHudController hudController;
        [SerializeField] private float battleLaneOriginX = 0f;
        [SerializeField] private float battleLaneBaseY = -12f;

        private MatchSetupSO _activeSetup;
        private MatchEventBus _bus;
        private TimeScaleController _timeScale;
        private DeterministicRng _rng;

        public MatchPhase Phase { get; private set; } = MatchPhase.Setup;
        public BattleSimulation Simulation { get; private set; }
        public MatchEventBus EventBus => _bus;

        public void ConfigureReferences(
            MatchSetupSO setup, FactionPlinkoRig leftRig, FactionPlinkoRig rightRig,
            BattleScenePresenter presenter, Camera bCam, FrontlineCameraController camCtrl,
            TacticalMapUI mapUi, FloatingDamageTextPool popups, MatchHudController hud)
        {
            defaultMatchSetup = setup;
            leftPlinkoRig = leftRig;
            rightPlinkoRig = rightRig;
            battlePresenter = presenter;
            battleCamera = bCam;
            cameraController = camCtrl;
            tacticalMap = mapUi;
            damagePopups = popups;
            hudController = hud;
        }

        private void Start()
        {
            if (defaultMatchSetup != null)
            {
                StartMatch(defaultMatchSetup);
            }
        }

        private void OnDestroy()
        {
            CleanupCurrentMatch();
            TimeScaleController.ResetGlobalTime();
        }

        public bool StartMatch(MatchSetupSO setup)
        {
            CleanupCurrentMatch();
            Phase = MatchPhase.Setup;

            if (!MatchValidator.Validate(setup, out List<string> errors))
            {
                Debug.LogError("[MatchController] 配置校验失败，已阻断启动：\n- " + string.Join("\n- ", errors));
                return false;
            }

            _activeSetup = setup;
            _bus = new MatchEventBus();
            _timeScale = new TimeScaleController();
            _timeScale.Reset();

            int seed = setup.useFixedSeed ? setup.randomSeed : System.Environment.TickCount;
            _rng = new DeterministicRng(seed);

            Simulation = new BattleSimulation(setup, _bus, _rng);
            Simulation.CustomWindupResolver = UnitVisualFactory.ResolveWindupSeconds;

            _bus.Subscribe<UnitDamagedEvent>(OnUnitDamaged);
            _bus.Subscribe<MatchEndedEvent>(OnMatchEnded);

            if (leftPlinkoRig != null)
            {
                leftPlinkoRig.Initialize(FactionSide.Left, setup.leftFaction, setup.plinkoConfig, _bus, new DeterministicRng(seed + 101));
                leftPlinkoRig.SetRunning(true);
            }
            if (rightPlinkoRig != null)
            {
                rightPlinkoRig.Initialize(FactionSide.Right, setup.rightFaction, setup.plinkoConfig, _bus, new DeterministicRng(seed + 202));
                rightPlinkoRig.SetRunning(true);
            }

            if (battlePresenter != null)
            {
                battlePresenter.Initialize(Simulation, _bus, setup.leftFaction.themeColor, setup.rightFaction.themeColor, battleLaneOriginX, battleLaneBaseY);
            }
            if (cameraController != null)
            {
                cameraController.Configure(battleCamera, setup.laneLength, battleLaneOriginX);
            }
            if (tacticalMap != null)
            {
                tacticalMap.Initialize(tacticalMap.GetComponent<RectTransform>(), tacticalMap.transform.childCount > 0 ? tacticalMap.transform.GetChild(0) as RectTransform : null, setup.leftFaction.themeColor, setup.rightFaction.themeColor);
            }
            if (hudController != null)
            {
                hudController.Bind(setup, _bus);
            }

            Phase = MatchPhase.Running;
            return true;
        }

        public void RestartMatch()
        {
            if (_activeSetup != null) StartMatch(_activeSetup);
        }

        public void SelectFactionAndRestart(FactionSide side, FactionDefinitionSO faction)
        {
            if (_activeSetup == null || faction == null) return;
            MatchSetupSO runtimeSetup = ScriptableObject.Instantiate(_activeSetup);
            if (side == FactionSide.Left) runtimeSetup.leftFaction = faction;
            else runtimeSetup.rightFaction = faction;
            StartMatch(runtimeSetup);
        }

        public void SetTimeScale(float scale)
        {
            _timeScale?.SetScale(scale);
        }

        public void ManualSpawnUnit(FactionSide side, int slotIndex)
        {
            if (Phase != MatchPhase.Running || Simulation == null || _activeSetup == null) return;
            FactionDefinitionSO faction = side == FactionSide.Left ? _activeSetup.leftFaction : _activeSetup.rightFaction;
            if (slotIndex < 0 || slotIndex >= faction.roster.Length) return;
            Simulation.EnqueueSpawn(side, faction.roster[slotIndex]);
        }

        private void FixedUpdate()
        {
            if (Phase != MatchPhase.Running || Simulation == null) return;
            Simulation.Tick(Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            if (Simulation == null) return;
            battlePresenter?.SyncFromSimulation();
            cameraController?.UpdateTracking(Simulation.Units, Time.unscaledDeltaTime);
            tacticalMap?.Refresh(Simulation, battleCamera, battleLaneOriginX);
        }

        private void OnUnitDamaged(UnitDamagedEvent evt)
        {
            if (damagePopups != null)
            {
                damagePopups.Spawn(new Vector3(battleLaneOriginX + evt.X, battleLaneBaseY + evt.VisualYOffset, 0f), evt.DamageDealt, evt.ShieldAbsorbed > 0f);
            }
        }

        private void OnMatchEnded(MatchEndedEvent evt)
        {
            Phase = MatchPhase.Ended;
            leftPlinkoRig?.SetRunning(false);
            rightPlinkoRig?.SetRunning(false);
        }

        private void CleanupCurrentMatch()
        {
            hudController?.Unbind();
            damagePopups?.ClearAll();
            battlePresenter?.ClearAll();
            leftPlinkoRig?.SetRunning(false);
            rightPlinkoRig?.SetRunning(false);

            if (_bus != null)
            {
                _bus.Unsubscribe<UnitDamagedEvent>(OnUnitDamaged);
                _bus.Unsubscribe<MatchEndedEvent>(OnMatchEnded);
                _bus.Clear();
            }

            Simulation?.Dispose();
            Simulation = null;
        }
    }
}
```

- [ ] **Step 4: Run EditMode tests to verify pass**

Run:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testFilter CameraAndTacticalMapTests -testResults "d:\Arknights Idea\Logs\editmode-t7.xml" -logFile "d:\Arknights Idea\Logs\editmode-t7.log"
```
Expected: PASS (2 tests passed).

- [ ] **Step 5: Checkpoint / Commit**

```bash
git add Assets/_Project/Scripts/UI Assets/_Project/Tests/EditMode/CameraAndTacticalMapTests.cs
git commit -m "feat(ui): implement frontline camera, tactical minimap, HUD, debug bar, and MatchController"
```

---

### Task 8: 内置示例阵营生成器、`ArenaMain.unity` 一键构建与端到端闭环 PlayMode 测试

**Files:**
- Create: `Assets/_Project/Scripts/Editor/MvpSampleAssetsGenerator.cs`
- Create: `Assets/_Project/Tests/PlayMode/FullMatchEndToEndPlayModeTests.cs`

**Interfaces:**
- Consumes: `ArknightsPlinko.Data`, `ArknightsPlinko.Core`, `ArknightsPlinko.Plinko`, `ArknightsPlinko.Battle`, `ArknightsPlinko.Visual`, `ArknightsPlinko.UI`, `ArknightsPlinko.Editor.ProjectSettingsBootstrapper`
- Produces:
  - Editor menu `Tools/Arknights Plinko/2. Generate Sample Assets & ArenaMain Scene` generating:
    - `Assets/_Project/ScriptableObjects/Factions/Faction_Guerrillas_Placeholder.asset` & `Faction_Mercenaries_Placeholder.asset` (4 archetype units each)
    - `Assets/_Project/ScriptableObjects/Plinko/PlinkoConfig_Default.asset`
    - `Assets/_Project/ScriptableObjects/Matches/MatchSetup_Default.asset`
    - `Assets/_Project/Scenes/ArenaMain.unity` (complete playable split-screen scene ready for Play button)

- [ ] **Step 1: Write the failing end-to-end PlayMode integration test**

Create `Assets/_Project/Tests/PlayMode/FullMatchEndToEndPlayModeTests.cs`:

```csharp
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.UI;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Tests.PlayMode
{
    public class FullMatchEndToEndPlayModeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TimeScaleController.ResetGlobalTime();
            for (int i = 0; i < _cleanup.Count; i++)
            {
                if (_cleanup[i] != null) Object.Destroy(_cleanup[i]);
            }
            _cleanup.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator AutomatedFullMatchAt4x_ReachesVictoryCleanlyAndRestarts()
        {
            MatchSetupSO setup = CreateFastDemoSetup();

            GameObject root = Track(new GameObject("E2EMatchRoot"));
            GameObject leftRigGo = Track(new GameObject("LeftRig"));
            leftRigGo.transform.position = new Vector3(-6f, 0f, 0f);
            FactionPlinkoRig leftRig = leftRigGo.AddComponent<FactionPlinkoRig>();

            GameObject rightRigGo = Track(new GameObject("RightRig"));
            rightRigGo.transform.position = new Vector3(6f, 0f, 0f);
            FactionPlinkoRig rightRig = rightRigGo.AddComponent<FactionPlinkoRig>();

            GameObject presenterGo = Track(new GameObject("BattlePresenter"));
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();

            MatchController controller = root.AddComponent<MatchController>();
            controller.ConfigureReferences(setup, leftRig, rightRig, presenter, null, null, null, null, null);

            Assert.IsTrue(controller.StartMatch(setup), "Valid MatchSetupSO must start cleanly.");
            controller.SetTimeScale(4f);

            float realTimeout = 20f;
            float elapsedReal = 0f;
            while (controller.Phase == MatchPhase.Running && elapsedReal < realTimeout)
            {
                elapsedReal += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(MatchPhase.Ended, controller.Phase, "Full match at 4x must finish within timeout.");
            Assert.IsTrue(controller.Simulation.IsEnded);
            Assert.IsNotNull(controller.Simulation.Winner);

            // Verify clean restart resets bases and enters Running again
            controller.RestartMatch();
            Assert.AreEqual(MatchPhase.Running, controller.Phase);
            Assert.AreEqual(setup.leftFaction.baseMaxHp, controller.Simulation.LeftBase.CurrentHp, 0.001f);
            Assert.AreEqual(setup.rightFaction.baseMaxHp, controller.Simulation.RightBase.CurrentHp, 0.001f);
        }

        private MatchSetupSO CreateFastDemoSetup()
        {
            MatchSetupSO setup = Track(ScriptableObject.CreateInstance<MatchSetupSO>());
            setup.laneLength = 16f;
            setup.maxUnitsPerSide = 60;
            setup.useFixedSeed = true;
            setup.randomSeed = 20261219;

            PlinkoBoardConfigSO plinko = Track(ScriptableObject.CreateInstance<PlinkoBoardConfigSO>());
            plinko.upperSupplyInterval = 0.4f;
            plinko.upperInitialSupply = 8;
            plinko.lowerLaunchInterval = 0.15f;
            setup.plinkoConfig = plinko;

            setup.leftFaction = CreateDemoFaction("left_demo", "游击纵队(演示)", new Color(0.55f, 0.72f, 0.32f), 400f, 1.35f);
            setup.rightFaction = CreateDemoFaction("right_demo", "战术佣兵(演示)", new Color(0.92f, 0.62f, 0.22f), 320f, 1.0f);
            return setup;
        }

        private FactionDefinitionSO CreateDemoFaction(string id, string name, Color col, float baseHp, float powerScale)
        {
            FactionDefinitionSO f = Track(ScriptableObject.CreateInstance<FactionDefinitionSO>());
            f.factionId = id;
            f.factionName = name;
            f.themeColor = col;
            f.baseMaxHp = baseHp;
            f.factionSkill = Track(ScriptableObject.CreateInstance<StatBuffFactionSkillSO>());
            f.roster = new UnitDefinitionSO[4];

            for (int i = 0; i < 4; i++)
            {
                UnitDefinitionSO u = Track(ScriptableObject.CreateInstance<UnitDefinitionSO>());
                u.unitId = id + "_t" + (i + 1);
                u.displayName = u.unitId;
                u.tier = i + 1;
                u.archetype = (UnitArchetype)i;
                u.plinkoBallCost = i < 2 ? 1 : 2;
                u.unlockAtSeconds = i < 2 ? 0f : 3f;
                u.maxHp = 120f * (i + 1) * powerScale;
                u.initialShield = i == 2 ? 80f : 0f;
                u.attackDamage = 35f * (i + 1) * powerScale;
                u.attackInterval = 1.2f;
                u.attackRange = i == 1 ? 5.5f : 1.8f;
                u.maxTargets = i >= 2 ? 3 : 1;
                u.moveSpeed = 3.2f;
                u.projectileSpeed = i == 1 ? 12f : 0f;
                u.placeholderColor = col;
                f.roster[i] = u;
            }

            return f;
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }
    }
}
```

- [ ] **Step 2: Implement `MvpSampleAssetsGenerator.cs` to one-click generate sample factions and `ArenaMain.unity`**

Create `Assets/_Project/Scripts/Editor/MvpSampleAssetsGenerator.cs`:

```csharp
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ArknightsPlinko.Data;
using ArknightsPlinko.Plinko;
using ArknightsPlinko.UI;
using ArknightsPlinko.Visual;

namespace ArknightsPlinko.Editor
{
    public static class MvpSampleAssetsGenerator
    {
        private const string SoRoot = "Assets/_Project/ScriptableObjects";
        private const string ScenePath = "Assets/_Project/Scenes/ArenaMain.unity";

        [MenuItem("Tools/Arknights Plinko/2. Generate Sample Assets & ArenaMain Scene")]
        public static void GenerateAll()
        {
            ProjectSettingsBootstrapper.ApplyProjectSettings();
            EnsureDirectories();

            PlinkoBoardConfigSO plinkoConfig = CreateOrLoadAsset<PlinkoBoardConfigSO>(SoRoot + "/Plinko/PlinkoConfig_Default.asset");

            StatBuffFactionSkillSO guerrillaSkill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SoRoot + "/Skills/Skill_TacticalOrder.asset");
            guerrillaSkill.skillName = "战术命令";
            guerrillaSkill.ballsRequired = 10;
            guerrillaSkill.stackPercentPerBall = 2f;
            guerrillaSkill.baseDurationSeconds = 5f;
            guerrillaSkill.baseAttackBonusPercent = 20f;
            guerrillaSkill.stackToAttackRatio = 0.5f;
            guerrillaSkill.stackToDurationRatio = 1.0f;
            EditorUtility.SetDirty(guerrillaSkill);

            StatBuffFactionSkillSO mercSkill = CreateOrLoadAsset<StatBuffFactionSkillSO>(SoRoot + "/Skills/Skill_DroneSupport.asset");
            mercSkill.skillName = "协同支援";
            mercSkill.ballsRequired = 10;
            mercSkill.stackPercentPerBall = 2.5f;
            mercSkill.baseDurationSeconds = 5f;
            mercSkill.baseAttackBonusPercent = 18f;
            mercSkill.stackToAttackRatio = 0.55f;
            mercSkill.stackToDurationRatio = 0.9f;
            EditorUtility.SetDirty(mercSkill);

            Color olive = new Color(0.56f, 0.72f, 0.30f, 1f);
            Color amber = new Color(0.95f, 0.62f, 0.20f, 1f);

            FactionDefinitionSO guerrillas = CreateFaction(
                "guerrillas", "游击纵队", olive, 2500f, guerrillaSkill,
                new[]
                {
                    CreateUnit("guerrilla_warrior", "游击队战士", 1, UnitArchetype.Melee, 1, 0f, 220f, 0f, 35f, 2.0f, 1.5f, 3, 1.6f, 0.2f, 0.1f, 0f, 1.0f, olive),
                    CreateUnit("guerrilla_sniper", "游击队狙击手", 2, UnitArchetype.Ranged, 1, 0f, 125f, 0f, 40f, 2.8f, 7.7f, 1, 1.1f, 0.1f, 0f, 14f, 0.95f, olive * 1.1f),
                    CreateUnit("guerrilla_shield", "游击队盾卫", 3, UnitArchetype.ShieldTank, 7, 120f, 2500f, 500f, 120f, 3.0f, 1.8f, 5, 1.6f, 0.45f, 0.7f, 0f, 1.25f, olive * 0.85f),
                    CreateUnit("guerrilla_patriot", "爱国者(占位)", 4, UnitArchetype.Boss, 15, 180f, 4000f, 0f, 280f, 2.5f, 2.2f, 5, 2.0f, 0.85f, 0.9f, 0f, 1.55f, new Color(0.75f, 0.22f, 0.22f, 1f))
                });

            FactionDefinitionSO mercenaries = CreateFaction(
                "mercenaries", "战术佣兵", amber, 2500f, mercSkill,
                new[]
                {
                    CreateUnit("merc_hound", "战术猎犬", 1, UnitArchetype.Melee, 1, 0f, 180f, 0f, 32f, 1.5f, 1.3f, 1, 2.4f, 0.15f, 0f, 0f, 0.85f, amber),
                    CreateUnit("merc_crossbow", "战术弩手", 2, UnitArchetype.Ranged, 2, 0f, 170f, 0f, 48f, 2.5f, 7.5f, 1, 1.2f, 0.15f, 0f, 14f, 0.95f, amber * 1.1f),
                    CreateUnit("merc_defender", "战术防御者", 3, UnitArchetype.ShieldTank, 8, 120f, 2600f, 600f, 110f, 3.0f, 1.8f, 4, 1.4f, 0.4f, 0.75f, 0f, 1.25f, amber * 0.85f),
                    CreateUnit("merc_commander", "佣兵统领(占位)", 4, UnitArchetype.Boss, 15, 180f, 3900f, 200f, 270f, 2.4f, 2.3f, 5, 1.9f, 0.8f, 0.85f, 0f, 1.55f, new Color(0.95f, 0.45f, 0.15f, 1f))
                });

            MatchSetupSO matchSetup = CreateOrLoadAsset<MatchSetupSO>(SoRoot + "/Matches/MatchSetup_Default.asset");
            matchSetup.leftFaction = guerrillas;
            matchSetup.rightFaction = mercenaries;
            matchSetup.plinkoConfig = plinkoConfig;
            matchSetup.laneLength = 40f;
            matchSetup.maxUnitsPerSide = 120;
            EditorUtility.SetDirty(matchSetup);

            AssetDatabase.SaveAssets();
            BuildArenaScene(matchSetup);
            Debug.Log("[MvpSampleAssetsGenerator] 已生成 2 套占位阵营资产并构建可运行场景：" + ScenePath);
        }

        private static void BuildArenaScene(MatchSetupSO matchSetup)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Plinko Camera (Upper Half)
            GameObject plinkoCamGo = new GameObject("PlinkoCamera");
            Camera plinkoCam = plinkoCamGo.AddComponent<Camera>();
            plinkoCam.orthographic = true;
            plinkoCam.orthographicSize = 4.2f;
            plinkoCam.rect = new Rect(0f, 0.50f, 1f, 0.50f);
            plinkoCam.clearFlags = CameraClearFlags.SolidColor;
            plinkoCam.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 1f);
            plinkoCam.cullingMask = (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11);
            plinkoCamGo.transform.position = new Vector3(0f, 0.2f, -10f);

            // 2. Battle Camera (Lower Half)
            GameObject battleCamGo = new GameObject("BattleCamera");
            Camera battleCam = battleCamGo.AddComponent<Camera>();
            battleCam.orthographic = true;
            battleCam.orthographicSize = 4.0f;
            battleCam.rect = new Rect(0f, 0.00f, 1f, 0.50f);
            battleCam.clearFlags = CameraClearFlags.SolidColor;
            battleCam.backgroundColor = new Color(0.86f, 0.88f, 0.90f, 1f);
            battleCam.cullingMask = (1 << 12) | (1 << 13) | (1 << 14);
            battleCamGo.transform.position = new Vector3(20f, -11.0f, -10f);
            FrontlineCameraController camCtrl = battleCamGo.AddComponent<FrontlineCameraController>();

            // 3. Plinko Rigs (Left & Right separated in upper world)
            GameObject leftRigGo = new GameObject("LeftPlinkoRig");
            leftRigGo.transform.position = new Vector3(-7.6f, 0f, 0f);
            FactionPlinkoRig leftRig = leftRigGo.AddComponent<FactionPlinkoRig>();

            GameObject rightRigGo = new GameObject("RightPlinkoRig");
            rightRigGo.transform.position = new Vector3(7.6f, 0f, 0f);
            FactionPlinkoRig rightRig = rightRigGo.AddComponent<FactionPlinkoRig>();

            // 4. Battle Presenter & Popups
            GameObject presenterGo = new GameObject("BattleScenePresenter");
            BattleScenePresenter presenter = presenterGo.AddComponent<BattleScenePresenter>();

            GameObject popupGo = new GameObject("FloatingDamageTextPool");
            FloatingDamageTextPool popups = popupGo.AddComponent<FloatingDamageTextPool>();

            // 5. Overlay HUD Canvas
            GameObject canvasGo = new GameObject("HudCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            TextMeshProUGUI leftTitle = CreateHudText(canvasGo.transform, "LeftTitle", new Vector2(0.38f, 0.86f), new Vector2(260, 44), 28, TextAlignmentOptions.Center);
            TextMeshProUGUI rightTitle = CreateHudText(canvasGo.transform, "RightTitle", new Vector2(0.62f, 0.86f), new Vector2(260, 44), 28, TextAlignmentOptions.Center);
            CreateHudText(canvasGo.transform, "VsBadge", new Vector2(0.50f, 0.86f), new Vector2(100, 44), 32, TextAlignmentOptions.Center).text = "VS";

            TextMeshProUGUI leftHp = CreateHudText(canvasGo.transform, "LeftBaseHp", new Vector2(0.08f, 0.47f), new Vector2(220, 56), 44, TextAlignmentOptions.Left);
            TextMeshProUGUI leftSkill = CreateHudText(canvasGo.transform, "LeftSkillText", new Vector2(0.26f, 0.47f), new Vector2(440, 40), 22, TextAlignmentOptions.Left);
            TextMeshProUGUI rightSkill = CreateHudText(canvasGo.transform, "RightSkillText", new Vector2(0.74f, 0.47f), new Vector2(440, 40), 22, TextAlignmentOptions.Right);
            TextMeshProUGUI rightHp = CreateHudText(canvasGo.transform, "RightBaseHp", new Vector2(0.92f, 0.47f), new Vector2(220, 56), 44, TextAlignmentOptions.Right);

            // Tactical Map panel
            GameObject mapGo = new GameObject("TacticalMap");
            mapGo.transform.SetParent(canvasGo.transform, false);
            Image mapBg = mapGo.AddComponent<Image>();
            mapBg.color = new Color(0.08f, 0.10f, 0.12f, 0.85f);
            RectTransform mapRt = mapBg.rectTransform;
            mapRt.anchorMin = new Vector2(0.36f, 0.54f);
            mapRt.anchorMax = new Vector2(0.64f, 0.66f);
            mapRt.offsetMin = Vector2.zero;
            mapRt.offsetMax = Vector2.zero;

            GameObject vpGo = new GameObject("ViewportFrame");
            vpGo.transform.SetParent(mapGo.transform, false);
            Image vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.18f);
            TacticalMapUI mapUi = mapGo.AddComponent<TacticalMapUI>();

            // Victory Banner
            GameObject victoryRoot = new GameObject("VictoryBanner");
            victoryRoot.transform.SetParent(canvasGo.transform, false);
            Image vicBg = victoryRoot.AddComponent<Image>();
            vicBg.color = new Color(0f, 0f, 0f, 0.65f);
            vicBg.rectTransform.anchorMin = new Vector2(0.25f, 0.22f);
            vicBg.rectTransform.anchorMax = new Vector2(0.75f, 0.34f);
            vicBg.rectTransform.offsetMin = Vector2.zero;
            vicBg.rectTransform.offsetMax = Vector2.zero;
            TextMeshProUGUI victoryText = CreateHudText(victoryRoot.transform, "VictoryText", new Vector2(0.5f, 0.5f), new Vector2(800, 90), 54, TextAlignmentOptions.Center);
            victoryRoot.SetActive(false);

            TextMeshProUGUI[] leftSlots = new TextMeshProUGUI[4];
            TextMeshProUGUI[] rightSlots = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                // Left slots displayed outermost (T4) to innermost (T1): x = 0.06..0.30
                float lx = 0.30f - i * 0.08f;
                leftSlots[i] = CreateHudText(canvasGo.transform, "LeftSlot_" + (i + 1), new Vector2(lx, 0.54f), new Vector2(120, 28), 18, TextAlignmentOptions.Center);
                // Right slots displayed innermost (T1) to outermost (T4): x = 0.70..0.94
                float rx = 0.70f + i * 0.08f;
                rightSlots[i] = CreateHudText(canvasGo.transform, "RightSlot_" + (i + 1), new Vector2(rx, 0.54f), new Vector2(120, 28), 18, TextAlignmentOptions.Center);
            }

            MatchHudController hudCtrl = canvasGo.AddComponent<MatchHudController>();
            hudCtrl.ConfigureReferences(leftTitle, rightTitle, leftHp, rightHp, leftSkill, rightSkill, leftSlots, rightSlots, victoryRoot, victoryText);

            // MatchController
            GameObject ctrlGo = new GameObject("MatchController");
            MatchController matchCtrl = ctrlGo.AddComponent<MatchController>();
            matchCtrl.ConfigureReferences(matchSetup, leftRig, rightRig, presenter, battleCam, camCtrl, mapUi, popups, hudCtrl);

            // Debug Control Bar (press H to toggle for clean recording)
            BuildDebugBar(canvasGo.transform, matchCtrl, matchSetup);

            // EventSystem for UI buttons
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void BuildDebugBar(Transform canvasRoot, MatchController controller, MatchSetupSO setup)
        {
            GameObject bar = new GameObject("DebugControlBar");
            bar.transform.SetParent(canvasRoot, false);
            Image bg = bar.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.08f, 0.78f);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.01f, 0.01f);
            rt.anchorMax = new Vector2(0.99f, 0.06f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            HorizontalLayoutGroup layout = bar.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(6, 6, 4, 4);

            DebugControlBarUI ui = canvasRoot.gameObject.AddComponent<DebugControlBarUI>();

            System.Collections.Generic.List<FactionDefinitionSO> factions = new System.Collections.Generic.List<FactionDefinitionSO>
            {
                setup.leftFaction,
                setup.rightFaction
            };
            TMP_Dropdown leftDd = CreateDropdown(bar.transform, "LeftFactionDD");
            TMP_Dropdown rightDd = CreateDropdown(bar.transform, "RightFactionDD");
            Button pauseBtn = CreateButton(bar.transform, "暂停");
            Button s1Btn = CreateButton(bar.transform, "1x");
            Button s2Btn = CreateButton(bar.transform, "2x");
            Button s4Btn = CreateButton(bar.transform, "4x");
            Button restartBtn = CreateButton(bar.transform, "重开");

            Button[] leftSpawns = new Button[4];
            Button[] rightSpawns = new Button[4];
            for (int i = 0; i < 4; i++) leftSpawns[i] = CreateButton(bar.transform, "左T" + (i + 1));
            for (int i = 0; i < 4; i++) rightSpawns[i] = CreateButton(bar.transform, "右T" + (i + 1));

            ui.ConfigureReferences(bar, controller, factions, leftDd, rightDd, pauseBtn, s1Btn, s2Btn, s4Btn, restartBtn, leftSpawns, rightSpawns);
        }

        private static TMP_Dropdown CreateDropdown(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.18f, 0.22f, 0.28f, 1f);
            TMP_Dropdown dd = go.AddComponent<TMP_Dropdown>();

            TextMeshProUGUI caption = CreateHudText(go.transform, "Label", new Vector2(0.5f, 0.5f), new Vector2(140, 32), 16, TextAlignmentOptions.Center);
            dd.captionText = caption;

            GameObject template = new GameObject("Template");
            template.transform.SetParent(go.transform, false);
            Image tplBg = template.AddComponent<Image>();
            tplBg.color = new Color(0.12f, 0.14f, 0.18f, 0.95f);
            RectTransform tplRt = tplBg.rectTransform;
            tplRt.anchorMin = new Vector2(0f, 1f);
            tplRt.anchorMax = new Vector2(1f, 1f);
            tplRt.pivot = new Vector2(0.5f, 0f);
            tplRt.sizeDelta = new Vector2(0f, 96f);

            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(template.transform, false);
            Image vpBg = viewport.AddComponent<Image>();
            vpBg.color = Color.clear;
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            RectTransform vpRt = vpBg.rectTransform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;

            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.sizeDelta = new Vector2(0f, 32f);

            GameObject item = new GameObject("Item");
            item.transform.SetParent(content.transform, false);
            Image itemBg = item.AddComponent<Image>();
            itemBg.color = new Color(0.22f, 0.26f, 0.32f, 0.9f);
            RectTransform itemRt = itemBg.rectTransform;
            itemRt.anchorMin = new Vector2(0f, 0.5f);
            itemRt.anchorMax = new Vector2(1f, 0.5f);
            itemRt.sizeDelta = new Vector2(0f, 30f);

            Toggle toggle = item.AddComponent<Toggle>();
            toggle.targetGraphic = itemBg;
            TextMeshProUGUI itemLabel = CreateHudText(item.transform, "Item Label", new Vector2(0.5f, 0.5f), new Vector2(140, 28), 16, TextAlignmentOptions.Center);

            dd.template = tplRt;
            dd.itemText = itemLabel;
            template.SetActive(false);
            return dd;
        }

        private static Button CreateButton(Transform parent, string label)
        {
            GameObject go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.22f, 0.26f, 0.30f, 1f);
            Button btn = go.AddComponent<Button>();
            TextMeshProUGUI txt = CreateHudText(go.transform, "Label", new Vector2(0.5f, 0.5f), new Vector2(90, 32), 18, TextAlignmentOptions.Center);
            txt.text = label;
            return btn;
        }

        private static TextMeshProUGUI CreateHudText(Transform parent, string name, Vector2 anchor, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = Color.white;
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            return tmp;
        }

        private static FactionDefinitionSO CreateFaction(string id, string name, Color col, float baseHp, FactionSkillSO skill, UnitDefinitionSO[] roster)
        {
            FactionDefinitionSO f = CreateOrLoadAsset<FactionDefinitionSO>(SoRoot + "/Factions/Faction_" + id + ".asset");
            f.factionId = id;
            f.factionName = name;
            f.themeColor = col;
            f.baseMaxHp = baseHp;
            f.factionSkill = skill;
            f.roster = roster;
            EditorUtility.SetDirty(f);
            return f;
        }

        private static UnitDefinitionSO CreateUnit(
            string id, string name, int tier, UnitArchetype arch, int ballCost, float unlockSec,
            float hp, float shield, float atk, float interval, float range, int maxTargets,
            float speed, float kbForce, float kbResist, float projSpeed, float scale, Color col)
        {
            UnitDefinitionSO u = CreateOrLoadAsset<UnitDefinitionSO>(SoRoot + "/Units/Unit_" + id + ".asset");
            u.unitId = id;
            u.displayName = name;
            u.tier = tier;
            u.archetype = arch;
            u.plinkoBallCost = ballCost;
            u.unlockAtSeconds = unlockSec;
            u.maxHp = hp;
            u.initialShield = shield;
            u.attackDamage = atk;
            u.attackInterval = interval;
            u.attackRange = range;
            u.maxTargets = maxTargets;
            u.moveSpeed = speed;
            u.knockbackForce = kbForce;
            u.knockbackResist = kbResist;
            u.projectileSpeed = projSpeed;
            u.visualScale = scale;
            u.placeholderColor = col;
            EditorUtility.SetDirty(u);
            return u;
        }

        private static T CreateOrLoadAsset<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void EnsureDirectories()
        {
            string[] dirs =
            {
                SoRoot + "/Factions",
                SoRoot + "/Units",
                SoRoot + "/Skills",
                SoRoot + "/Plinko",
                SoRoot + "/Matches",
                "Assets/_Project/Scenes",
                "Assets/_Project/Art/SpineEnemies"
            };
            for (int i = 0; i < dirs.Length; i++)
            {
                if (!Directory.Exists(dirs[i])) Directory.CreateDirectory(dirs[i]);
            }
            AssetDatabase.Refresh();
        }
    }
}
```

- [ ] **Step 3: Run the complete EditMode + PlayMode test suite**

Run EditMode:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform EditMode -testResults "d:\Arknights Idea\Logs\editmode-all.xml" -logFile "d:\Arknights Idea\Logs\editmode-all.log"
```
Run PlayMode:
```powershell
& "C:\Program Files\Unity\Hub\Editor\2020.3.48f1\Editor\Unity.exe" -batchmode -quit -projectPath "d:\Arknights Idea" -runTests -testPlatform PlayMode -testResults "d:\Arknights Idea\Logs\playmode-all.xml" -logFile "d:\Arknights Idea\Logs\playmode-all.log"
```
Expected: ALL EditMode & PlayMode tests PASS with zero errors.

- [ ] **Step 4: Manual verification in Unity 2020.3.48f1 Editor**
1. Click `Tools > Arknights Plinko > 1. Apply Project Layers & Physics`.
2. Click `Tools > Arknights Plinko > 2. Generate Sample Assets & ArenaMain Scene`.
3. Open `Assets/_Project/Scenes/ArenaMain.unity` and press **Play**:
   - Confirm upper half displays mirrored left/right dual-layer Plinko boards with glowing balls bouncing into `SKILL / SPLIT / UNIT` and lower 4 unit slots.
   - Confirm lower half spawns placeholder melee/ranged/shield/boss units marching and fighting with HP/shield bars, projectiles, floating damage numbers, auto frontline camera tracking, and live minimap viewport frame.
   - Press `H` to toggle the debug bar cleanly for recording; test `1x / 2x / 4x`, pause, manual spawn, and restart.
4. (After importing `spine-unity 3.8` & extracted Arknights assets into `Assets/_Project/Art/SpineEnemies/<enemy_id>/`):
   - Click `Tools > Arknights Plinko > 3. Normalize Spine 3.8 Assets`, create a `SpineAnimationMapSO`, assign it to any `UnitDefinitionSO`, and press **Play** to confirm Spine 3.8 animations render cleanly in Gamma color space.

- [ ] **Step 5: Checkpoint / Commit**

```bash
git add Assets/_Project/Scripts/Editor/MvpSampleAssetsGenerator.cs Assets/_Project/Tests/PlayMode/FullMatchEndToEndPlayModeTests.cs
git commit -m "feat(mvp): add sample faction/scene generator and end-to-end 4x match PlayMode test"
```
