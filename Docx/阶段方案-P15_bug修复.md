# P15_bug 修复：五谷空牌残留

> 当前状态：
> - `adjustdis` 首次居中已修复；
> - 剩余牌已改为 UI 隐藏后再进弃牌堆；
> - `HandCardPresenter.IsBusy` 已加 `WuGuUI.IsResolving`；
> - `Confirm.OnClick` 已绑定；
> - 最后一人 1.2s 收尾正常；
> - `ShowCards` 已移到 `ResolveWuGu`。
>
> 目前只剩一个边界问题：**翻牌为 0 时，`ShowCards` 已把 title/CardList 打开，但没有 `Hide`。**

---

## 1. 现象

**文件**：`Assets/Scripts/General.cs`  
**类**：`General`  
**方法**：`ResolveWuGu()`  
**位置**：`WuGuUI.Instance.ShowCards(cards);` 后面的 `if (cards.Count == 0)` 分支。

`ResolveWuGu`：

```csharp
List<GameObject> cards =
    CardController.Instance.RevealTopCards(2, WuGuUI.Instance.CardList);

WuGuUI.Instance.ShowCards(cards);

if (cards.Count == 0)
{
    WuGuUI.IsResolving = false;
    ResponseFlow.SyncUI();
    yield break;
}
```

如果牌堆已经空到一张都翻不出来：

- `ShowCards` 已经激活 title/CardList；
- `cards.Count == 0` 直接返回；
- 没有 `Hide`；
- 五谷 UI 会残留。

## 2. 修复

```csharp
WuGuUI.Instance.ShowCards(cards);

if (cards.Count == 0)
{
    WuGuUI.Instance.Hide();
    WuGuUI.IsResolving = false;
    ResponseFlow.SyncUI();
    yield break;
}
```

顺序：

1. `Hide`；
2. 复位 `IsResolving`；
3. `SyncUI` 恢复出牌 UI/手牌。

## 3. 验收

| # | 操作 | 期望 |
| :-: | --- | --- |
| 1 | 牌堆为空时使用五谷 | UI 不残留 |
| 2 | 正常翻 2 张 | 不受影响 |
| 3 | 结束后 | 出牌 UI/手牌恢复 |
