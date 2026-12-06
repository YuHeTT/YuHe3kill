# P24 Bug 修复：当前版本排查

> 对应 P24 主方案：[阶段方案-P24.md](阶段方案-P24.md)
>
> 本文只保留当前版本仍然存在的问题。

---

## 1. 火攻敌方展示的是牌背

### 1.1 根因

**文件**：`Assets/Scripts/UI/HuoGongUI.cs`  
**方法**：`ShowSlotCard`

当前：

```csharp
CardFace face = clone.GetComponent<CardFace>();
if (face != null)
    face.ShowFront();
```

`CardFace` 的当前实现：

```csharp
private Sprite front;

public void ShowFront()
{
    if (image == null) image = GetComponent<Image>();
    if (image == null) return;

    if (front == null) front = image.sprite;
    if (front != null) image.sprite = front;
}
```

敌人的手牌实际是背面：

- `CardController.SetFace(card, false)`；
- 原卡 `CardFace.front` 缓存了正面；
- clone 的 `CardFace.front` 是空的；
- clone 的当前 `image.sprite` 已经是牌背；
- `ShowFront()` 第一次执行时把**牌背**缓存成 `front`；
- 所以展示槽里仍然是牌背。

### 1.2 修复

`CardFace` 增加正面访问：

```csharp
public Sprite FrontSprite => front;

public void ShowFront(Sprite frontSprite)
{
    if (frontSprite != null)
        front = frontSprite;

    ShowFront();
}
```

`HuoGongUI.ShowSlotCard` 改为：

```csharp
CardFace sourceFace = source.GetComponent<CardFace>();
CardFace cloneFace = clone.GetComponent<CardFace>();

if (sourceFace != null && cloneFace != null)
    cloneFace.ShowFront(sourceFace.FrontSprite);

CardButton button = clone.GetComponent<CardButton>();
if (button != null)
    button.DisableForDisplay();
```

必须先恢复正面，再 `DisableForDisplay()`。

---

## 2. 玩家弃牌后没有停留 1.2 秒

### 2.1 当前流程

**文件**：`Assets/Scripts/General.cs`  
**方法**：`ResolveHuoGong`

当前：

```csharp
if (ui.Confirmed && ui.DiscardCard != null)
{
    CardController.Instance.MoveToDiscard(
        ui.DiscardCard);

    target.TakeDamage(
        1, this, DamageType.Huo);
}

ui.Hide();
```

弃牌、伤害、隐藏 UI 在同一帧完成，玩家看不到弃置槽里的牌。

### 2.2 修改

```csharp
if (ui.Confirmed && ui.DiscardCard != null)
{
    CardController.Instance.MoveToDiscard(
        ui.DiscardCard);

    // 弃置牌先在 Discard 槽停留 1.2 秒。
    yield return new WaitForSeconds(1.2f);

    target.TakeDamage(
        1, this, DamageType.Huo);
}

ui.Hide();
```

表现：

```text
玩家点 Confirm
→ Discard 槽显示弃置牌
→ 停留 1.2 秒
→ 造成 1 点火焰伤害
→ 隐藏 HuoGongUI
```

取消时不做 1.2 秒等待，直接隐藏。

---

## 3. 验证

| # | 操作 | 期望 |
| :-: | --- | --- |
| 1 | 火攻敌方 | 展示槽显示敌人手牌正面 |
| 2 | 展示槽/弃置槽点击 | 无效 |
| 3 | 玩家弃牌 | 弃置槽显示弃置牌 |
| 4 | 弃牌后 | 停留 1.2 秒再造成伤害 |
| 5 | 伤害后 | HuoGongUI 隐藏 |
| 6 | 火攻取消 | 直接隐藏，无伤害 |