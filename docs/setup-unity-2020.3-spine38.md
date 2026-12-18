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
