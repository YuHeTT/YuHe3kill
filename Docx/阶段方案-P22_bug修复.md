# P22 Bug 修复（第四轮）

> 对应主方案：[阶段方案-P22.md](阶段方案-P22.md)
>
> 本文只保留仍会影响游戏逻辑的问题。
> Origin、卡死、Result、判定区位置等已修复内容不再列出。

---

## 0. 当前剩余问题

| # | 问题 | 影响 |
| :-: | --- | --- |
| 1 | 闪电转移时对方已有闪电，当前闪电直接消失 | 应该留在自己判定区 |
| 2 | 闪电伤害导致濒死时，直接进入摸牌/出牌 | 濒死还没结束 |
| 3 | 敌人只有判定区有牌时，过河/顺手不可用 | 目标区域判断漏了判定区 |
| 4 | 闪电留在自己判定区后，同一阶段可能再次判定 | 需要快照式判定 |

---

## 1. 闪电转移时对方已有闪电

### 1.1 当前行为

`PanDingFlow.TransferLightning` 当前：

```csharp
for (int i = 0; i < nextList.childCount; i++)
{
    if (nextList.GetChild(i).name == "ShanDian")
    {
        // 对方已有闪电，不再重复放入。
        return;
    }
}
```

问题是：

- 当前闪电的展示件已经在 `ResolveOne` 开头被销毁；
- 实际牌 `handCard` 在 `Origin`；
- 这里直接 `return`，既没有重新放回自己判定区，也没有把实际牌移出 `Origin`；
- 下一次 `ShowBG` 清空 `Origin`，实际牌被销毁。

所以看起来是“直接消失”。

### 1.2 正确行为

对方判定区已有闪电时：

```text
不转移到对方
不弃置
重新放回当前判定者的判定区
本阶段不再重复判定
```

### 1.3 修改思路

`TransferLightning` 不再返回 `void`，改为返回结果：

```csharp
private enum LightningTransferResult
{
    MovedToNext,
    StayedInCurrent,
    Discarded
}
```

#### 对方已有闪电

不要 `return`，改为：

```csharp
if (HasShanDian(nextList))
{
    ReturnLightningToCurrent(judge, handCard);
    return LightningTransferResult.StayedInCurrent;
}
```

#### 重新放回自己判定区

```csharp
private void ReturnLightningToCurrent(
    General judge,
    GameObject handCard)
{
    Transform selfList = GetPandingList(judge);
    if (selfList == null)
    {
        CardController.Instance.MoveToDiscard(handCard);
        return;
    }

    GameObject display = Instantiate(
        shanDianDisplayPrefab, selfList, false);
    display.name = "ShanDian";

    EquipmentCard link = display.GetComponent<EquipmentCard>();
    if (link == null)
        link = display.AddComponent<EquipmentCard>();

    link.handCard = handCard;

    handCard.transform.SetParent(
        CardController.Instance.transform, false);
    handCard.SetActive(false);
}
```

### 1.4 修改位置

文件：`Assets/Scripts/PanDingFlow.cs`  
方法：`TransferLightning`  
位置：`nextList` 获取之后、创建对方展示件之前。

---

## 2. 闪电留在自己判定区后重复判定

### 2.1 问题

`Resolve` 当前是：

```csharp
while (pandingList.childCount > 0)
{
    Transform last = pandingList.GetChild(
        pandingList.childCount - 1);

    ...
}
```

如果闪电被重新放回**当前判定区**，`childCount` 又大于 0，  
同一个阶段会再次取到它，重复判定。

### 2.2 修改：开始时快照

文件：`Assets/Scripts/PanDingFlow.cs`  
方法：`Resolve`

需要补：

```csharp
using System.Collections.Generic;
```

```csharp
List<Transform> pending = new List<Transform>();

for (int i = 0; i < pandingList.childCount; i++)
    pending.Add(pandingList.GetChild(i));

// 从最后一个开始倒序
for (int i = pending.Count - 1; i >= 0; i--)
{
    Transform current = pending[i];
    if (current == null) continue;

    GameObject display = current.gameObject;
    EquipmentCard link = display.GetComponent<EquipmentCard>();

    if (link == null || link.handCard == null)
    {
        display.transform.SetParent(null, false);
        Destroy(display);
        yield return null;
        continue;
    }

    yield return ResolveOne(judge, display, link);
}
```

关键：

- `pending` 在阶段开始时确定；
- 闪电重新放回当前列表后，不在 `pending` 里；
- 本阶段不会再次判定；
- 下一次判定阶段才会处理。

### 2.3 注意

不要再用 `while (pandingList.childCount > 0)`。  
否则“重新放回当前列表”必然造成同阶段重复判定。

---

## 3. 闪电伤害后没有等待濒死

### 3.1 问题

`PanDingFlow` 当前：

```csharp
ApplyEffect(judge, cardName, effective);
```

闪电：

```csharp
judge.TakeDamage(3, judge, DamageType.Lei);
```

`TakeDamage` 可能触发：

```text
HP <= 0
→ EnterDying
→ DyingFlow.Begin
```

但 `PanDingFlow` 没有等待，直接继续清理并返回，  
控制器随后进入摸牌/出牌阶段。

### 3.2 修改位置

文件：`Assets/Scripts/PanDingFlow.cs`  
方法：`ResolveOne`  
位置：`ApplyEffect` 之后。

```csharp
ApplyEffect(judge, cardName, effective);

if (cardName == "ShanDian" && effective)
    yield return WaitForDying(judge);

// 判定牌进弃牌堆……
```

### 3.3 `WaitForDying`

`General.WaitForResolution` 是 private，`PanDingFlow` 不能直接调用。  
在 `PanDingFlow` 内新增：

```csharp
private static IEnumerator WaitForDying(General judge)
{
    int idleFrames = 0;

    while (idleFrames < 2)
    {
        bool busy =
            (DyingFlow.Instance != null && DyingFlow.Instance.IsRunning)
            || (judge != null && judge.isDying)
            || (CardRequestCenter.Instance != null &&
                CardRequestCenter.Instance.Current != null);

        if (busy) idleFrames = 0;
        else idleFrames++;

        yield return null;
    }
}
```

### 3.4 判定者死亡

如果闪电把判定者打死：

```csharp
if (judge == null || judge.isdeath)
    yield break;
```

控制器不要再进入摸牌/出牌。  
`playercontroller` / `Enemycontroller` 在 `Resolve` 返回后应先判断：

```csharp
if (judge == null || judge.isdeath)
    yield break;
```

再 `ChangePeriod(...)`。

### 3.5 修改位置汇总

| 文件 | 方法 | 修改 |
| --- | --- | --- |
| `PanDingFlow.cs` | `ResolveOne` | 闪电生效后 `yield return WaitForDying(judge)` |
| `PanDingFlow.cs` | 新增 `WaitForDying` | 等 `DyingFlow.IsRunning` / `judge.isDying` 结束 |
| `playercontroller.cs` | `ResolvePandingPhase` | 判定者死亡不进入摸牌 |
| `Enemycontroller.cs` | `ResolvePandingPhase` | 同上 |

---

## 4. 敌人只有判定区有牌时，过河/顺手不可用

### 4.1 根因

`General.TargetHasAnyCard` 当前只检查：

```csharp
target.cardlistcontrol
target.equiplist
```

没有检查判定区。

```csharp
// 判定区暂时为空
return false;
```

所以敌人只有判定区有牌时：

```text
TargetHasAnyCard = false
→ CanUse 返回 false
→ 过河/顺手不可用
```

### 4.2 修改位置

文件：`Assets/Scripts/General.cs`  
方法：`TargetHasAnyCard`  
位置：`equiplist` 检查之后。

```csharp
Transform pandingList =
    PanDingFlow.Instance != null
        ? PanDingFlow.Instance.GetPandingList(target)
        : target.pandingList;

if (pandingList != null && pandingList.childCount > 0)
    return true;
```

### 4.3 AI 选牌

`ChooseAIChouPai` 当前只优先装备和手牌。  
目标只有判定区有牌时，会返回 null。

在 `ChooseAIChouPai` 末尾加判定区兜底：

```csharp
Transform pandingList =
    PanDingFlow.Instance != null
        ? PanDingFlow.Instance.GetPandingList(target)
        : target.pandingList;

if (pandingList != null)
{
    for (int i = 0; i < pandingList.childCount; i++)
    {
        Transform slot = pandingList.GetChild(i);
        EquipmentCard link = slot.GetComponent<EquipmentCard>();

        if (link == null || link.handCard == null) continue;

        return new ChouPaiPick
        {
            Area = ChouPaiArea.Judgment,
            SourceCard = link.handCard,
            SourceDisplay = slot.gameObject
        };
    }
}
```

### 4.4 其他相关位置

- `General.CanUse` 的过河/顺手分支不需要单独改；
  - 它调用 `TargetHasAnyCard`，修好这个函数即可。
- `General.ResolveChouPai` 也调用 `TargetHasAnyCard`；
  - 同样自动生效。
- `ChouPaiUI.BuildPanding` 负责把判定区显示出来；
  - 已有实现需要确认没有提前 return。
- `General.TakeSourceCard` 的 `Judgment` 分支调用 `RemovePanDingCard`；
  - 已有实现需要确认。

---

## 5. 修改位置总表

| # | 文件 | 方法 | 修改 |
| :-: | --- | --- | --- |
| 1 | `PanDingFlow.cs` | `TransferLightning` | 对方已有闪电时放回当前判定区 |
| 2 | `PanDingFlow.cs` | 新增 `ReturnLightningToCurrent` | 重建当前判定区展示件 |
| 3 | `PanDingFlow.cs` | `Resolve` | 改为阶段开始快照，避免重复判定 |
| 4 | `PanDingFlow.cs` | `ResolveOne` | 闪电伤害后等待濒死 |
| 5 | `PanDingFlow.cs` | 新增 `WaitForDying` | 等 `DyingFlow` 结束 |
| 6 | `playercontroller.cs` | `ResolvePandingPhase` | 判定者死亡不进入下一阶段（待补） |
| 7 | `Enemycontroller.cs` | `ResolvePandingPhase` | 同上（待补） |
| 8 | `General.cs` | `TargetHasAnyCard` | 加入判定区 |
| 9 | `General.cs` | `ChooseAIChouPai` | 不需要改：AI 默认不取玩家判定区 |

---

## 6. 验收

| # | 操作 | 期望 |
| :-: | --- | --- |
| 1 | 闪电转移且对方已有闪电 | 留在自己判定区，不消失 |
| 2 | 闪电留在自己判定区 | 本阶段不再判定，下回合再判 |
| 3 | 闪电造成濒死 | 先完成求桃/濒死，再继续阶段 |
| 4 | 闪电打死判定者 | 不进入摸牌/出牌 |
| 5 | 敌人只有判定区有牌 | 过河/顺手可以使用 |
| 6 | 闪电正常转移 | 对方判定区出现闪电 |
| 7 | 闪电被无懈 | 按对方是否已有闪电决定转移或留在原地 |

---

## 7. P22 修复检查

| 修复 | 状态 |
| --- | --- |
| `ReturnLightningToCurrent` 放回自己判定区 | 已存在 |
| `Resolve` 阶段快照，避免重复判定 | 已存在 |
| `WaitForDying` 等待濒死 | 已存在 |
| `TargetHasAnyCard` 加入判定区 | 已存在 |
| 判定者死亡后控制器不再进入下一阶段 | **已完成** |

已加入的补丁：

```csharp
private IEnumerator ResolvePandingPhase(General judge)
{
    yield return PanDingFlow.Instance.Resolve(judge);

    if (judge == null || judge.isdeath)
        yield break;

    if (PanDingFlow.SkipMopai && PanDingFlow.SkipChuPai)
        ChangePeriod(Period.QiPai);
    else if (PanDingFlow.SkipMopai)
        ChangePeriod(Period.ChuPai);
    else
        ChangePeriod(Period.Mopai);
}
```
