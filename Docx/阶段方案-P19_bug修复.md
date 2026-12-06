# P19_bug 修复：雌雄双剑的展示区与清屏时机

> 现象（AI 装备雌雄双剑，对玩家使用【杀】，玩家手牌不为空）：
> 1. 玩家在 `CiXiongUI` 里确认弃一张手牌 → 那张牌**直接消失**，没有进过展示区；
> 2. 展示区里的**【杀】在 `CiXiongUI` 弹出约 0.8 秒后就被清掉**，
>    连【闪】都还没问，应该等响应完再清空。
>
> 本文只出结论和修改方案，不改代码。
>
> 麒麟弓的三个问题（`applied` 符号、出牌 UI、展示区统一弃置）已在代码里修好，
> 本文不再保留，只在第 7 节留一行记录。

---

## 0. 结论速览

| # | 问题 | 根因 | 位置 |
| :-: | --- | --- | --- |
| 1 | 雌雄弃置的牌没进展示区 | `CiXiongUI.Ask` 直接 `MoveToDiscard`，绕过了展示区 | `CiXiongUI.cs:56-64` |
| 2 | 【杀】在雌雄 UI 期间被提前清掉 | `WaitForResolution` 的 busy 判断漏了 `IsSkillSelecting`，把“技能选牌 UI 开着”当成空闲 | `General.cs:1597-1616` |

两个都在**同一次结算**里，改完之后：
被弃的手牌和【杀】一起留在展示区，等【闪】响应和后续效果都结束，再由
`ResolveCard` 末尾的 `ClearDisplayAfter(0.8f)` 统一送进弃牌堆。

---

## 1. 当前时序（AI 用雌雄杀玩家）

```text
AI usecard(杀)
  ├─ 杀 → 展示区                                General.cs:273-274
  └─ ResolveCard(id, isTrick=false)             General.cs:488
       ├─ Resolve("Sha")                        General.cs:551
       │    └─ StartCoroutine(ResolveSha)       （不等待，立刻返回）
       │         ├─ HasEquip(CiXiong) → ResolveCiXiong
       │         │    └─ CiXiongUI.Ask
       │         │         ├─ BeginSkillSelect(1)      ← 没有 CardRequest
       │         │         ├─ 等玩家 确认/取消
       │         │         ├─ 确认 → MoveToDiscard(选中的手牌)   ← 问题 1
       │         │         └─ EndSkillSelect / Hide
       │         ├─ AskShan 请求（玩家出闪）
       │         ├─ 伤害 / 麒麟 / 青龙 …
       │         └─ 结束
       ├─ yield return WaitForResolution()      ← 雌雄 UI 期间判为“空闲”   ← 问题 2
       └─ ClearDisplayAfter(0.8f)               ← 0.8 秒后 clearchild()
```

断点就在 `WaitForResolution()`：它在雌雄 UI 还开着的时候就已经通过了。

---

## 2. 问题 1：雌雄弃置的牌没进展示区

### 2.1 代码

**文件**：`Assets/Scripts/UI/CiXiongUI.cs`
**方法**：`Ask`（第 40-70 行）

```csharp
if (Confirmed)
{
    List<GameObject> selected = GetSelectedCards();

    if (selected.Count == 1)
        CardController.Instance.MoveToDiscard(selected[0]);   // ← 直接进弃牌堆
    else
        Confirmed = false;
}
```

`MoveToDiscard` 会 `SetActive(false)` 并把牌挂到 `discardRoot`，所以视觉上就是“点完确定，牌凭空没了”。

### 2.2 为什么“过河拆桥 / 麒麟弓”已经没有这个问题

这两条路径在前一轮已经改成“先进展示区、由结算收尾统一弃置”：

| 场景 | 现在怎么做 | 谁负责真正弃置 |
| --- | --- | --- |
| 过河拆桥 | `ApplyChouPai` → `PrepareDisplayCard` + `SetParent(displayarea)`（`General.cs:1075-1089`） | `ResolveCard` 末尾 `ClearDisplayAfter(0.8f)` |
| 麒麟弓（玩家 / AI） | `ResolveQiLin` / `ResolveQiLinAI` → `PrepareDisplayCard` + `SetParent(displayarea)`（`General.cs:1284-1285` / `1308-1309`） | 同上（杀也走 `ResolveCard`） |

并且 `PrepareDisplayCard` 现在自己会 `SetActive(true)`（`General.cs:1564`），
所以装备槽里那张隐藏的手牌原件摆到展示区后是可见的。

在玩家能看见的弃牌流程里，雌雄是最后一个还在“自己 `MoveToDiscard`”的入口；
另外两处直接弃置属于 AI 内部结算（`TryGuanShiFuAI` 的贯石斧弃两张、
`ResolveWuGu` 的剩余牌），本来就不走展示区，是另一套表现。

### 2.3 修复

`PrepareDisplayCard` 目前是 `private static`，`CiXiongUI` 调不到。
建议在 `General` 的展示区函数组里加一个公共入口（和麒麟/过河的写法保持一致）：

```csharp
/// <summary>结算中“被弃置”的牌：先进展示区，由结算收尾统一送进弃牌堆。</summary>
public void ShowDiscardCard(GameObject card)
{
    if (card == null || displayarea == null) return;

    PrepareDisplayCard(card);                          // 翻正 + 禁点 + SetActive(true)
    card.transform.SetParent(displayarea.transform, false);
}
```

`CiXiongUI.Ask` 改成：

```csharp
if (selected.Count == 1)
    owner.ShowDiscardCard(selected[0]);        // 原来：CardController.Instance.MoveToDiscard
else
    Confirmed = false;
```

说明：

- `owner` 就是 `Ask(General owner)` 传进来的“弃牌者”（这里是玩家），语义正确；
- `displayarea` 目前两个 `General` 共用同一个对象（场景里都是 fileID `498699186`），
  所以用谁的实例调用结果都一样，选 `owner` 只是为了以后拆分展示区时不用再改；
- 手牌原件是 active 的，`SetParent` 会立刻把它移出手牌列表，
  `HandCardPresenter.OnTransformChildrenChanged` 会自动刷新手牌可点性，不需要额外调用；
- 这里**不要**再调 `MoveToDiscard`：弃置由 `ResolveCard` 收尾统一处理，
  否则又会出现“提前进弃牌堆、展示区里是空壳”的问题。

---

## 3. 问题 2：【杀】在雌雄 UI 期间被提前清掉

### 3.1 原因

**文件**：`Assets/Scripts/General.cs`
**方法**：`WaitForResolution`（第 1597-1616 行）

```csharp
bool busy =
    (CardRequestCenter.Instance != null && CardRequestCenter.Instance.Current != null)
    || (DyingFlow.Instance != null && DyingFlow.Instance.IsRunning)
    || WuGuUI.IsResolving
    || ChouPaiUI.IsResolving;
```

雌雄的选牌窗口**不是** `CardRequest`，它用的是另一套机制：
`CiXiongUI.Ask` → `Mainmanager.manager.plcontrol.BeginSkillSelect(1)`（`CiXiongUI.cs:48`）。

于是雌雄 UI 开着的时候：

- `CardRequestCenter.Current == null`（没有请求）；
- `DyingFlow` 没在跑；
- `WuGuUI` / `ChouPaiUI` 的 `IsResolving` 都是 false。

四项全不成立 → `WaitForResolution` 连续 2 帧判空闲 → 立刻通过 →
`ClearDisplayAfter(0.8f)` 开始计时 → 0.8 秒后 `clearchild()` 把展示区的【杀】送进弃牌堆。
而此时 `ResolveSha` 还停在雌雄 UI 里，`AskShan` 请求根本还没发出去。

### 3.2 这不是“新机制没想到”，而是漏了一条

项目里“等结算结束”的判断一共有四处，前三处都把“技能选牌中”算作忙：

| 位置 | 判断里有没有 `IsSkillSelecting` |
| --- | :-: |
| `ResponseFlow.SyncUI`（`ResponseFlow.cs:283`） | 有 |
| `Enemycontroller.WaitUntilIdle`（`Enemycontroller.cs:165`） | 有 |
| `HandCardPresenter.RefreshAll`（`HandCardPresenter.cs:157`，canClick 分支） | 有 |
| `General.WaitForResolution`（`General.cs:1603`） | **没有** |

`Enemycontroller.WaitUntilIdle` 加这个条件，正是 P19 为了雌雄/丈八/贯石斧加的；
`WaitForResolution` 当时漏了。

### 3.3 修复

```csharp
bool busy =
    (CardRequestCenter.Instance != null && CardRequestCenter.Instance.Current != null)
    || (DyingFlow.Instance != null && DyingFlow.Instance.IsRunning)
    || WuGuUI.IsResolving
    || ChouPaiUI.IsResolving
    || (Mainmanager.manager != null
        && Mainmanager.manager.plcontrol != null
        && Mainmanager.manager.plcontrol.IsSkillSelecting);   // 新增
```

为什么这样就够：

1. `CiXiongUI.Ask` 的整个等待期都在 `BeginSkillSelect(1)` … `EndSkillSelect()` 之间
   （`CiXiongUI.cs:48` / `66`），这段时间一直是忙；
2. `EndSkillSelect()` 之后，`ResolveCiXiong` 返回、`ResolveSha` 在 1 帧内接着创建并 `Push` 掉 `AskShan` 请求，
   `Current != null` 继续算忙；
3. `WaitForResolution` 要求**连续 2 帧**空闲，中间 1 帧的空档不会误判。

> 前提：`BeginSkillSelect` 必须和 `EndSkillSelect` 配对。
> 当前 `CiXiongUI`（48/66）、`GuanShiFuUI`（67/82）、`ZhangBaUI`（29/40）都是配对的。
> 万一以后漏了配对，表现会从“提前清空”变成“展示区一直不清”——同样容易被当成新 bug。

顺带修好同类的**贯石斧**：`GuanShiFuUI` 用 `BeginSkillSelect(2)`（`GuanShiFuUI.cs:67`），
它出现在“目标已经出闪、`AskShan` 请求已关闭、伤害还没结算”的窗口里，
期间同样没有 `CardRequest`。所以现在展示区的【杀】和【闪】也会在选 2 张牌时被提前清掉，
这一行加上后一起修好。

> 丈八蛇矛不受影响：`UseZhangBaRoutine` 不经过 `WaitForResolution`，
> 它自己在 `ResolveSha` 结束后 `ClearDisplayAfter(0.8f)`（`General.cs:1201`）。

---

## 4. 修复后的时序

```text
AI usecard(杀) → 杀进展示区
  ResolveSha
    ├─ 雌雄触发 → CiXiongUI 打开（IsSkillSelecting = true）
    │     └─ 玩家确认 → 被弃的手牌进展示区（和杀并排）
    ├─ 雌雄关闭（IsSkillSelecting = false）→ 立刻发 AskShan
    ├─ 玩家出闪/不出闪 → 伤害 → 麒麟…
    └─ 结束
  WaitForResolution：等请求、濒死、各 UI 全部结束
  ClearDisplayAfter(0.8f)
  → clearchild()：展示区所有牌（杀 + 被弃手牌）同一帧进弃牌堆
```

---

## 5. 验收

| # | 操作 | 期望 |
| :-: | --- | --- |
| 1 | AI 装雌雄，杀玩家，玩家确认弃一张 | 被弃的牌进入展示区、与【杀】并排，**不是**直接消失 |
| 2 | 接上，玩家确认后立刻观察展示区 | 【杀】仍在展示区，直到【闪】响应与后续效果结束 |
| 3 | 玩家取消弃牌 | AI 摸一张；展示区【杀】同样保留到响应结束 |
| 4 | 玩家用雌雄杀 AI | 玩家摸一张，不弹 UI、不弃牌（现有行为不变） |
| 5 | 玩家出闪 | 展示区在响应结束后统一清空（【杀】+【闪】+ 被弃牌） |
| 6 | 玩家不出闪 | 展示区保留到伤害结算完，再统一清空 |
| 7 | 被弃的牌是最后一张手牌 | 手牌区立刻少一张，展示区多一张，无空引用 |
| 8 | 贯石斧：目标出闪后弹选牌 UI | 期间【杀】【闪】不被清掉（同一处修复） |
| 9 | 连续两回合触发雌雄 | 上一轮的展示区已清空，无残留 |

---

## 6. 改动清单

| # | 文件 | 方法/位置 | 改动 | 改动量 |
| :-: | --- | --- | --- | :-: |
| 1 | `Assets/Scripts/General.cs` | 展示区函数组（`PrepareDisplayCard` 附近） | 新增 `public void ShowDiscardCard(GameObject)` | +6 行 |
| 2 | `Assets/Scripts/UI/CiXiongUI.cs` | `Ask`（`CiXiongUI.cs:60-61`） | `MoveToDiscard` → `owner.ShowDiscardCard` | 1 行 |
| 3 | `Assets/Scripts/General.cs` | `WaitForResolution`（`General.cs:1603-1607`） | busy 增加 `plcontrol.IsSkillSelecting` | +3 行 |

没有场景改动。第 3 项同时覆盖雌雄和贯石斧。

---

## 7. 已修复、不再跟踪

以下问题已在代码中修好，本文不再保留分析：

- 麒麟弓完全不触发（`DealShaDamage` 的 `applied` 符号）；
- 麒麟结算时出牌 UI 没隐藏（`ResolveQiLin` 里补 `ChouPaiUI.IsResolving` + `SyncUI`）；
- 过河拆桥 / 麒麟弃置的牌进展示区、去掉单独的 1 秒等待，统一由 `ResolveCard` 收尾弃置；
- `PrepareDisplayCard` 补 `SetActive(true)`，装备槽来的隐藏牌在展示区可见。

其余“优化性质”的条目（濒死保护、`Instance` 兜底、`WaitUntil` 超时、
`MountOnly` 按槽位过滤等）已移到 `阶段方案-P19.md` 第 10 节。
