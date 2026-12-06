# P18_bug 修复：贯石斧空引用、UI 按钮绑定丢失

> 当前三个问题：
> 1. 装备贯石斧，杀被闪时 `General.<ResolveSha>` 抛 `NullReferenceException`；
> 2. 场景里丈八、贯石斧 UI 的按钮 OnClick 变成空；
> 3. `GuanShiFuUI` 根节点激活后，子节点/按钮仍然不显示。
>
> 之前四个 bug（丈八首点、闪不可选、青龙未生效、连弩不生效）已修，本文最后附回归检查。

---

## 1. 贯石斧 NullReferenceException

### 1.1 报错位置

`Assets/Scripts/General.cs` → `General.ResolveSha`：

```csharp
if (this == Mainmanager.manager.playerGeneral)
{
    yield return GuanShiFuUI.Instance.Ask(
        this, target, result => success = result);
}
```

`GuanShiFuUI.Instance` 为 null。

### 1.2 根因

场景里 `GuanShiFuUI` 根节点是 **inactive**：

```text
GuanShiFuUI (m_IsActive: 0)
```

而 `GuanShiFuUI.Instance` 是在 `Awake` 里赋值的：

```csharp
private void Awake()
{
    Instance = this;
    ...
}
```

Unity 不会给未激活的 GameObject 调用 `Awake`。  
所以：

```text
场景加载
  → GuanShiFuUI inactive
  → Awake 不执行
  → GuanShiFuUI.Instance == null
  → ResolveSha 调 Instance.Ask
  → NullReferenceException
```

注意：`GuanShiFuUI.Ask` 内部第一行有 `gameObject.SetActive(true)`，  
但 `Instance.Ask` 在进入 `Ask` 之前就已经空引用了，等不到激活。

### 1.3 修复一：场景激活 GuanShiFuUI

在 `SampleScene` 中把：

```text
playerUI
  └─ Skill
       └─ GuanShiFuUI
```

的 `Inspector → GameObject → Active` 勾上。

然后在 `GuanShiFuUI.Awake` 里主动隐藏：

**文件**：`Assets/Scripts/UI/GuanShiFuUI.cs`  
**类**：`GuanShiFuUI`  
**方法**：`Awake`

```csharp
private void Awake()
{
    Instance = this;

    // 根节点在场景里保持 active，Awake 才能执行；
    // 进入游戏后先隐藏，等贯石斧触发时再 Show。
    Hide();
}
```

`Hide()` 只做：

```csharp
public void Hide()
{
    gameObject.SetActive(false);
}
```

`WeaponSkillUI.Awake` 里现有的：

```csharp
if (guanShiFuUI != null) guanShiFuUI.Hide();
```

可以保留，重复调用无害。

### 1.4 修复二：ResolveSha 加空引用保护

**文件**：`Assets/Scripts/General.cs`  
**类**：`General`  
**方法**：`ResolveSha`  
**位置**：`if (HasEquip("GuanShiFu") && CanUseGuanShiFu())` 内。

```csharp
if (this == Mainmanager.manager.playerGeneral)
{
    if (GuanShiFuUI.Instance == null)
        yield break;

    yield return GuanShiFuUI.Instance.Ask(
        this, target, result => success = result);
}
```

这样即使场景漏挂脚本，也不会每局弹异常。

### 1.5 为什么丈八没有同样报错

`ZhangBaUI` 根节点也是 inactive，但：

- 它是通过 `ZhangBaUI.Show()` 主动激活；
- `Show` 第一行就是 `gameObject.SetActive(true)`；
- 激活后 Unity 立即调用 `Awake`，`Instance` 才被赋值；
- 后续代码用的是 `zhangBaUI` 引用，不是 `Instance`，所以不依赖 Awake 先执行。

`GuanShiFuUI` 是 `ResolveSha` 直接访问 `Instance`，所以必须先激活。

---

## 2. 丈八/贯石斧 UI 按钮 OnClick 变空

### 2.1 先分清两种绑定

Unity 的 `Button.onClick` 有两类监听：

| 类型 | 是否写入场景 | Inspector 是否可见 |
| --- | --- | --- |
| Inspector 里拖的持久绑定 | 是 | 是 |
| 代码 `onClick.AddListener` | 否 | 否 |

当前实现是**代码自动绑定**：

```csharp
confirmButton.GetComponent<Button>().onClick.AddListener(OnConfirm);
cancelButton.GetComponent<Button>().onClick.AddListener(OnCancel);
```

这种绑定：

- 运行时有效；
- 不会写进 `SampleScene.unity`；
- 停止运行后 Inspector 的 OnClick 仍然是空；
- 重新打开场景当然看不到。

所以如果你看到 Inspector 是空，**不代表运行时没绑**。

### 2.2 为什么手动绑定也会变空

如果确实在 Inspector 里拖过，理论上会序列化到场景。变空通常只有几种可能：

1. 场景没有保存（`Ctrl+S` 前切了场景/退出）；
2. 改的是 Prefab 实例，Prefab 重新导入/覆盖后 override 丢失；
3. 改的是另一个同名按钮（`ZhangBaUI` 和 `GuanShiFuUI` 都有 Confirm/Cancel）；
4. 运行时自动绑定和手动绑定同时存在，手动绑定被误删后只剩运行时绑定，看起来就是空。

脚本里没有 `RemoveAllListeners`，不会主动清空 Inspector 绑定。

### 2.3 建议：改成手动绑定，删掉自动绑定

既然你已经在场景里手动绑了，建议不要让脚本再自动加，避免：

- Inspector 看起来空；
- 手动 + 自动双绑定，点一次 Confirm 执行两次；
- 场景和代码行为不一致。

需要删除三处自动绑定：

#### 1. `ZhangBaUI.Awake`

**文件**：`Assets/Scripts/UI/ZhangBaUI.cs`  
**方法**：`Awake`

删除：

```csharp
if (confirmButton != null)
    confirmButton.GetComponent<Button>().onClick.AddListener(OnConfirm);

if (cancelButton != null)
    cancelButton.GetComponent<Button>().onClick.AddListener(OnCancel);
```

保留：

```csharp
private void Awake()
{
    Instance = this;
}
```

#### 2. `GuanShiFuUI.Awake`

**文件**：`Assets/Scripts/UI/GuanShiFuUI.cs`  
**方法**：`Awake`

删除：

```csharp
if (confirmButton != null)
    confirmButton.GetComponent<Button>().onClick.AddListener(OnConfirm);

if (cancelButton != null)
    cancelButton.GetComponent<Button>().onClick.AddListener(OnCancel);
```

保留：

```csharp
private void Awake()
{
    Instance = this;
    Hide();
}
```

#### 3. `WeaponSkillUI.Awake`

**文件**：`Assets/Scripts/UI/WeaponSkillUI.cs`  
**方法**：`Awake`

删除：

```csharp
Button btn = zhangBaButton.GetComponent<Button>();
if (btn != null)
{
    btn.onClick.RemoveListener(OnZhangBa);
    btn.onClick.AddListener(OnZhangBa);
}
```

保留：

```csharp
private void Awake()
{
    if (zhangBaUI != null) zhangBaUI.Hide();
    if (guanShiFuUI != null) guanShiFuUI.Hide();
}
```

然后手动绑定：

| 按钮 | 目标 |
| --- | --- |
| `Skill/ZhangBa` | `WeaponSkillUI.OnZhangBa` |
| `ZhangBaUI/Confirm` | `ZhangBaUI.OnConfirm` |
| `ZhangBaUI/Cancel` | `ZhangBaUI.OnCancel` |
| `GuanShiFuUI/Confirm` | `GuanShiFuUI.OnConfirm` |
| `GuanShiFuUI/Cancel` | `GuanShiFuUI.OnCancel` |

### 2.4 如果坚持自动绑定

如果以后还是想让脚本自动绑，建议先判断场景有没有持久绑定：

```csharp
Button btn = confirmButton.GetComponent<Button>();

if (btn.onClick.GetPersistentEventCount() == 0)
    btn.onClick.AddListener(OnConfirm);
```

这样：

- 手动绑了 → 不重复加；
- 手动没绑 → 运行时兜底；
- Inspector 仍然可能是空，但不会双触发。

---

## 3. 根节点激活后仍然不显示

### 3.0 真正原因：子节点自己是 inactive

场景 YAML 当前是：

| 节点 | `m_IsActive` |
| --- | --- |
| `GuanShiFuUI` 根 | 1 |
| `Confirm` | 0 |
| `Cancel` | 0 |
| `Text` | 0 |
| `Timer` | 0 |

同样，`ZhangBaUI` 的：

| 节点 | `m_IsActive` |
| --- | --- |
| `ZhangBaUI` 根 | 1 |
| `Confirm` | 0 |
| `Cancel` | 0 |
| `Text` | 0 |
| `Timer` | 0 |

Unity 里：

```text
父节点 SetActive(true)
  ≠ 子节点 SetActive(true)
```

子节点自己有 `activeSelf`。  
只做：

```csharp
gameObject.SetActive(true);
```

只会激活根节点；`Confirm`、`Cancel`、`Text` 仍然是 inactive，  
所以根节点 active 但按钮什么都不显示。

### 3.0.1 修复

`GuanShiFuUI.Show()` 和 `ZhangBaUI.Show()` 必须逐个激活：

```csharp
if (confirmButton != null) confirmButton.SetActive(true);
if (cancelButton != null) cancelButton.SetActive(true);
if (text != null) text.SetActive(true);
```

`Timer` 当前不启用，不需要激活。

这是本次“根节点 active 但子节点全隐藏”的直接修复。

### 3.1 先确认 CanUseGuanShiFu

根节点 active 只保证 `Awake` 执行，不代表 UI 在触发时会显示。

`ResolveSha` 只在：

```csharp
if (HasEquip("GuanShiFu") && CanUseGuanShiFu())
```

成立时才进入 UI。  
`CanUseGuanShiFu()` 要求手牌 + 装备 **至少 2 张**：

- 只有贯石斧自己，没有手牌 → 不够；
- 用杀后只剩 1 张手牌 + 贯石斧 → 够；
- 用杀后 0 张手牌 + 贯石斧 → 不够。

如果不够，不显示 UI 是正常规则，不是 bug。  
可以在 `ResolveSha` 里加临时日志：

```csharp
if (HasEquip("GuanShiFu") && !CanUseGuanShiFu())
    Debug.Log("[贯石斧] 手牌+装备不足两张");
```

### 3.2 `Ask` 必须走 `Show`

`WeaponSkillUI.Awake` 会先：

```csharp
guanShiFuUI.Hide();
```

把根节点关掉。  
`GuanShiFuUI.Ask` 只写：

```csharp
gameObject.SetActive(true);
```

在根节点 inactive 的情况下，第一次 `SetActive(true)` 会触发 `Awake`；  
如果 `Awake` 里又 `Hide()`，就会立刻被关掉。  
所以 `Ask` 应调用统一的 `Show()`：

```csharp
public IEnumerator Ask(
    General owner,
    General target,
    System.Action<bool> onResult)
{
    ...
    Show();
    MoveEquipmentCardsToHand();
    ...
}
```

`Show()`：

```csharp
public void Show()
{
    if (transform.parent != null)
        transform.parent.gameObject.SetActive(true);

    gameObject.SetActive(true);

    if (!gameObject.activeSelf)
        gameObject.SetActive(true);

    // 关键：Confirm/Cancel/Text 在场景里本身也是 inactive。
    // 只激活根节点不够，必须逐个激活子节点。
    if (confirmButton != null) confirmButton.SetActive(true);
    if (cancelButton != null) cancelButton.SetActive(true);
    if (text != null) text.SetActive(true);

    transform.SetAsLastSibling();
}
```

### 3.3 `ResolveSha` 兜底查找

即使场景里根节点被误关，`Instance` 也可能是 null。  
`ResolveSha` 里用 `FindObjectOfType<GuanShiFuUI>(true)` 兜底：

```csharp
GuanShiFuUI ui = GuanShiFuUI.Instance;

if (ui == null)
    ui = FindObjectOfType<GuanShiFuUI>(true);

if (ui == null)
{
    Debug.LogError("[贯石斧] 找不到 GuanShiFuUI。", this);
    yield break;
}

yield return ui.Ask(this, target, result => success = result);
```

### 3.4 父节点 Skill 被关

`Show()` 里先：

```csharp
transform.parent.gameObject.SetActive(true);
```

防止 `GuanShiFuUI.activeSelf == true`，但父节点 `Skill` 是 inactive，  
导致 `activeInHierarchy == false`，UI 实际不显示。

### 3.5 子节点全部隐藏时怎么查

当前场景：

| 节点 | 状态 |
| --- | --- |
| `GuanShiFuUI` 根 | active（你已勾） |
| `Confirm` | **inactive（0）** |
| `Cancel` | **inactive（0）** |
| `Text` | **inactive（0）** |
| `Timer` | inactive（0） |

如果运行时看不到按钮，按顺序查：

1. **根节点是否又变成 inactive**  
   `WeaponSkillUI.Awake` 会调用 `guanShiFuUI.Hide()`，这是正常的初始隐藏。  
   触发时必须由 `Ask` 再 `SetActive(true)`。

2. **`ResolveSha` 有没有进入贯石斧分支**  
   在：

   ```csharp
   if (HasEquip("GuanShiFu") && CanUseGuanShiFu())
   ```

   前加：

   ```csharp
   bool has = HasEquip("GuanShiFu");
   bool can = CanUseGuanShiFu();
   int hand = cardlistcontrol != null
       ? cardlistcontrol.transform.childCount
       : -1;

   Debug.Log($"[贯石斧] Has={has} CanUse={can} Hand={hand}");
   ```

3. **`CanUseGuanShiFu` 是否不足两张**  
   只有贯石斧、零手牌 → 1 张，不显示 UI 是正确的。  
   必须手牌 + 装备合计 ≥ 2。

4. **杀的使用者是不是玩家**  
   `ResolveSha` 只有：

   ```csharp
   if (this == Mainmanager.manager.playerGeneral)
   ```

   才会走 `GuanShiFuUI.Ask`。  
   如果是 AI 的杀被闪，走的是：

   ```csharp
   success = TryGuanShiFuAI(target);
   ```

   AI 不显示 UI，这是设计行为，不是 bug。

5. **`GuanShiFuUI.Instance` 是否为 null**  
   `Instance` 为 null 时，`ResolveSha` 会空引用，根本到不了 `Ask`。  
   根节点 active 是前提。

6. **`Ask` 是否执行到 `gameObject.SetActive(true)`**  
   在 `Ask` 第一行加：

   ```csharp
   Debug.Log($"[贯石斧] Ask root={gameObject.activeSelf}");
   ```

7. **父节点 `Skill` 是否 active**  
   `GuanShiFuUI.activeSelf == true` 但父节点 inactive 时，  
   `activeInHierarchy == false`，UI 不显示。

8. **子节点是否 active**  
   这是本次的直接原因：`Confirm`、`Cancel`、`Text` 在场景里都是 `m_IsActive: 0`。  
   `Show()` 必须逐个：

   ```csharp
   confirmButton.SetActive(true);
   cancelButton.SetActive(true);
   text.SetActive(true);
   ```

   只激活根节点不会显示按钮。

### 3.6 为什么只改 Show 解决不了

`Show()` 只有在 `Ask()` 被调用时才执行。  
如果：

- `HasEquip("GuanShiFu")` 为 false；
- `CanUseGuanShiFu()` 不足两张；
- 杀的使用者是 AI；
- `ResolveSha` 没有进入 `Result.Played` 分支；
- `GuanShiFuUI.Instance` 仍为 null；

那么 `Ask()` 根本不会执行，改 `Show()`、把根节点 active、把子节点 active 都不会显示 UI。

所以正确排查顺序是：

```text
杀被闪
  ├─ 使用者不是玩家 → AI 自动处理，不显示 UI（正常）
  ├─ 使用者是玩家
       ├─ 没有贯石斧 → 不显示（正常）
       ├─ 手牌+装备 < 2 → 不显示（正常）
       ├─ Instance == null → 先解决空引用
       └─ Ask 被调用
            └─ 再检查 root / 父节点 / 子节点
```

当前脚本没有应用文档里的代码修改；  
如果 `Ask` 没有被调用，文档里的 `Show()` 方案确实不会改变现象。

---

## 4. 其他检查

### 4.1 `ZhangBaUI` 根节点

`ZhangBaUI` 根节点当前是 active，初始隐藏由 `WeaponSkillUI.Awake` 的 `zhangBaUI.Hide()` 完成。

- `Awake` 只赋 `Instance`，**不要调用 `Hide()`**；
- `Show()` 必须逐个激活 `Confirm`/`Cancel`/`Text`；
- 只激活根节点时，子节点仍是 `m_IsActive:0`，UI 还是空白。

如果 `Awake` 里又 `Hide()`，会回到“第一次点击只隐藏出牌 UI”的 bug。

### 4.2 青龙

当前 `CanUse` 已删除无条件的：

```csharp
if (cnt_sha <= 0) return false;
```

`usecard` 已改成：

```csharp
if (IsOwnPlayPhase() && !CanUse(id, ignoreShaCount))
```

`ResponseFlow` AI 也已传 `ignoreShaCount`。青龙链路正常。

### 4.3 连弩

同样依赖 `CanUse` 的条件：

```csharp
if (!ignoreShaCount &&
    !HasEquip("ZhuGeLianNu") &&
    cnt_sha <= 0)
    return false;
```

连弩装备后不再检查次数，移除后恢复。

### 4.4 闪

`HandCardPresenter.RefreshAll` 已是：

```csharp
bool canClick = controller.IsSkillSelecting
    ? !ctx.IsGameOver
    : CardRules.CanClick(card.CardId, ctx);
```

技能选择时绕过 `CardRules` 的 `IsResponseOnly`，丈八/贯石斧都能选闪。

---

## 5. 验收

| # | 操作 | 期望 |
| :-: | --- | --- |
| 1 | 装备贯石斧，杀被闪 | GuanShiFuUI 根、Confirm、Cancel、Text 全部 active 且可见 |
| 2 | 贯石斧 Confirm | 弃两张，伤害生效 |
| 3 | 贯石斧 Cancel | 杀仍被闪 |
| 4 | 场景中查看 Confirm/Cancel | 手动绑定存在且只有一个 |
| 5 | 点击一次 Confirm | 只执行一次 |
| 6 | 丈八第一次点击 | 立即显示 ZhangBaUI |
| 7 | 丈八/贯石斧选闪 | 闪可点 |
| 8 | 青龙取消/再杀 | 取消无惩罚；再杀正常 |
| 9 | 连弩用完后装上 | 杀恢复可点 |
| 10 | Console | 无 NullReferenceException |

---

## 6. 改动清单

| # | 文件 | 改动 |
| :-: | --- | --- |
| 1 | 场景 `GuanShiFuUI` | 根节点设为 active |
| 2 | `UI/GuanShiFuUI.cs` | `Awake` 设置 Instance 后 `Hide()`；`Show()` 中逐个激活 `Confirm`/`Cancel`/`Text`；`Ask` 调 `Show()`；删除自动绑定 |
| 3 | `UI/ZhangBaUI.cs` | `Show()` 中逐个激活 `Confirm`/`Cancel`/`Text`；删除自动绑定；`Awake` 不 Hide |
| 4 | `UI/WeaponSkillUI.cs` | 删除 `ZhangBa` 自动绑定 |
| 5 | `General.cs` | `ResolveSha` 用 `FindObjectOfType<GuanShiFuUI>(true)` 兜底 |
| 6 | 场景 | 手动绑定 5 个按钮 |
