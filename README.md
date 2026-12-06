# 三国杀 · 3kill_new

基于 **Unity 2022.3.62f2c1** 的《三国杀》单机/对战实现，包含完整牌堆、回合阶段、响应窗口、判定流程、技能系统与 AI。
项目内同时保留了开发过程文档（`Docx/`）与美术/音频原始素材。

## 环境要求

| 项目 | 版本 |
| --- | --- |
| Unity Editor | 2022.3.62f2c1（中国版） |
| 渲染/管线 | 内置管线 + UGUI + TextMeshPro |
| 开发环境 | Visual Studio（`.vsconfig` 已声明 Managed Game 工作负载） |

## 快速开始

1. 用 Unity Hub 以 **2022.3.62f2c1** 打开本目录（首次导入会重新生成 `Library/`，耗时较长）。
2. 打开场景 `Assets/Scenes/SampleScene.unity`（牌局主场景），`Begin.unity` 为开始界面，`NianZong.unity` 为年兽关。
3. 点击 Play 运行。

> `Library/`、`Logs/`、`obj/`、`.vs/`、`UserSettings/` 以及 `*.csproj` / `*.sln`
> 都是 Unity/IDE 生成的中间产物，已被 `.gitignore` 排除，克隆后由 Unity 重新生成。

## 目录结构

```text
3kill_new/
├─ Assets/
│  ├─ Scenes/            三个场景（Begin / NianZong / SampleScene）
│  ├─ Scripts/           游戏逻辑源码（约 100 个 .cs）
│  │  ├─ Controller/     回合与阶段控制、玩家/敌人控制器
│  │  ├─ Request/        响应窗口与请求流程
│  │  ├─ Skills/         武将技能
│  │  ├─ HandCard/       手牌与出牌交互
│  │  ├─ UI/             界面与展示区
│  │  └─ BeginUI/        开始界面
│  ├─ ThreeKing/         卡牌图集、武将立绘、语音、字体等运行时资源
│  ├─ Resources/         动态加载资源
│  ├─ Prefabs/           预制体
│  └─ Plugins/           第三方插件（DOTween 等）
├─ ProjectSettings/      Unity 工程配置（版本、输入、标签等）
├─ Packages/             包依赖（manifest.json / packages-lock.json）
├─ Docx/                 设计与实现文档（阶段方案、源码详解、迁移报告）
├─ 三国杀Online .../      卡牌语音、音乐音效、武将原画等原始素材
├─ 对阵图/               对阵/流程图
└─ Tools/                辅助脚本（抠图等）
```

## 文档索引

`Docx/` 下按主题组织：

- **体系说明**：`现有体系说明.md`
- **分阶段实施记录**：`阶段方案-P1` ～ `P32`、`阶段方案2-P1` ～ `P19`
- **源码详解**：`CardController-源码详解与优化方案.md`、`GameController-源码详解与重建方案.md`、`PanDingFlow` 相关文档
- **调用手册**：`canchoosecnt-外部调用手册.md`、`P5-外部调用手册.md`

## 版本管理约定

- 文本文件统一按 LF 存库、CRLF 检出（见 `.gitattributes`）；图片/音频/字体等按二进制处理。
- 提交前确保 `Library/` 等生成目录未被加入索引。
- 大体积素材（原画、语音、字体）直接入库；若后续推送到 GitHub 需要控制仓库体积，可改用 Git LFS 跟踪 `*.png` / `*.psd` / `*.mp3` / `*.ogg` / `*.ttf`。
