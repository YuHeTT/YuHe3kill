# P5_2 详细操作：玩家 ResponseUI 与简单调试

> 结论：**这个阶段合适，建议现在做。**
> 原 P5 只做了“请求栈 + 等待器 + 调试键”，没有排玩家输入；但 P6（濒死求桃）和 P7（杀→闪）都要验证“响应 / 不响应”两条分支，没有 ResponseUI 只能改代码测试。
> 本文只做三件事：
> 1. 把场景里的 `ResponseUI`（文本 + 确认 + 取消 + 时间条）接起来；
> 2. 让 `ResponseFlow` 暴露剩余时间给时间条；
> 3. 解决“玩家 UI / 主界面确认按钮 / 调试脚本”三者的冲突。
>
> **现有脚本本次不修改**；第 5 节的改动是方案，等你确认后再落地。

---

## 0. 先看结论

| 问题 | 答案 |
| --- | --- |
| P5_2 合适吗？ | 合适；它是 P6/P7 的输入前置 |
| ResponseUI 放哪？ | 场景里的 `ResponseUI` 根节点，挂一个新脚本 `ResponseUI.cs` |
| 时间条怎么绑？ | 场景里的 `Timer` 是 `Slider`，用 `value = remaining / timeout` |
| 调试脚本怎么办？ | 改成“只负责打开请求”，不再用 1/2 提交/放弃 |
| 主界面“确定”冲突？ | 请求打开时 `HandCardPresenter.OnConfirmPlay` 直接 return |
| 选不中牌？ | `GetSelectLimit` 增加“请求优先”分支 |

---

## 1. 当前状态核对

### 1.1 已经有的

| 项 | 状态 |
| --- | --- |
| `CardRequest.cs` | 已写 |
| `CardRequestCenter.cs` | 已写 |
| `ResponseFlow.cs` | 已写 |
| 场景里的 `ResponseUI` | 已建，四个子物体：`Text`、`Confirm`、`Cancel`、`Timer` |
| `GameController` 开局/结束 `Clear()` | 已接 |
| 敌人回合空过 | 已接 |
| `cnt_sha` 重置 | 已接 |

### 1.2 还缺的

| 项 | 现状 | 影响 |
| --- | --- | --- |
| `ResponseUI.cs` | 没有这个脚本 | 面板不会显示/隐藏，按钮没逻辑 |
| `ResponseFlow` 的剩余时间 | `remaining` 是局部变量 | 时间条拿不到值 |
| `playercontroller.GetSelectLimit` | 只按阶段算 | 回合外响应时上限是 0，牌选不中 |
| `playercontroller.needoutcard` | 还返回 `false` | 查询不可用 |
| `HandCardPresenter.OnConfirmPlay` | 没判断请求 | 响应时点主界面“确定”会误出牌 |
| 调试脚本 | 还没有 | 无法手动打开请求 |

### 1.3 场景里的 ResponseUI 结构

```
ResponseUI（根节点，当前是激活的）
├─ Text      （Text：提示文字）
├─ Confirm   （Button + Image：确认）
├─ Cancel    （Button + Image：取消）
└─ Timer     （Slider：时间条，Min 0 / Max 1 / Value 1 / Direction LeftToRight）
```

> `Timer` 是 **Slider**，不是 Image。所以时间条用 `slider.value`，不用 `Image.fillAmount`。

---

## 2. 冲突分析

### 2.1 调试脚本 vs ResponseUI

原调试方案里：

- `T/Y/U/I`：打开请求；
- `1`：提交第一张合法牌；
- `2`：放弃。

如果保留 `1/2`，就会和 ResponseUI 的按钮**同时**能关请求：

- 玩家点按钮 → `Submit` 关闭；
- 同一帧或下一帧又按 `1` → `Current` 已空，第二次无效；
- 更糟的是调试脚本可能替玩家提交一张没选中的牌。

**处理**：调试脚本只保留“打开请求”的键（`T/Y/U/I/N`），删除 `1/2`。提交/放弃全部交给 ResponseUI。

### 2.2 主界面“确定” vs ResponseUI

响应发生在出牌阶段时（例如自己使用【决斗】），`ChupaiUI` 仍然可见，玩家可能点主界面的“确定”。

如果 `HandCardPresenter.OnConfirmPlay` 不判断请求，它会走 `usecard`，把牌当主动使用打出去。

**处理**：`OnConfirmPlay` 开头判断 `CardRequestCenter.Current != null`，有请求就直接 return。

### 2.3 AI 请求 vs 玩家面板

`ResponseFlow` 也会问敌人（P6/P7）。如果敌人响应时也弹玩家面板，玩家会看到“请出闪”但实际是敌人在响应。

**处理**：只有 `request.Target == 玩家` 时才显示面板；AI 请求隐藏面板。

### 2.4 选牌上限

`GetSelectLimit` 现在是：

- 出牌阶段 1；
- 弃牌阶段 `手牌 - HP`；
- 其他阶段 0。

响应发生在回合外（`HuiHeWai`）时是 0，玩家根本选不中牌。

**处理**：请求优先：

```csharp
if (Current != null && Current.Target == 玩家) return Current.MaxCount;
```

并在请求打开/关闭时调用 `plcanchoosecnt.RefreshLimit()`。

---

## 3. 本阶段目标

| 目标 | 验收 |
| --- | --- |
| 请求打开时显示面板和提示 | 按 T 出现“请打出一张【闪】” |
| 时间条从 1 走到 0 | 8 秒内平滑减少 |
| 选中合法牌 + 确认 | 牌移出手牌，面板隐藏，请求关闭 |
| 取消 | 面板隐藏，请求以 Pass 关闭 |
| 超时 | 自动关闭，`TimedOut = true` |
| 选错牌 | 提示“请选择合法的牌”，请求不关闭 |
| 主界面确定 | 响应期间无效 |
| 嵌套 | 内层取消后回到外层提示 |

**不做**：闪的实际抵消、桃的回血、无懈链、可点性灰化。这些是 P6/P7/P8。

---

## 4. 文件与改动总览

| # | 文件 | 类型 | 改动 |
| :-: | --- | --- | --- |
| 1 | `Assets/Scripts/UI/ResponseUI.cs` | 新增 | 面板显示/隐藏、确认/取消、时间条 |
| 2 | `Assets/Scripts/Request/ResponseFlow.cs` | 修改 | 暴露剩余时间、联动 UI、刷新上限 |
| 3 | `Assets/Scripts/Request/ResponseTestTrigger.cs` | 新增 | 只打开请求的调试键 |
| 4 | `Assets/Scripts/Controller/playercontroller.cs` | 修改 | `GetSelectLimit` 请求优先、`needoutcard` |
| 5 | `Assets/Scripts/HandCard/HandCardPresenter.cs` | 修改 | 请求期间不走 `usecard` |
| 6 | `SampleScene` | 场景 | 挂 `ResponseUI`、绑按钮/文本/滑条 |

现有脚本的改动都标在 §5，**不是已经改好的代码**。

---

## 5. 代码

### 5.1 新增 `Assets/Scripts/UI/ResponseUI.cs`

```csharp
// ============================================================
// ResponseUI.cs
// 职责：响应窗口的输入适配器。
// 只做四件事：
//   1. 显示/隐藏面板；
//   2. 根据请求类型写提示文字；
//   3. 确认：把“选中的合法牌”提交给 CardRequestCenter，并移出手牌；
//   4. 取消：调用 CardRequestCenter.Pass。
//
// 它不执行牌效：闪是否抵消、桃是否回血，由调用方读 Result 后决定。
//
// 挂载：场景里的 ResponseUI 根节点
// ============================================================

using UnityEngine;
using UnityEngine.UI;

public class ResponseUI : MonoBehaviour
{
    /// <summary>全局唯一实例，ResponseFlow 通过它显示/隐藏面板。</summary>
    public static ResponseUI Instance { get; private set; }

    [Header("面板")]
    [Tooltip("要显示/隐藏的根节点；留空则用本物体")]
    [SerializeField] private GameObject panel;

    [Tooltip("提示文字：请打出一张【闪】")]
    [SerializeField] private Text promptText;

    [Header("按钮")]
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;

    [Header("时间条")]
    [Tooltip("场景里的 Timer，是一个 Slider（Min 0 / Max 1）")]
    [SerializeField] private Slider timeBar;

    private void Awake()
    {
        Instance = this;

        // 没拖 panel 就用本物体
        if (panel == null) panel = gameObject;

        // 时间条只读，禁止玩家拖动
        if (timeBar != null)
        {
            timeBar.minValue = 0f;
            timeBar.maxValue = 1f;
            timeBar.interactable = false;
        }
    }

    private void Start()
    {
        // 场景加载后先隐藏。
        // 注意：根节点在场景里必须是激活的，否则 Awake 不会执行。
        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (timeBar == null) return;

        ResponseFlow flow = ResponseFlow.Instance;
        if (flow == null) return;

        // 0 = 时间到，1 = 刚开始
        timeBar.value = flow.CurrentProgress01;
    }

    /// <summary>请求打开时由 ResponseFlow 调用。</summary>
    public void Show(CardRequest request)
    {
        if (panel != null && !panel.activeSelf) panel.SetActive(true);
        if (promptText != null) promptText.text = BuildPrompt(request);
    }

    /// <summary>请求关闭时由 ResponseFlow 调用。</summary>
    public void Hide()
    {
        if (panel != null && panel.activeSelf) panel.SetActive(false);
    }

    /// <summary>“确认”按钮。</summary>
    public void OnConfirm()
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || center.Current == null) return;

        // 只允许玩家自己的请求
        General player = Mainmanager.manager.playerGeneral;
        if (center.Current.Target != player) return;

        GameObject card = FindSelectedAccepted(center.Current);
        if (card == null)
        {
            // 没有选中合法牌：不关闭请求，让玩家继续选
            Debug.Log("[响应] 请先选择一张合法的牌");
            return;
        }

        // Submit 只记录结果；移牌在这里做
        if (center.Submit(player, card.name, card))
        {
            player.playcard(card);
        }
    }

    /// <summary>“取消”按钮。</summary>
    public void OnCancel()
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || center.Current == null) return;

        General player = Mainmanager.manager.playerGeneral;
        if (center.Current.Target != player) return;

        center.Pass(player);
    }

    /// <summary>
    /// 在手牌区里找：被选中、且被当前请求接受的牌。
    /// 找不到返回 null。
    /// </summary>
    private GameObject FindSelectedAccepted(CardRequest request)
    {
        GameObject hand = Mainmanager.manager.playercardlist;
        if (hand == null) return null;

        CardButton[] cards = hand.GetComponentsInChildren<CardButton>(false);
        for (int i = 0; i < cards.Length; i++)
        {
            CardButton button = cards[i];
            if (button == null || !button.IsSelected) continue;
            if (!CardRequestRules.Accepts(request, button.gameObject.name)) continue;

            return button.gameObject;
        }

        return null;
    }

    /// <summary>根据请求类型生成提示文字。</summary>
    private string BuildPrompt(CardRequest request)
    {
        switch (request.Kind)
        {
            case RequestKind.AskShan:
                return "请打出一张【闪】";

            case RequestKind.AskSha:
                return "请打出一张【杀】";

            case RequestKind.AskTao:
                // 别人救濒死者时，提示救谁
                if (request.Beneficiary != null && request.Beneficiary != request.Target)
                    return $"请使用【桃】救 {request.Beneficiary.name}";
                return "请使用【桃】";

            case RequestKind.AskWuXie:
                return "是否使用【无懈可击】？";

            case RequestKind.Discard:
                return $"请选择 {request.MaxCount} 张牌";

            default:
                return "请响应";
        }
    }
}
```

**几个要点**：

- `panel` 留空就用本物体；如果你以后加一个子 Panel，把子 Panel 拖进来即可。
- `Start` 里 `Hide()`。如果面板根节点在场景里是 inactive，`Awake` 不会执行，`Instance` 会是 null；所以**根节点在场景里保持激活**。
- `Update` 每帧只写一次 `Slider.value`，开销可以忽略。
- `OnConfirm` 找不到合法牌时**不关闭请求**，只打日志；时间条继续走。

### 5.2 修改 `Assets/Scripts/Request/ResponseFlow.cs`

在现有基础上加三样东西：

1. 暴露 `CurrentTimeout` / `CurrentRemaining` / `CurrentProgress01`；
2. Push 和关闭后刷新选牌上限；
3. Push 和关闭后同步 ResponseUI 的显示/隐藏。

完整代码（带注释）：

```csharp
// ============================================================
// ResponseFlow.cs
// 职责：用协程等待一次请求关闭，处理超时和占位 AI。
// 不决定“该不该问”，也不移动牌——这些由调用方做。
// ============================================================

using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class ResponseFlow : MonoBehaviour
{
    /// <summary>全局唯一实例。调用方通过它启动协程。</summary>
    public static ResponseFlow Instance { get; private set; }

    /// <summary>请求没有指定 Timeout 时使用的默认秒数。</summary>
    [SerializeField] private float defaultTimeout = 15f;

    /// <summary>AI 思考时间，避免它瞬间出牌看不清过程。</summary>
    [SerializeField] private float aiDelay = 1.5f;

    /// <summary>当前请求的总时长，供时间条计算比例。</summary>
    public float CurrentTimeout { get; private set; }

    /// <summary>当前请求的剩余秒数。</summary>
    public float CurrentRemaining { get; private set; }

    /// <summary>剩余比例 0..1，ResponseUI 的时间条直接用它。</summary>
    public float CurrentProgress01
    {
        get
        {
            if (CurrentTimeout <= 0f) return 0f;
            return Mathf.Clamp01(CurrentRemaining / CurrentTimeout);
        }
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 询问一次。协程返回时，request.Result 一定有值：
    /// 打出 / 放弃 / 超时。
    /// </summary>
    public IEnumerator Ask(CardRequest request)
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || request == null) yield break;

        // 调用方没填超时就用默认值
        if (request.Timeout <= 0f) request.Timeout = defaultTimeout;

        // 压栈：从这一刻起 Current 变成这个请求
        center.Push(request);

        // 给时间条一个初始值
        CurrentTimeout = request.Timeout;
        CurrentRemaining = request.Timeout;

        // 让手牌区允许选牌，并显示面板
        RefreshLimit();
        SyncResponseUI();

        // remaining 是本请求自己的剩余时间。
        // 被内层请求压住（Current != request）时不扣。
        float remaining = request.Timeout;

        while (!request.IsClosed)
        {
            // AI：延时后自动决定
            if (IsAI(request.Target))
            {
                yield return new WaitForSeconds(aiDelay);
                if (!request.IsClosed) DecideForAI(request);
                continue;
            }

            // 玩家：只有自己是栈顶时才倒计时
            if (center.Current == request)
            {
                CurrentTimeout = request.Timeout;
                remaining -= Time.deltaTime;
                CurrentRemaining = Mathf.Max(0f, remaining);

                if (remaining <= 0f)
                {
                    center.Pass(request.Target, true);
                    break;
                }
            }

            // 本帧结束，下一帧继续
            yield return null;
        }

        // 请求关闭：恢复选牌上限，并隐藏/恢复面板
        RefreshLimit();
        SyncResponseUI();
    }

    /// <summary>判断某个 General 是不是 AI。当前规则：不是玩家就是 AI。</summary>
    public static bool IsAI(General who)
    {
        return who != null
            && Mainmanager.manager != null
            && who != Mainmanager.manager.playerGeneral;
    }

    /// <summary>
    /// P5 占位 AI：有对应牌就打第一张，没有就过。
    /// P12 会替换成正式 AI。
    /// </summary>
    private static void DecideForAI(CardRequest request)
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || request.Target == null) return;

        GameObject card = FindFirstAccepted(request.Target, request);
        if (card == null)
        {
            center.Pass(request.Target);
            return;
        }

        // Submit 只记录结果；移牌由这里做
        if (center.Submit(request.Target, card.name, card))
        {
            request.Target.playcard(card);
        }
    }

    /// <summary>在某人手牌里找第一张被这次请求接受的牌。</summary>
    public static GameObject FindFirstAccepted(General who, CardRequest request)
    {
        if (who == null || who.cardlistcontrol == null) return null;

        Transform hand = who.cardlistcontrol.transform;
        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject card = hand.GetChild(i).gameObject;
            if (CardRequestRules.Accepts(request, card.name)) return card;
        }

        return null;
    }

    /// <summary>
    /// 请求变了，选牌上限也要变：
    /// - 有请求：上限 = 请求的 MaxCount；
    /// - 没请求：回到阶段上限。
    /// </summary>
    private static void RefreshLimit()
    {
        if (Mainmanager.manager != null && Mainmanager.manager.plcanchoosecnt != null)
            Mainmanager.manager.plcanchoosecnt.RefreshLimit();
    }

    /// <summary>
    /// 只有“玩家自己的请求”才显示面板；
    /// AI 请求隐藏；嵌套关闭后恢复父请求的面板。
    /// </summary>
    private static void SyncResponseUI()
    {
        ResponseUI ui = ResponseUI.Instance;
        if (ui == null) return;

        CardRequestCenter center = CardRequestCenter.Instance;
        CardRequest current = center != null ? center.Current : null;

        if (current != null
            && Mainmanager.manager != null
            && current.Target == Mainmanager.manager.playerGeneral)
        {
            ui.Show(current);
        }
        else
        {
            ui.Hide();
        }
    }
}
```

**为什么关闭后还要 `SyncResponseUI`**

嵌套时：

```
[AskShan, AskWuXie]
```

内层 `AskWuXie` 关闭后，`Current` 变回 `AskShan`，面板要重新显示父请求的提示。

**为什么关闭后还要 `RefreshLimit`**

内层关闭后，上限要回到父请求的 `MaxCount`；全部关闭后要回到阶段上限（回合外是 0）。

### 5.3 新增 `Assets/Scripts/Request/ResponseTestTrigger.cs`

只负责“打开请求”，不提交、不放弃：

```csharp
// ============================================================
// ResponseTestTrigger.cs
// 职责：P5_2 的临时调试。只负责“打开请求”，
// 提交/放弃全部交给 ResponseUI。
//
// 挂载：mainmanager 或任意常驻物体。
// 正式流程接好后可以禁用或删除。
// ============================================================

using UnityEngine;

public class ResponseTestTrigger : MonoBehaviour
{
    [Tooltip("关掉后这些测试键全部失效，正式发布时建议关掉")]
    [SerializeField] private bool enableTestKeys = true;

    [Header("打开请求")]
    public KeyCode askShanKey = KeyCode.T;    // 敌人对玩家出杀 → 需要闪
    public KeyCode askShaKey = KeyCode.Y;     // 南蛮 → 需要杀
    public KeyCode askTaoKey = KeyCode.U;     // 濒死 → 需要桃
    public KeyCode askWuXieKey = KeyCode.I;   // 锦囊 → 询问无懈
    public KeyCode nestedKey = KeyCode.N;     // 在已有请求上再压一个无懈

    [Header("查询")]
    public KeyCode queryKey = KeyCode.Q;      // 打印 needoutcard

    private void Update()
    {
        if (!enableTestKeys) return;

        if (Input.GetKeyDown(askShanKey)) Open(RequestKind.AskShan, CardUsage.Use, "Sha");
        if (Input.GetKeyDown(askShaKey)) Open(RequestKind.AskSha, CardUsage.Play, "NanManRuQin");
        if (Input.GetKeyDown(askTaoKey)) Open(RequestKind.AskTao, CardUsage.Use, "Dying");
        if (Input.GetKeyDown(askWuXieKey)) Open(RequestKind.AskWuXie, CardUsage.Use, "WuZhongShengYou");
        if (Input.GetKeyDown(nestedKey)) Open(RequestKind.AskWuXie, CardUsage.Use, "WuXieKeJi", true);

        if (Input.GetKeyDown(queryKey)) Query();
    }

    /// <summary>
    /// 打开一个针对玩家的请求。
    /// allowNested = false：已有请求就忽略；
    /// allowNested = true：允许压栈，测试嵌套。
    /// </summary>
    private void Open(RequestKind kind, CardUsage usage, string cause, bool allowNested = false)
    {
        if (Mainmanager.manager == null) return;

        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null)
        {
            Debug.LogWarning("[测试] 场景缺少 CardRequestCenter。");
            return;
        }

        if (!allowNested && center.Current != null) return;

        if (ResponseFlow.Instance == null)
        {
            Debug.LogWarning("[测试] 场景缺少 ResponseFlow。");
            return;
        }

        CardRequest request = new CardRequest(kind)
        {
            Usage = usage,
            Source = Mainmanager.manager.enemyGeneral,
            Target = Mainmanager.manager.playerGeneral,
            Beneficiary = Mainmanager.manager.playerGeneral,
            CauseCardId = cause,
            Timeout = 8f
        };

        Debug.Log($"[测试] 打开请求 {request}");
        StartCoroutine(ResponseFlow.Instance.Ask(request));
    }

    /// <summary>打印几种常见牌名的 needoutcard 结果。</summary>
    private void Query()
    {
        if (Mainmanager.manager == null) return;

        playercontroller controller = Mainmanager.manager.plcontrol;
        Debug.Log($"[测试] needoutcard(Shan)={controller.needoutcard("Shan")}, " +
                  $"needoutcard(Sha)={controller.needoutcard("Sha")}, " +
                  $"needoutcard(Tao)={controller.needoutcard("Tao")}");
    }
}
```

**和旧调试方案的区别**：

| 旧方案 | P5_2 |
| --- | --- |
| `T/Y/U/I` 打开请求 | 保留 |
| `1` 提交 | **删除**，用 ResponseUI 的确认按钮 |
| `2` 放弃 | **删除**，用 ResponseUI 的取消按钮 |
| `N` 嵌套 | 保留 |
| `Q` 查询 | 保留 |

---

## 6. 对现有脚本的最小改动（方案）

> 以下不是已改代码，等你确认后再落地。

### 6.1 `playercontroller.GetSelectLimit`：请求优先

**现状**：

```csharp
public int GetSelectLimit()
{
    switch (currentPeriod)
    {
        case Period.ChuPai: return 1;
        case Period.QiPai:  return ...;
        default: return 0;
    }
}
```

**改成**：

```csharp
public int GetSelectLimit()
{
    // 响应窗口优先：有请求时，上限由请求决定
    CardRequestCenter center = CardRequestCenter.Instance;
    CardRequest current = center != null ? center.Current : null;
    if (current != null && playerGeneral != null && current.Target == playerGeneral)
        return Mathf.Max(0, current.MaxCount);

    switch (currentPeriod)
    {
        case Period.ChuPai:
            return 1;

        case Period.QiPai:
            int hand = playercardlist != null ? playercardlist.transform.childCount : 0;
            int hp = playerGeneral != null ? playerGeneral.HPnow : 0;
            return Mathf.Max(0, hand - hp);

        default:
            return 0;
    }
}
```

### 6.2 `playercontroller.needoutcard`：改成查询

**现状**：

```csharp
public bool needoutcard(string name)
{
    return false;
}
```

**改成**：

```csharp
/// <summary>现在是否需要玩家打出这张牌。</summary>
public bool needoutcard(string name)
{
    CardRequestCenter center = CardRequestCenter.Instance;
    if (center == null) return false;

    CardRequest request = center.Current;
    if (request == null) return false;
    if (playerGeneral == null || request.Target != playerGeneral) return false;

    return CardRequestRules.Accepts(request, name);
}

/// <summary>现在是否在等玩家响应。</summary>
public bool IsWaitingForPlayer
{
    get
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        return center != null
            && center.Current != null
            && playerGeneral != null
            && center.Current.Target == playerGeneral;
    }
}
```

### 6.3 `HandCardPresenter`：请求期间不要出牌

在 `OnConfirmPlay` 开头加：

```csharp
// 响应窗口打开时，主界面的“确定”不应该走 usecard
if (CardRequestCenter.Instance != null && CardRequestCenter.Instance.Current != null)
    return;
```

`OnConfirmDiscard` 也可以加同样的判断（虽然弃牌阶段一般不会有响应）。

### 6.4 `GameController`

开局/结束的 `CardRequestCenter.Clear()` 已经存在，不用改。

---

## 7. 场景接线

### 7.1 挂脚本

1. 选中 `ResponseUI` 根节点；
2. `Add Component` → `ResponseUI`。

### 7.2 Inspector 赋值

| 字段 | 拖什么 |
| --- | --- |
| `Panel` | `ResponseUI` 根节点（或以后加的子 Panel） |
| `Prompt Text` | 子物体 `Text` 的 `Text` 组件 |
| `Confirm Button` | 子物体 `Confirm` 的 `Button` |
| `Cancel Button` | 子物体 `Cancel` 的 `Button` |
| `Time Bar` | 子物体 `Timer` 的 `Slider` |

### 7.3 按钮绑定

| 按钮 | `OnClick` |
| --- | --- |
| `Confirm` | `ResponseUI.OnConfirm` |
| `Cancel` | `ResponseUI.OnCancel` |

### 7.4 时间条设置

`Timer` 是 `Slider`，Inspector 里确认：

| 项 | 值 |
| --- | --- |
| `Min Value` | 0 |
| `Max Value` | 1 |
| `Value` | 1 |
| `Interactable` | 不勾（脚本也会强制关） |
| `Direction` | Left To Right |
| `Fill Rect` | 已经有子物体，保持原样 |

> 脚本在 `Awake` 里会再设一次 `minValue/maxValue/interactable`，防止 Inspector 配错。

### 7.5 根节点激活

`ResponseUI` 根节点在场景里**保持激活**。

原因：`Awake` 只在物体激活时执行；如果场景加载时它是 inactive，`ResponseUI.Instance` 会是 null，`ResponseFlow` 就找不到它。

脚本的 `Start` 会把它隐藏。

---

## 8. 一次响应的完整时序

```
ResponseTestTrigger 按 T
  │
  ├─ new CardRequest(AskShan) { Target = 玩家, Timeout = 8 }
  └─ StartCoroutine(ResponseFlow.Ask)
        │
        ├─ center.Push(request)          // Current = request
        ├─ CurrentTimeout = 8
        ├─ CurrentRemaining = 8
        ├─ RefreshLimit()                // 手牌上限变 1
        ├─ SyncResponseUI()              // 显示面板 + 提示
        │
        └─ while (!IsClosed)
              ├─ CurrentRemaining -= deltaTime
              └─ yield return null
                    │
玩家选【闪】→ 点确认
  │
  └─ ResponseUI.OnConfirm
        ├─ FindSelectedAccepted() → 闪
        ├─ center.Submit(player, "Shan", card)
        │     ├─ request.Result = Play(...)
        │     └─ stack.Remove(request)
        └─ player.playcard(card)         // 牌移出手牌
              │
              ▼
ResponseFlow 下一帧发现 IsClosed
  ├─ RefreshLimit()                      // 上限回到阶段值（回合外 0）
  └─ SyncResponseUI()                    // 隐藏面板
        │
        ▼
调用方读 request.Result.Played
  ├─ true  → 闪抵消
  └─ false → 伤害
```

---

## 9. 验收

| # | 操作 | 期望 |
| :-: | --- | --- |
| 1 | 按 `T` | 面板出现，文字“请打出一张【闪】” |
| 2 | 观察时间条 | 8 秒内从 1 平滑降到 0 |
| 3 | 不选牌，等 8 秒 | 面板隐藏，请求以超时关闭 |
| 4 | 按 `T`，选中【闪】，点确认 | 牌移出手牌，面板隐藏 |
| 5 | 按 `T`，选中【杀】（不合法），点确认 | 日志“请选择合法的牌”，面板不关 |
| 6 | 按 `T`，不选牌，点确认 | 同上 |
| 7 | 按 `T`，点取消 | 面板隐藏，请求以 Pass 关闭 |
| 8 | 按 `T` 后按主界面“确定” | 不会出牌（被 `OnConfirmPlay` 挡住） |
| 9 | 按 `T` 再按 `N` | 文字变成“是否使用【无懈可击】？” |
| 10 | 在 9 的基础上点取消 | 回到“请打出一张【闪】”，时间条继续 |
| 11 | 按 `Q` | 打印 `needoutcard` 结果 |
| 12 | 拖动时间条 | 拖不动（Interactable 关闭） |
| 13 | 回合外按 `T` | 手牌仍能选中 1 张（`GetSelectLimit` 请求优先） |
| 14 | Console | 无空引用 |

---

## 10. 回滚

| 项 | 内容 |
| --- | --- |
| 新增 | `ResponseUI.cs`、`ResponseTestTrigger.cs` |
| 修改 | `ResponseFlow.cs`、`playercontroller.cs`、`HandCardPresenter.cs` |
| 场景 | `ResponseUI` 移除脚本；`mainmanager` 移除测试触发器 |
| prefab | 无 |

---

## 11. 后续阶段怎么用

### P6 濒死求桃

```csharp
IEnumerator AskTao(General dying)
{
    var request = new CardRequest(RequestKind.AskTao)
    {
        Usage = CardUsage.Use,
        Target = dying,
        Beneficiary = dying,
        CauseCardId = "Dying",
        Timeout = 15f
    };

    yield return ResponseFlow.Instance.Ask(request);

    if (request.Result.Played)
        dying.Heal(1);
    else
        Debug.Log("无人救援");
}
```

### P7 杀→闪

```csharp
IEnumerator ResolveSha(General source, General target)
{
    var request = new CardRequest(RequestKind.AskShan)
    {
        Usage = CardUsage.Use,
        Source = source,
        Target = target,
        Beneficiary = target,
        CauseCardId = "Sha"
    };

    yield return ResponseFlow.Instance.Ask(request);

    if (!request.Result.Played)
        target.TakeDamage(1, source);
}
```

P6/P7 都不需要再碰 ResponseUI，只要 `yield return Ask(...)`，UI 会自动出现/消失。

---

## 12. 待你确认

1. 调试脚本改成“只打开请求”，删除 `1/2`，可以吗？
2. `ResponseUI` 根节点在场景里保持激活、脚本 `Start` 隐藏，可以吗？
3. 时间条用 `Slider.value`（0..1），可以吗？
4. 选错牌时只打日志、不关闭请求，可以吗？
5. 请求期间主界面“确定”直接 return，可以吗？
