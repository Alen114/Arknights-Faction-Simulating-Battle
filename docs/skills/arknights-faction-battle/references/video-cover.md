# 从实机到视频封面

## 录制

`ArenaMain`，Game 视图 1920×1080。操作面板初始隐藏，按 H 打开，选定期号并点「加载对局」，再次按 H 收起，A/D 或右键/中键拖动镜头，Space 恢复自动追踪。用调试栏换队、重开和手动刷兵作检查。正式录制恢复默认速度，隐藏调试栏，确认录到的是目标阵容。核对角色朝向、动作帧、原版特效、音量、镜头不追空地和结局。保留录制时阵容、参数和构建版本。没有实际录制时不要说已有视频。

开场文案、标注、透明讲解轨和剪映检查见[讲解制作与验收](commentary-workflow.md)。

## 封面输入

1. 从实际对阵读取 L1–L4、R1–R4 精确 ID。默认八个出兵单位，召唤物按用户要求另加。已有匹配的原版透明层优先。用户要求人物用素材库贴图时，始终直接用原版 Spine 渲染或原始贴图。不要对角色做生成式重绘、AI 放大补细节或合成后整图重绘。
2. 保持第一期的两位主角居中对峙、各自三名兵种分列后侧、标题「左方 VS 右方」。色调和环境随阵营变化。若需生成新背景，只生成无人场景、背景光和标题底板，核对文字后再排原版角色。没有要求时不加期号、水印、剧透或发布。检查右侧角色是否向左，强光不要穿过脸。原图分辨率有限时说明边缘可能偏软。
3. 先找 `Output/Covers/Reunion-vs-Kazimierz/Native/Layers` 与同级 Sources 记录作参考。EP01 老文件编号从 0 到 7 依次为 L4、R4、L1、L2、L3、R1、R2、R3。新脚本统一用 L1…R4 避免串位。不同阵容别复用第一期带字底板。

## 已有模型导出

以下为 Windows 示例，从工程根目录运行，`$skill` 见主文件。需要 Unity 2020.3.48f1、项目已导入的 Spine 3.8、可用图形设备和用户提供的原生素材。仅在制作或验证封面时运行。任务目录用新位置，保留它的路径供后续排版使用。

```powershell
$job = Join-Path ([IO.Path]::GetTempPath()) ('ArenaCover-' + [guid]::NewGuid().ToString('N'))
$ids = @('enemy_1002_nsabr','enemy_1003_ncbow','enemy_1006_shield','enemy_1500_skulsr',
         'enemy_1099_nbkght','enemy_1179_aruarw','enemy_1102_sdkght','enemy_1524_bldkgt')
& "$skill/scripts/export_poses.ps1" -Job $job -Ids $ids
```

- 该脚本复制 ProjectSettings、Packages、Spine 和所选角色的已导入目录到工程外全新副本，通过 `scripts/CoverRender.cs` 生成 `Poses`、`roster.txt` 和 `Cover.log`。需要时用 `-Unity` 指定编辑器路径。禁止把这个导出器放进用户的 Assets。独立副本含 Unity 缓存，可能比较大。最终只保留所需产品和参数，清理临时文件时遵守当前环境的授权边界。
- 通过日志核对每个动作名，脚本抽样待机、移动、攻击、战斗、技能片段；左右以朝右的原模型为基准。特殊命名、朝左默认姿势、多皮肤、共享目录依赖和半透明边缘须复核，必要时只调作业副本的导出器。原版攻击帧未必处在采样位置，可按时长和事件加密取样。
- 将两个 CSV 模板复制到任务目录，用实际导出的同槽文件名替换，按前后关系排序，坐标为旋转前左上点，角度单位为度，高度自动等比换算宽度。宽版基准 1672×940.5，普版 1672×1254。下方约 220 单位留给标题。参数适合第一期，其他角色要按武器、触角和构图微调。

## 排版与输出

以下示范用已存在的第一期底板验证。`render_cover.ps1` 使用 Windows WPF，输入仅为现有底板及透明人物文件。`-Output` 为不带后缀的新路径，拒绝覆盖。`-Layout` 可指定修订过的 CSV，默认使用 Skill 内对应模板。

```powershell
$layers = 'Output/Covers/Reunion-vs-Kazimierz/Native/Layers'
& "$skill/scripts/render_cover.ps1" -Poses "$job/Poses" -Background "$layers/Arena.png" -Output "$job/Wide"
& "$skill/scripts/render_cover.ps1" -Poses "$job/Poses" -Aspect 4x3 -Background "$layers/Arena-4x3.png" -TitlePlate "$layers/Arena.png" -Output "$job/Classic"
```

4:3 示例从同一期 16:9 无人底板取原题字。如果 4:3 底板已经有正确标题，省略 `-TitlePlate`。不得把角色合成图当标题层。两种尺寸独立排版。检查输出 1920×1080 和 1920×1440，实看 JPG 缩略图，所有面部、武器和标题需清晰；层间重叠不理想就调 CSV 重排。按用户需要将 PNG、JPG、选中透明层、底板、CSV、来源与提示词放进新输出目录，避免覆盖之前的期次。
