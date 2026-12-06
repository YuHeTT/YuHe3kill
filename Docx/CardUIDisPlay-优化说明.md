# CardUIDisPlay 优化说明

> 目标文件：`Assets/Scripts/UI/CardUIDisPlay.cs`
> 原文件备份：`Docx/备份/CardUIDisPlay.orig.cs`（143 行，未改动）
> 版本：v1.0 ｜ 日期：2026-10-20 ｜ 适用：Unity 2022.3.62f2c1 / C# 9 / uGUI

---

## 0. 结论先行

1. `IPointerEnterHandler, IPointerExitHandler` **不是旧写法，而是 uGUI 唯一的标准写法**，Unity 4.6 引入至今（含 2022.3 LTS 和 Unity 6）都推荐这么做。
2. 真正需要改的是**方法体**：`new Color(255,255,255,255)`、`Input.mousePosition`、每个实例各查一次场景、每个实例各建 24 条文案、两次线性查找。
3. 重构后：类名与两个事件方法的签名保持不变（`CardController.cs:40`、`GeneralThiaData.cs:283` 还在 `GetComponent<CardUIDisPlay>()`），行为只在 6 处刻意不同（见第 5 节）。

---

## 1. 这行声明到底是什么

### 1.1 它是 uGUI 的事件接口

```csharp
public class CardUIDisPlay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
```

`IPointerEnterHandler` / `IPointerExitHandler` 定义在 `UnityEngine.EventSystems` 命名空间里，是 uGUI（Unity 4.6，2014 年）随 EventSystem 一起引入的一组「事件接口」：

| 接口 | 触发时机 |
| --- | --- |
| `IPointerEnterHandler` | 指针进入该 Graphic 的射线命中区域 |
| `IPointerExitHandler` | 指针离开 |
| `IPointerClickHandler` | 点击 |
| `IBeginDragHandler` / `IDragHandler` / `IEndDragHandler` | 拖拽 |
| `IScrollHandler` | 滚轮 |
| `ISubmitHandler` / `ICancelHandler` | 键盘/手柄提交、取消 |

所以这行写法的意思是：「我这个组件要接收『指针进入』和『指针离开』两类事件」。它是**声明式订阅**，不是回调约定，也不是反射。

### 1.2 谁在调用它

```
GraphicRaycaster.Raycast
        ↓（得到命中的 Graphic 列表）
EventSystem.RaycastAll
        ↓
PointerInputModule.HandlePointerExitAndEnter
        ↓
ExecuteEvents.Execute(pointerEnterHandler, target, ...)
        ↓
你的 CardUIDisPlay.OnPointerEnter()
```

关键点：`ExecuteEvents` 内部是**对接口做 `GetComponents<IPointerEnterHandler>()` 后直接调用方法**，没有字符串匹配、没有反射、没有装箱。每帧的开销只是「射线命中后拿一次组件列表」。

### 1.3 与几种近似写法对比

| 写法 | 现状 | 评价 |
| --- | --- | --- |
| **实现 `IPointerXxxHandler`**（本脚本） | 官方推荐，2022.3 依然是默认方案 | ✅ 类型安全、零额外分配、参数里有 `eventData` |
| `EventTrigger` 组件 + Inspector 配事件 | 仍然可用 | ⚠️ 多一层 `EventTrigger.Entry` 分发与 UnityEvent 分配；只能拿到 `BaseEventData`，要用 `eventData.position` 还得强转；适合「不写脚本」的场景 |
| `OnMouseEnter` / `OnMouseExit` | 仍然存在 | ❌ 由物理系统发给 **Collider**，Canvas 里的 UI 不会触发；这是 3D 物体时代的写法 |
| NGUI 的 `OnHover(bool isOver)` / `UIEventListener` | 第三方插件体系 | ❌ 属于另一套 UI 框架，和 uGUI 无关 |
| 在 `Update` 里自己 `RectTransformUtility.RectangleContainsScreenPoint` 判断 | 能实现 | ❌ 每帧全牌遍历，等于把事件系统重写一遍 |

补充一句版本背景：Unity 2023.1+ 的 **UI Toolkit** 提供了另一套 `PointerEnterEvent` / `OnPointerEnter(PointerEnterEvent)`，但它服务的是 UI Toolkit 的 VisualElement，和 uGUI 的 `Graphic` 不是一回事。本工程用的是 `com.unity.ugui`，继续用这组接口就是正确选择。

### 1.4 生效前提（排错必查）

这组接口「不触发」几乎从来不是代码问题，而是下面四条之一：

1. 本物体上有 `Graphic`（`Image` / `Text` / `RawImage`）；
2. 该 `Graphic` 的 **Raycast Target 勾选**；
3. 父级链上有 `Canvas`，且挂了 `GraphicRaycaster`；
4. 场景里有 `EventSystem`（本工程 `SampleScene` 里已有）。

另外：`Graphic.raycastPadding` / `Canvas Group.blocksRaycasts` / 上层有个透明全屏 `Image` 挡住了射线，也会表现为「完全没反应」。

### 1.5 这行本身还能改什么

| 改动 | 原因 |
| --- | --- |
| 加 `sealed` | 这个类没有被继承，`sealed` 让接口调用少一次虚表查找，也让意图更明确 |
| 加 `[DisallowMultipleComponent]` | 防止同一张牌上误挂两份，导致一次悬停触发两遍 |
| 接口列表里补空格 | 纯格式：`,IPointerExitHandler` → `, IPointerExitHandler` |
| 显式实现 `void IPointerEnterHandler.OnPointerEnter(...)` | 仅当同时想暴露一个同名公开方法时才需要；本类不需要，保持隐式实现更易读 |

---

## 2. 旧脚本的问题清单

| # | 行号 | 问题 | 后果 |
| --- | --- | --- | --- |
| 1 | 15–16, 26–27 | `new Color(255,255,255,255)`、`new Color(0,0,0,255)`、`new Color(0,0,0,0)` | `Color` 构造参数是 0–1 浮点，255 被当成 255.0；靠 LDR 帧缓冲钳制才「看起来正常」，接 HDR/Bloom 就过曝 |
| 2 | 17 | `Input.mousePosition` 直接赋给 `transform.position` | 屏幕坐标当世界坐标用，只在 Overlay + `scaleFactor = 1` 时凑巧成立 |
| 3 | 32–33 | 每个卡牌实例在 `Start` 里 `GameObject.Find("CardTextBG")` **两次** | 20 张手牌 = 40 次全场景遍历；且 `Find` 找不到未激活对象 |
| 4 | 37–87 | 每个实例在 `Start` 里 `new` 24 个 `CardXinXi` 再 `Add` 24 次 | 20 张手牌 = 480 次对象分配 + 24×20 条重复文案常驻内存 |
| 5 | 94–120 | `GetCardName` + `GetCardIntroduce` 各线性扫描 24 条，逻辑相同只差返回字段 | 每次悬停 2 次线性查找 |
| 6 | 18 | `transform.GetComponent<Image>().gameObject.name` | 只为取名字却多一次 `GetComponent`；等价于 `gameObject.name` |
| 7 | 18–21 | `GetCardName(name) == name` 用「找不到返回 null」当存在性判断 | 可读性差；找不到时底色已变白、文字却保留上一次内容（显示错牌） |
| 8 | 8 | `List<CardXinXi> cardXinXis` 无访问修饰符、非 `readonly` | 每个实例各持一份本应共享的数据 |
| 9 | —— | 提示框压在光标正下方，且未关 `raycastTarget` | 提示框自己会挡住射线：`OnPointerExit` → 隐藏 → 指针落回卡牌 → 再 `OnPointerEnter`，出现闪烁（取决于 `CardTextBG` 的 Raycast Target 设置） |
| 10 | —— | 悬停中被销毁没有收尾 | 出牌/被抽走时牌对象被 `Destroy`，提示框留在屏幕上显示旧文案 |

---

## 3. 新版做了什么

### 3.1 提示框引用：从「每实例各查一次」到「全场查一次」

```csharp
// 旧：每个实例都查两次
CardTextBG = GameObject.Find("CardTextBG").gameObject;
IntroduceText = GameObject.Find("CardTextBG").transform.GetChild(0).GetComponent<Text>();

// 新：静态缓存 + 可被 Inspector 引用覆盖
private static RectTransform s_root;
private static Image s_background;
private static Text s_text;

private static void ResolveTooltipFromScene()
{
    GameObject go = GameObject.Find(TooltipObjectName);
    if (go == null) return;
    s_root = go.transform as RectTransform;
    s_background = go.GetComponent<Image>();
    if (go.transform.childCount > 0) s_text = go.transform.GetChild(0).GetComponent<Text>();
}
```

`Awake` 里只在「Inspector 没拖满」时才回退到查找；拖满三个字段就完全不查场景。

### 3.2 文案表：从「每实例 24 条」到「全局一份只读字典」

```csharp
// 旧：每个实例 24 次 new + 24 次 Add，两次线性扫描
// 新：
internal static class CardRuleText
{
    private static readonly Dictionary<string, string> Rules =
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            { "Jiu", "出牌阶段或一名角色濒死时可以打出，回复一点体力。" },
            // … 共 24 条
        };

    public static bool TryGet(string cardId, out string rule) => Rules.TryGetValue(cardId, out rule);
}
```

`System.StringComparer.Ordinal` 是刻意的：卡牌 ID 是 ASCII 关键字，序数比较比默认的 `CurrentCulture` 比较更快，也不会被区域设置影响。

### 3.3 坐标：屏幕坐标 → 父节点局部坐标

```csharp
// 旧：把屏幕坐标当世界坐标
CardTextBG.transform.position = Input.mousePosition;

// 新：用事件里带的坐标 + 正确的坐标空间换算
private void PlaceTooltip(Vector2 screenPosition, Camera eventCamera)
{
    Vector2 target = screenPosition + cursorOffset;
    var parent = tooltipRoot.parent as RectTransform;
    if (parent != null &&
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, target, eventCamera, out Vector2 local))
    {
        tooltipRoot.localPosition = local;   // local 相对父节点轴心，与 localPosition 同空间
        return;
    }
    tooltipRoot.position = target;           // 退化：与旧写法行为一致
}
```

两个细节：

- 用 `eventData.position` 而不是 `Input.mousePosition`：前者就是本次事件发生时的准确位置，不依赖「读的时候鼠标还没动」。
- 用 `localPosition` 而不是常见的 `anchoredPosition`：`ScreenPointToLocalPointInRectangle` 返回的是**相对父节点轴心**的坐标，和 `localPosition` 同空间；写 `anchoredPosition` 会在非居中锚点时再叠加一次锚点偏移。Camera 模式与 Canvas Scaler 缩放都由 `RectTransformUtility` 负责，不再有「只在 Overlay 下能跑」的限制。

### 3.4 颜色

```csharp
// 旧
CardTextBG.GetComponent<Image>().color = new Color(255, 255, 255, 255);
IntroduceText.color = new Color(0, 0, 0, 255);

// 新：两个颜色变成可配置字段，默认值与旧版一致（白底黑字）
[SerializeField] private Color backgroundColor = Color.white;
[SerializeField] private Color textColor = Color.black;

private static Color WithAlpha(Color color, bool visible)
{
    color.a = visible ? color.a : 0f;   // 只改 alpha，RGB 保持不变
    return color;
}
```

### 3.5 不再抢射线（修闪烁）

```csharp
if (tooltipBackground != null) tooltipBackground.raycastTarget = false;
if (tooltipText != null) tooltipText.raycastTarget = false;
```

提示框是「一直存在、靠 alpha 显隐」的，它跟着光标走；只要它还接收射线，就会和底下的卡牌抢指针。关掉射线的成本是零，收益是彻底消除 enter/exit 抖动。

### 3.6 收尾

```csharp
private void OnDisable()
{
    if (isShowing) SetVisible(false);   // 卡牌悬停中被销毁/回收，别把提示框留在屏幕上
}
```

### 3.7 刻意不缓存卡牌名

```csharp
// 不缓存 gameObject.name：Instantiate 之后 CardController 会立刻改名，
// 而 Awake 早于改名执行；出牌、被抽走时名字也会变，必须用当前名字查表。
if (!CardRuleText.TryGet(gameObject.name, out string rule)) { ... }
```

`CardController.InstantiateCard()` 是「`Instantiate` → 立刻改 `Go.name`」，而克隆体的 `Awake`/`OnEnable` 在 `Instantiate` 返回前就已经执行完。如果把名字缓存进字段，读到的会是 `Sha(Clone)` 这类名字，查表永远失败。这是个很容易「优化出 Bug」的地方，注释里写清原因。

### 3.8 未知卡牌不再显示脏数据

旧版无论是否查到都会把底色刷白，查不到时文字沿用上一次的内容；新版查不到就直接隐藏。

---

## 4. 收益对照

| 指标 | 旧版（20 张手牌） | 新版 |
| --- | --- | --- |
| `GameObject.Find` 次数 | 40 次（每实例 2 次） | 1 次（全局一次，可降为 0） |
| 启动期对象分配 | 24 × 20 = 480 个 `CardXinXi` | 24 条静态字符串，一次构造 |
| 每次悬停的查找 | 2 次线性扫描（各 24 条） | 1 次字典查找 |
| 每次悬停的 `GetComponent` | 1 次（取 `Image` 只为拿名字） | 0 次 |
| 坐标健壮性 | 仅 Overlay + 1:1 | Overlay / Camera / 任意 Scaler |
| 闪烁 / 残留 | 可能出现 | 已消除 |

---

## 5. 行为差异（刻意改动，共 6 处）

1. **提示框偏移**：旧版正好压在光标下，新版默认偏移 `(18, -18)`（右下）。可在 Inspector 的 `cursorOffset` 改回 `(0, 0)`。
2. **未知卡牌**：旧版显示空白框 + 上一次的文字；新版完全不显示。
3. **提示框射线**：新版强制 `raycastTarget = false`。视觉无变化。
4. **悬停中被销毁**：旧版提示框残留；新版由 `OnDisable` 收掉。
5. **颜色来源**：从代码常量改为 Inspector 字段，默认值等价于旧版。
6. **【贯石斧】文案去重**：原文 `武器特效：武器特效：目标角色…` 重复了一次「武器特效：」，已去掉重复的那个。这是本次唯一改动的卡牌文案；24 条名称与文本逐条比对过，其余 23 条一字未变。若希望保留原文，把 `CardRuleText.Rules` 里 `GuanShiFu` 那条改回即可。

保持不变的部分：类名、`MonoBehaviour`、两个事件方法的签名、`CardTextBG` 这个名字与其「根 `Image` + `child[0]` 是 `Text`」的层级约定、显示时机（只在 `OnPointerEnter` 定位一次，移动时不跟随）。

---

## 6. 迁移注意

- **`CardXinXi` 类已删除**。改前全工程检索过：它只在 `CardUIDisPlay.cs` 内部使用，没有其它引用。
- **`CardUIDisPlay` 类名未变**，`CardController.cs:40` 与 `GeneralThiaData.cs:283` 里的 `Destroy(GetComponent<CardUIDisPlay>())` 不受影响。
- **`CardTextBG` 的层级**仍然是「根节点挂 `Image`（底框），`child[0]` 挂 `Text`」。若你的层级不是这样，把 Inspector 里 `tooltipRoot` / `tooltipBackground` / `tooltipText` 三个字段直接拖上即可，代码不会再去找。
- **新增卡牌要补文案**：以后加【乐不思蜀】【桃园结义】【五谷丰登】（音频已存在，逻辑未实现）时，在 `CardRuleText.Rules` 里加一行即可。若以后要支持多语言或策划改文案，把这个静态类换成一个 `ScriptableObject`（字段：`CardId`、`DisplayName`、`Description`）更合适。
- **`Text` 仍是 uGUI 的 Legacy 文本**。本工程已内置 TextMeshPro 3.0.7，真要换只需把 `Text tooltipText` 改成 `TMP_Text`，方法体不用动 —— 但这属于另一批改动，本次没碰。

---

## 7. 怎么验证

| # | 步骤 | 预期 |
| --- | --- | --- |
| 1 | 手牌里放 3 张不同的牌，鼠标依次划过 | 每次显示对应文本，位置在光标右下 |
| 2 | 在两张牌之间快速来回移动 10 次 | 不闪烁、不残影 |
| 3 | 划过牌背（无对应 ID） | 完全无提示框 |
| 4 | 悬停时点「出牌」，让牌飞出并被销毁 | 提示框立即消失 |
| 5 | 把 Canvas 改成 Screen Space - Camera，并把 Scaler 调成 Scale With Screen Size | 提示框仍贴着光标，不偏移、不飞走 |
| 6 | Profiler 里逐张划过，观察 GC Alloc | 悬停过程中无 GC 分配（旧版每次进入会有一次性的初始化开销） |

第 5 条是最容易验证「旧写法确实有问题」的一条：旧版在 Camera 模式下会明显偏出。

---

## 8. 后续还可以做的

- **文案数据化**：`CardRuleText` → `ScriptableObject`，配合卡牌数据库（详见迁移分析报告 4.4 节）。
- **跟随光标**：若希望提示框在悬停期间跟随移动，加 `IPointerMoveHandler`（Unity 2021.1+ 才有）或在 `Update` 里仅在 `isShowing` 时更新位置 —— 注意不要退化成每帧全牌遍历。
- **富文本**：给文本加 `<color>` / `<b>`，把【杀】【闪】高亮，配合 TMP 效果更好。
- **同样的病历**：`ChouEnemyCardButton` 是「把副作用写在 `Update` 轮询里」的典型，`PlayerController` 是「每帧遍历手牌设 `interactable`」的典型，都可以照这次的思路改（改法见迁移分析报告 5.8、5.10 与附录 A.4）。

---

## 9. 本次改动文件

| 文件 | 说明 |
| --- | --- |
| `Assets/Scripts/UI/CardUIDisPlay.cs` | 重写，143 → 165 行（含注释与 24 条文案表） |
| `Docx/备份/CardUIDisPlay.orig.cs` | 原文件完整备份（工程无 git，故手工留底） |

编译校验：用 `netstandard2.1` + `LangVersion 9.0` + 最小 `UnityEngine` 桩做过一次离线编译，**0 error / 0 warning**，未使用 C# 9 以上的语法特性。真机行为仍需在 Unity 编辑器内按第 7 节验证。
