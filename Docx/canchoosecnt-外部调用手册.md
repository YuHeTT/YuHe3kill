# canchoosecnt 外部调用手册

> 只讲"怎么用、什么时候调"，不讲内部实现。
> 对应改造见 [分步实施 01：拆轮询](分步实施-01-拆轮询.md)。

---

## 0. 一句话：它是什么、不是什么

> **它就是一个"带闸门的计数器"：你告诉它最多能选几张，它负责把超出的勾选自动退掉。**

| 它管 | 它不管 |
| --- | --- |
| 最多能同时勾选几张 | 哪张牌能点（`CardRules` 管） |
| 超限时取消最早勾选的那张 | 点下去之后干什么（`Presenter`/`CardButton` 管） |
| 上限变了之后收敛 | 牌灰不灰、提示什么（`CardButton.Apply` 管） |

所以你说的"只起到限制数量"完全正确，**不要指望它做别的**。

两个脚本的分工，记住这张表就不会混：

| 问题 | 谁回答 |
| --- | --- |
| 这张牌现在能点吗？ | `CardRules.CanClick` |
| 最多能选几张？ | `canchoosecnt` |
| 选中后点"确定"做什么？ | `HandCardPresenter` |
| 不可点时长什么样？ | `CardButton.Apply` |

> 典型误解：响应窗口里把上限设成 1，并不等于"只能点【闪】"。
> 上限 1 只保证"只能选一张"；"只能选【闪】"是 `CardRules` 的活。两者必须同时生效。

---

## 1. 对外只有 3 个东西

| 成员 | 类型 | 作用 | 用不用 |
| --- | --- | --- | --- |
| `LimitProvider` | `Func<int>` | 一个"返回上限"的函数 | **必须注入一次** |
| `RefreshLimit()` | 方法 | 重新问一次上限并收敛 | **状态变了就喊一声** |
| `SetCnt(int)` | 方法 | 直接指定上限，不经过 provider | 只用于调试/特例 |

`cnt` 字段可以读，**不要直接写**（直接写不会触发"超出自动退选"）。

### 为什么必须注入 `LimitProvider`

新的 `canchoosecnt` 在**手牌增删**时会自动调 `RefreshLimit()`。如果此时没有 provider，上限会变成 0——也就是你每摸一张牌，手牌就全变不可选了。

所以：**要么注入 provider，要么别用这个版本。**

---

## 2. 接入只需要三步

### 第 1 步：写一个"返回上限"的函数

放在 `playercontroller` 里（它最清楚当前阶段）：

```csharp
/// <summary>当前最多能选几张手牌。纯函数：只读状态，不改状态。</summary>
public int GetSelectLimit()
{
    // ① 有响应请求时，听请求的
    CardRequestCenter center = CardRequestCenter.Instance;
    if (center != null && center.Current != null)
        return Mathf.Max(0, center.Current.MaxCount);

    // ② 没有请求时，看阶段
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

### 第 2 步：开局注入一次

`playercontroller.Start()` 末尾：

```csharp
canchoosecnt limiter = Mainmanager.manager != null ? Mainmanager.manager.plcanchoosecnt : null;
if (limiter != null)
{
    limiter.LimitProvider = GetSelectLimit;
    limiter.RefreshLimit();
}
```

> 为什么在 `Start` 而不是 `Awake`：`Mainmanager.manager` 在 `Awake` 里赋值，顺序不保证。`Start` 时所有 `Awake` 都跑完了。

### 第 3 步：状态变了喊一声

见下一节。**最少只加两处**：阶段切换、请求开关。

---

## 3. 什么时候必须调用

| 时机 | 调什么 | 为什么 |
| --- | --- | --- |
| **开局** | 注入 `LimitProvider` + `RefreshLimit()` | 建立上限来源 |
| **阶段切换**（`ChangePeriod` 末尾） | `RefreshLimit()` | 出牌 1 张 / 弃牌 N 张 / 其它 0 张 |
| **响应请求打开**（`CardRequestCenter.Opened`） | `RefreshLimit()` | 上限变成请求的 `MaxCount` |
| **响应请求关闭**（`CardRequestCenter.Closed`） | `RefreshLimit()` | 恢复阶段上限 |
| **对局结束** | `SetCnt(0)` | 锁死，谁也不能选 |
| **重开** | `RefreshLimit()` | 回到初始状态 |
| 手牌增删 | **不用调** | `canchoosecnt` 自己会刷 |
| 每帧 | **绝对不要调** | 这就是这次重构要消灭的东西 |
| 点牌/取消 | **不用调** | 勾选逻辑内部自己处理 |

### 阶段切换：加在 `ChangePeriod` 末尾

只加这一处，不要往 7 个 `XxxEnter` 里各写一遍：

```csharp
public virtual void ChangePeriod(Period newPeriod)
{
    if (newPeriod == currentPeriod) return;

    // ...原有 Exit / 赋值 / Enter 全部不动...

    // 阶段变了，上限跟着变
    RefreshSelectLimit();
}

public void RefreshSelectLimit()
{
    if (Mainmanager.manager != null && Mainmanager.manager.plcanchoosecnt != null)
        Mainmanager.manager.plcanchoosecnt.RefreshLimit();
}
```

### 响应请求：订阅两个事件

```csharp
// playercontroller.Start
if (CardRequestCenter.Instance != null)
{
    CardRequestCenter.Instance.Opened += OnRequestOpened;
    CardRequestCenter.Instance.Closed += OnRequestClosed;
}

// 回调
private void OnRequestOpened(CardRequest request)
{
    RefreshSelectLimit();
}

private void OnRequestClosed(CardRequest request, CardResponse response)
{
    RefreshSelectLimit();
}

// playercontroller.OnDestroy（必须取消，否则场景重载后会调到已销毁对象）
private void OnDestroy()
{
    if (CardRequestCenter.Instance != null)
    {
        CardRequestCenter.Instance.Opened -= OnRequestOpened;
        CardRequestCenter.Instance.Closed -= OnRequestClosed;
    }
}
```

> 以后有了 `HandCardPresenter`，这两个订阅可以搬过去；现在放 `playercontroller` 没问题，它就是"状态的主人"。

### 对局结束：直接锁 0

`GameController.EndGame()`：

```csharp
if (Mainmanager.manager != null && Mainmanager.manager.plcanchoosecnt != null)
    Mainmanager.manager.plcanchoosecnt.SetCnt(0);
```

这里用 `SetCnt` 而不是 `RefreshLimit`，是因为 `EndGame` 直接改了 `currentPeriod = HuiHeWai`（绕过了 `ChangePeriod`），provider 也能算出 0，但直接锁 0 更明确。

---

## 4. 三个场景走一遍

### 出牌阶段

| 时刻 | 上限 | 谁做的 |
| --- | :-: | --- |
| 进入 `ChuPai` | — | — |
| `ChangePeriod` 末尾 | **1** | `RefreshLimit` → provider → `case ChuPai: return 1` |
| 点一张牌 | 1 | — |
| 打出去（手牌 -1） | 1 | `OnTransformChildrenChanged` 自动刷 → provider 仍返回 1 |
| 进入 `QiPai` | **手牌-HP** | `ChangePeriod` 末尾 |

### 弃牌阶段（手牌 7、HP 3）

| 时刻 | 上限 | 谁做的 |
| --- | :-: | --- |
| `QiPaiEnter` | — | 显示弃牌 UI |
| `ChangePeriod` 末尾 | **4** | `RefreshLimit` |
| 选 4 张 | 4 | — |
| 点确定，弃掉 4 张 | 0 | 每弃一张 `OnTransformChildrenChanged` 自动刷（4→3→2→1→0） |
| `QiPaiUpdate` 发现 `HP >= 手牌` | — | 自动切到 `End` |

### 响应窗口（敌人对你出【杀】）

| 时刻 | 上限 | 谁做的 |
| --- | :-: | --- |
| 敌人出杀，`Push(AskShan)` | — | `CardRequestCenter` |
| `Opened` 事件 | **1** | `RefreshLimit` → provider 看到 `Current.MaxCount` |
| 你点【闪】 | 1 | — |
| 打出/放弃，`Close` | — | — |
| `Closed` 事件 | **恢复阶段上限** | `RefreshLimit` → provider 回到阶段分支 |

> 如果响应要求"打出 2 张"（丈八蛇矛），把请求的 `MaxCount` 设成 2 就行，provider 不用改。

---

## 5. provider 的三条硬性约束

```csharp
public int GetSelectLimit() { ... }
```

1. **必须是纯函数**：只读 `currentPeriod` / `Current` / `childCount` / `HPnow`，不能调 `SetCnt`、不能发事件、不能改状态。
   （否则 `RefreshLimit → SetCnt → Clamp → ...` 可能递归）

2. **必须返回非负数**：内部会 `Mathf.Max(0, value)`，但自己保证更好。

3. **不要在里面判空后返回 1 当兜底**：拿不到数据就返回 0。**默认拒绝**比默认放行安全。

---

## 6. 常见错误

| # | 错误 | 后果 |
| --- | --- | --- |
| 1 | 忘了注入 `LimitProvider` | 手牌一增删，上限变 0，全不可选 |
| 2 | 在 `Awake` 里注入 | `Mainmanager.manager` 可能还是 null |
| 3 | provider 里调 `RefreshLimit`/`SetCnt` | 递归，栈溢出或死循环 |
| 4 | 每帧调 `RefreshLimit` | 白跑，且回到原来的轮询模式 |
| 5 | 直接写 `limiter.cnt = 3` | 不触发收敛，已选的超限牌不会退 |
| 6 | 请求关闭后忘了刷新 | 响应结束后仍按 `MaxCount` 限制 |
| 7 | 用 `?.` 判 Unity 对象 | 对象销毁后仍会进方法，抛 `MissingReferenceException` |
| 8 | 以为"上限 1"就等于"只能点闪" | 【闪】照样能点，只是能选 1 张 |

---

## 7. 一页速查

```
┌─────────────────────────────────────────────────────────┐
│  我要……                          → 调什么               │
├─────────────────────────────────────────────────────────┤
│  开局/接管手牌区                  → 注入 LimitProvider   │
│                                    + RefreshLimit()      │
│  阶段变了                         → RefreshLimit()       │
│  响应窗口开了/关了                 → RefreshLimit()       │
│  对局结束                         → SetCnt(0)            │
│  手牌增删                         → 什么都不用做          │
│  想临时改上限（调试）              → SetCnt(n)            │
│  想知道现在最多几张                → 读 cnt              │
└─────────────────────────────────────────────────────────┘
```

### 接入 checklist

- [ ] `playercontroller.GetSelectLimit()` 写好（请求优先，其次阶段）
- [ ] `Start` 里注入 provider + `RefreshLimit()`
- [ ] `ChangePeriod` 末尾加 `RefreshSelectLimit()`
- [ ] 订阅 `CardRequestCenter.Opened` / `Closed`
- [ ] `OnDestroy` 里取消订阅
- [ ] `GameController.EndGame` 里 `SetCnt(0)`
- [ ] 全局搜索 `canchoosecnt`，确认没有别的地方直接写 `cnt`

---

## 8. 如果只是想先跑起来（最省事版）

暂时不接响应窗口，只做出牌/弃牌：

```csharp
// playercontroller.Start
var limiter = Mainmanager.manager.plcanchoosecnt;
if (limiter != null)
{
    limiter.LimitProvider = GetSelectLimit;   // 只写出牌/弃牌两个分支
    limiter.RefreshLimit();
}

// playercontroller.ChangePeriod 末尾
RefreshSelectLimit();
```

就这两处，出牌阶段 1 张、弃牌阶段 N 张、其它阶段 0 张就能正常工作；手牌增删会自动重算。

等接响应窗口时，再把 `GetSelectLimit` 的"请求优先"分支和两个事件订阅加上即可。
