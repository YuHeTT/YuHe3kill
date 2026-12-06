# CardController 源码详解与优化方案

> 详解对象：`Docx/Scripts/CardController.cs`（147 行，2017 版完整实现）
> 工程现状：`Assets/Scripts/CardController.cs` 是 18 行空壳（2026-10-21 创建），当前 `Assets` 工程里没有任何脚本引用它
> 关联脚本：`GameController.cs`、`GeneralThiaData.cs`、`CardUIDisPlay.cs`、`CardButton.cs`、`EnumType.cs`
> 版本：v1.0 ｜ 日期：2026-10-21 ｜ 环境：Unity 2022.3.62f2c1 / C# 9 / uGUI / DOTween
> 说明：本文只做源码分析与优化方案，不修改 `Assets` 下任何脚本。

---

## 0. 结论先行

1. `CardController` **不是卡牌效果控制器**，它只做三件事：维护牌堆、实例化卡牌、把牌从牌堆飞到某一边的手牌区。真正的牌效结算在 `GeneralThiaData.FunctionCard` 和 `EnemyAI.PlayerPlayCard` 里。
2. 旧版牌堆是 **99 张、24 种**，数量全部硬编码在 `CreateCardGoList` 的 24 行 `AddCardList` 里；牌型身份靠 `cardGo` 在 Inspector 里的**下标**。
3. 最大的正确性问题是 **牌堆耗尽后 `Update` 会自动重建整副牌**（第 22–25 行）。由于打出的牌从不回到牌堆，游戏进行到大约第 99 次摸牌后，场上会同时存在多张【杀】【闪】【桃】，牌堆模型彻底失真。
4. 第二个结构性问题：`SendCard` 同时负责"出堆、换皮、删组件、起动画、通知全局状态"，任何一步异常都会让牌堆与场上状态不一致；`GameController.isGetCard` 这个全局 bool 又把发牌完成通知变成了每帧轮询。
5. 优化分三步：**先修 P0（约 1 小时）→ 再拆 `isGetCard`（约 2–3 小时）→ 最后做数据化 + 弃牌堆 + 对象池（1–2 天）**。第 8.3 节给出一份不依赖 `GameController`/`GeneralThiaData`、可直接放进当前 `Assets` 工程的完整实现。

一句话总结：

> `CardController` 是"牌堆 + 发牌动画"的搬运工，但它把牌堆规则、UI 表现和全局回合状态揉在了一个类里。先修掉"牌堆凭空重生"和"下标即牌型"两个 P0，再用事件替掉 `isGetCard`，最后把牌堆数据搬到 `ScriptableObject`，就能得到一套可扩展的牌堆服务。

---

## 1. 先确认你看的是哪一份 CardController

工程里有两份同名脚本，内容完全不同：

| 路径 | 行数 | 状态 | GUID | 是否参与编译 |
| --- | ---: | --- | --- | --- |
| `Assets/Scripts/CardController.cs` | 18 | **空壳**（只有空的 `Start`/`Update`） | `e32600521a8793540bbc88019cf6eda4` | 是，Unity 当前加载的就是它 |
| `Docx/Scripts/CardController.cs` | 147 | 2017 版完整实现（本文详解对象） | `40b3e1b40a36fa8429eae1d14a6c8ded` | 否，`Docx` 在 `Assets` 之外 |

两点必须说清楚：

- **新工程现在没有卡牌逻辑**。在 `Assets` 全目录检索 `CardController`，只命中空壳自身；`SampleScene` 里也没有 `CardController` 组件。所以第 8 节的实现可以自由改字段名，不必担心旧场景序列化数据。
- **两份脚本的 GUID 不同**。如果某个旧场景引用的是 `40b3e1...`，把旧脚本放回 `Assets` 不会自动接上；需要在 Inspector 里重新指定脚本，或保留旧 `.meta` 的 GUID。本文后续行号都指 `Docx/Scripts/CardController.cs`。

---

## 2. 它在整局游戏里的位置

### 2.1 职责边界

| 它负责 | 它不负责 |
| --- | --- |
| 构建牌堆、洗牌、抽牌 | 牌的效果结算（【杀】造成伤害、【桃】回血等） |
| 实例化卡牌 prefab | 手牌排序、扇形/网格布局（由手牌区上的 `GridLayoutGroup`、`SetGrid`、`adjustdis` 负责） |
| 发牌动画、牌背切换、删掉敌人牌的交互组件 | 维护 `thisCard` 手牌列表（由 `GeneralThiaData.ThisCard` 扫描层级得到） |
| 通过 `isGetCard` 通知"有新牌到了" | 出牌、弃牌、判定（`GeneralThiaData.OutCrad` / `DisCard`） |

### 2.2 依赖关系

```
GameController
  │  PlayerSendCard(n) / EnemySendCard(n)
  ▼
CardController ──Instantiate──▶ 24 种卡牌 prefab
  │  SendCard(side)
  │  OutCardMovePos(card, hand)
  │      └─ DOMove 0.5s ──OnComplete──▶ SetParent(hand)
  │                                      GameController.isGetCard = true
  ▼
GameController.Update（下一帧起）
  │  if (isGetCard)
  ├─▶ EnemyAI.thisData.ThisCard(Enemy)      ─┐
  └─▶ PlayerController.thisData.ThisCard(Player) ─┤ 清空 thisCard，再 FindChild(手牌根节点)
                                                  ▼
                                          GeneralThiaData.thisCard
```

`CardController` 只依赖 `GameController` 这一个外部管理器（为了写 `isGetCard`）；此外只用到卡牌 prefab 上的 `CardButton`/`CardUIDisPlay` 组件，不认识 `GeneralThiaData`、`EnemyAI`、`PlayerController`。它把牌挂到手牌区之后，手牌数据由 `ThisCard` 扫描层级重建。

### 2.3 谁调用它

| 调用点 | 调用 | 张数 | 时机 |
| --- | --- | ---: | --- |
| `GameController.cs:43` | `PlayerSendCard(4)` | 4 | 开局 |
| `GameController.cs:44` | `EnemySendCard(4)` | 4 | 开局 |
| `GameController.cs:72` | `PlayerSendCard(2)` | 2 | 玩家出牌阶段开始（`isPlayerSendCard`） |
| `GameController.cs:150` | `EnemySendCard(2)` | 2 | 敌人出牌阶段开始（`isEnemySendCard`） |
| `EnemyAI.cs:391` | `EnemySendCard(2)` | 2 | 敌人使用【无中生有】 |
| `EnemyAI.cs:567` | `PlayerSendCard(2)` | 2 | 玩家使用【无中生有】结算 |

`PlayerSendCard` / `EnemySendCard` 内部只是 `for` 循环调用 `cardController.SendCard(side)`（`GameController.cs:194–211`）。

### 2.4 一次发牌的完整时序

以开局 `PlayerSendCard(4)` 为例：

```
t=0.00  SendCard(Player) ×4（同一帧）
          InstantiateCard()       取 cardLists[^1]，克隆，挂到 targetTrs
          OutCardMovePos()        DOMove(playerTrs.position, 0.5s)
          RemoveAt(^1)            牌堆立刻 -1
t=0.50  4 个 OnComplete 在同一帧触发：
          SetParent(playerTrs)，isGetCard = true ×4
t=0.50  GameController.Update（DOTween 更新之后，或下一帧）看到 isGetCard：
          ThisCard(Enemy)  → 清空 + FindChild(EnemyCardList)
          ThisCard(Player) → 清空 + FindChild(PlayerCardList)
          isGetCard = false
```

几个容易被忽略的点：

- **4 张牌是同一帧起飞的**，目标点都是 `playerTrs.position`，所以飞行过程中完全重叠，最后靠手牌区布局组件分开。视觉上像"一叠牌一起飞"，不是一张一张发。
- **`RemoveAt` 在起飞时执行**，不是落位时执行。飞行中的 0.5 秒里，这张牌既不在牌堆、也不在手牌列表，处于"空中"状态。
- **同一批牌通常在同一帧落位**，所以 4 次 `isGetCard = true` 只会换来**一次**双边全量刷新，不是 4 次。反过来说：如果为了视觉效果给发牌加错峰，每张牌会各占一帧，刷新次数就从 1 次变成 N 次——**错峰必须和事件/批量刷新一起做**，否则只是把性能问题放大。
- **真正让手牌每帧重建的不是发牌，而是 `PlayerController`**：`CardNoClick` / `CardYesClick` / `DesCardNoClick` / `DesCardYesClick` 每个都在开头写 `GameController.Instance.isGetCard = true`，而 `PlayerController.Update` 每帧都会调用它们（`PlayerController.cs:119–189`）。于是 `Wait` / `MayChuPai` / `NeedOutPai` / `QiPai` 阶段 `GameController.Update` 每帧都会刷双边手牌，`GameObject.Find("PlayerCardList")` 每秒约 120 次。
- **开局玩家实际是 6 张，不是 4 张**：`GameController.Start` 先发 4 张，第一帧 `Update` 的 `MayChuPai` 分支又因为 `isPlayerSendCard == true` 补发 2 张（`GameController.cs:70–74`）。敌人则是 4 张，等它的 `MayChuPai` 再补 2 张。

---

## 3. 字段字典（第 8–13 行）

| 行 | 字段 | 类型 | 作用 | 谁赋值 | 风险 |
| ---: | --- | --- | --- | --- | --- |
| 8 | `playerTrs` | `GameObject` | 玩家手牌根节点，也是发牌终点 | Inspector | 未赋值 → `OutCardMovePos` 空引用 |
| 9 | `enemyTrs` | `GameObject` | 敌人手牌根节点 | Inspector | 同上 |
| 10 | `targetTrs` | `GameObject` | 发牌起点（牌堆位置） | Inspector | 未赋值 → `InstantiateCard` 空引用 |
| 11 | `cardGo` | `List<GameObject>` | 24 种卡牌 prefab；**下标即牌型** | Inspector | 顺序一改，30 张【杀】可能变成 30 张【闪】 |
| 12 | `cardLists` | `List<CaedList>` | 99 张牌的运行时牌堆，末尾是牌堆顶 | `Awake` / `Update` | 无容量检查；`CaedList` 没有 `[Serializable]`，Inspector 看不到内容 |
| 13 | `back` | `Image` | 敌人牌的牌背图 | Inspector | 未赋值 → 敌人发牌空引用，且牌堆不会出堆 |

`cardLists` 的命名也有歧义：它实际是"抽牌堆（draw pile）"，不是"手牌列表"；手牌列表叫 `thisCard`（在 `GeneralThiaData` 里）。

---

## 4. 生命周期

### 4.1 `Awake`（16–18 行）

```csharp
void Awake() {
    CreateCardGoList();
}
```

- 在 `GameController.Start` 之前执行，保证开局发牌时牌堆已经就绪。
- **没有任何空值/长度校验**。如果 `cardGo` 在 Inspector 里没填满 24 个：
  - `cardGo` 完全为空 → `cardGo[0]` 抛 `ArgumentOutOfRangeException`，`cardLists.Count` 仍是 0，`Update` 会每帧再次调用 `CreateCardGoList`，于是每帧抛一次异常、刷一条日志。
  - 只填了一部分 → 异常发生在中间，异常之前已经加进去的牌留在 `cardLists` 里，`Count != 0`，`Update` 不会重试；游戏会带着一副**残缺牌堆**继续跑，而且没有任何提示。
- `back` 为 null 不会在 `Awake` 报错，而是在第一次给敌人发牌时炸在 `back.sprite`，此时卡牌已经 `Instantiate` 但还没 `RemoveAt`，牌堆和场上会多出一张"幽灵牌"。

### 4.2 `Update`（21–26 行）

```csharp
void Update () {
    if(cardLists.Count == 0)
    {
        CreateCardGoList();
    }
}
```

这不是"每帧检查牌堆是否为空"的普通轮询，而是一个**隐式的牌堆重置机制**：

- 牌堆抽空 → 下一帧自动重建 99 张 → 洗牌 → 继续摸。
- 已经打出的牌不会回到牌堆，所以重建后牌的总量变成"场上已有的牌 + 新 99 张"，同一张牌可能出现多份。
- 如果 `cardGo` 配置错误导致 `CreateCardGoList` 抛异常，这个 `Update` 会变成每帧异常源。
- 每帧一次 `Count == 0` 判断本身开销可以忽略，但它把"牌堆耗尽"这个重要游戏事件藏在了表现层的 `Update` 里，既不能暂停游戏，也不能弹提示，更不能触发"平局/重洗"规则。

### 4.3 为什么没有 `Start`

牌堆必须在任何 `Start` 发牌之前准备好，所以放在 `Awake` 是对的。但"准备牌堆"不等于"无条件重建"，正确做法是 `Awake` 构建一次，之后由 `TryDraw` 在抽牌时决定是否洗回弃牌堆。

---

## 5. 方法逐个讲

### 5.1 `SendCard`（29–47 行）

```csharp
public void SendCard(PlayerAndEnemy playerAndEnemy)
{
    GameObject go = InstantiateCard();                 // ① 取牌堆末尾并克隆
    if(playerAndEnemy == PlayerAndEnemy.Player)
    {
        OutCardMovePos(go, playerTrs.transform);       // ② 飞向玩家手牌区
        go.transform.localScale = Vector3.one;         // ③ 立刻归一化缩放
    }
    else
    {
        go.GetComponent<Image>().sprite = back.sprite; // ④ 换牌背
        Destroy(go.transform.GetComponent<CardUIDisPlay>()); // ⑤ 删悬停提示
        Destroy(go.transform.GetComponent<CardButton>());    // ⑥ 删出牌按钮
        Destroy(go.transform.GetComponent<Toggle>());        // ⑦ 删勾选
        OutCardMovePos(go, enemyTrs.transform);
        go.transform.localScale = Vector3.one;
    }
    cardLists.RemoveAt(cardLists.Count - 1);           // ⑧ 出堆
}
```

#### 玩家分支与敌人分支的差异

| 步骤 | 玩家 | 敌人 |
| --- | --- | --- |
| 牌面 | prefab 原图 | 换成 `back.sprite` |
| `CardUIDisPlay`（悬停说明） | 保留 | `Destroy` |
| `CardButton`（选中/出牌） | 保留 | `Destroy` |
| `Toggle`（勾选） | 保留 | `Destroy` |
| 目标点 | `playerTrs` | `enemyTrs` |

敌人牌的三个组件是**销毁**而不是禁用。这带来两个后果：

1. `Destroy(Component)` 是延迟到帧末执行的。在同一个帧里 `GetComponent<CardButton>()` 仍然能拿到它，只是 `enabled` 还是 true；如果这期间有别的代码调用它，行为不可预期。
2. 组件先被 `Instantiate` 创建、再被 `Destroy`，完全抵消了 prefab 复用的意义；想上对象池就必须改成 `enabled = false`（见 8.3）。

另外，敌人牌只关了 `CardUIDisPlay`/`CardButton`/`Toggle`，**没有关 `Image.raycastTarget`**。如果敌人手牌区和玩家 UI 有重叠，敌人牌仍可能挡住射线。

#### 隐藏契约：两个方法都取"末尾"

`InstantiateCard()` 取 `cardLists[cardLists.Count - 1]`，`SendCard` 末尾又 `RemoveAt(cardLists.Count - 1)`。两者之间没有任何参数传递，靠"列表末尾"这个隐式契约对齐。

这带来三个问题：

- 如果有人在 `InstantiateCard` 和 `RemoveAt` 之间改了 `cardLists`（比如另一个脚本也发牌），取到的牌和弹出的牌可能不是同一张。
- `InstantiateCard` 是 `public` 的，外部直接调用它就能"预览"一张牌而不出堆，然后下一次 `SendCard` 又实例化同一张，造成重复。
- 如果中间任何一步抛异常（`back` 为空、`playerTrs` 为空），`RemoveAt` 不会执行，牌堆没减，但场上已经多了一个实例。

#### 出堆时机

`RemoveAt` 在动画开始时就执行，所以飞行中的牌不属于任何集合。对于单机卡牌游戏这通常没问题，但如果有"发牌中途存档/断线重连"的需求，需要把"抽牌"建模成"先移到 in-flight 集合，落位后再进手牌"。

#### 缩放

`localScale = Vector3.one` 在 `OutCardMovePos` 之后立刻执行，也就是说**起飞瞬间就缩放**，不是落位后。如果 prefab 本身是 0.8 倍大小，会看到牌突然变大再飞。`InstantiateCard` 里没有统一设置缩放，建议在实例化时就设为 1。

### 5.2 `OutCardMovePos`（54–61 行）

```csharp
public void OutCardMovePos(GameObject gameObject, Transform tarGetPos)
{
    gameObject.transform.DOMove(tarGetPos.position, 0.5f).OnComplete(() =>
    {
        gameObject.transform.SetParent(tarGetPos);
        GameController.Instance.isGetCard = true;
    });
}
```

逐点解释：

- **`DOMove` 用的是世界坐标**。对 UI 来说，`RectTransform.position` 就是世界坐标，所以 Overlay 和 Camera 模式的 Canvas 都能动；但它不是"相对父节点的局部坐标"，如果父节点在飞行期间移动，目标点不会跟着变。
- **`0.5f` 是硬编码**，默认缓动是 DOTween 的 `OutQuad`。想改时长只能改代码。
- **`SetParent(tarGetPos)` 等价于 `SetParent(tarGetPos, true)`**，即保持世界坐标。落位后牌仍停在手牌根节点的原点附近，接下来靠手牌区上的 `GridLayoutGroup` 重新排位。如果手牌区没有布局组件，所有牌会叠在同一点。
- **`GameController.Instance.isGetCard = true` 是唯一的"完成通知"**。这是一个全局可变 bool，由 `GameController.Update` 轮询消费。`CardController` 因此硬依赖 `GameController`，无法单独在别的场景/工程复用。
- **没有 `.SetLink(gameObject)`**。如果牌在 0.5 秒内被销毁（例如场景切换、被其他逻辑回收），DOTween 可能在目标已销毁时回调，`gameObject.transform` 会抛 `MissingReferenceException`，或者留下一个泄漏的 tween。
- **`GameController.Instance` 可能为 null**。如果这个场景没有 `GameController`，`OnComplete` 会在 `SetParent` 之后抛空引用：牌已经挂到手牌区，但 `isGetCard` 没置位，手牌列表不会刷新。
- **参数名 `gameObject` 遮蔽了 `MonoBehaviour.gameObject`**。当前方法里用的确实是参数（同名局部变量优先），但读代码的人很容易误以为在操作组件自身；改名 `card` 更清楚。

### 5.3 `InstantiateCard`（67–74 行）

```csharp
public GameObject InstantiateCard()
{
    GameObject Go = Instantiate(cardLists[cardLists.Count - 1].CardGo);
    Go.name = cardLists[cardLists.Count - 1].CardGo.name;
    Go.transform.SetParent(targetTrs.transform);
    Go.transform.position = targetTrs.transform.position;
    return Go;
}
```

- **取牌堆末尾**：`cardLists[^1]` 是牌堆顶（最后加入的），`RemoveAt(^1)` 也是 O(1)，这个选择本身是对的。
- **`Instantiate` 出来的克隆体默认叫 `原名(Clone)`**，这里立刻改回 `原名`。这一步不是可有可无的：整个工程的卡牌身份都用 `GameObject.name`：
  - `CardUIDisPlay.OnPointerEnter` 用 `gameObject.name` 查 `CardRuleText`；
  - `AudioController.PlayAudio(name)` 用名字找音频；
  - `GeneralThiaData.OutCrad` / `GetThisCardGo` / `GetCardGo` 都用名字比较；
  - `GeneralThiaData.FunctionCard` 的 `switch (name)` 直接按名字分支。
- **Unity 生命周期细节**：克隆体的 `Awake`/`OnEnable` 在 `Instantiate` 返回之前就已经执行完，而改名发生在返回之后。所以 `CardUIDisPlay` 如果在 `Awake` 里缓存 `gameObject.name`，拿到的是 `Sha(Clone)`，查表永远失败。这也是 `CardUIDisPlay.cs:63–68` 注释里特意写"不要缓存名字"的原因。
- **先 `SetParent` 再设 `position`**：`SetParent(targetTrs.transform)` 默认保持世界坐标，紧接着又把世界坐标设成 `targetTrs.position`，两步有冗余；如果 `targetTrs` 有缩放，克隆体会继承缩放，直到 `SendCard` 里再改成 1。
- **`public` 的隐患**：外部可以只实例化不出堆，造成同一张牌被发两次；应该改成 `private`，或者把"取牌 + 出堆 + 实例化"合并成一个原子方法。

### 5.4 `CreateCardGoList`（76–110 行）

```csharp
public void CreateCardGoList()
{
    AddCardList(5, cardGo[0]);
    AddCardList(30, cardGo[1]);
    AddCardList(15, cardGo[2]);
    // ... 共 24 行 ...
    AddCardList(1, cardGo[23]);

    for (int i = 0; i < cardLists.Count; i++)
    {
        var temp = cardLists[i];
        var randomIndex = Random.Range(0, cardLists.Count);
        cardLists[i] = cardLists[randomIndex];
        cardLists[randomIndex] = temp;
    }
}
```

#### 它做了什么

1. 按 `cardGo[0..23]` 的顺序，把 24 种牌按各自数量塞进 `cardLists`，共 99 张。
2. 对整个列表做一次"洗牌"。

#### 三个问题

1. **不清空**：方法没有 `cardLists.Clear()`。`Awake` 只调用一次时没问题，但它是 `public` 的，`Update` 也会在空时调用；如果有人手动调用第二次，牌堆会变成 198 张，而且旧牌和新牌一起被重新洗。
2. **下标即牌型**：`cardGo[1]` 必须是【杀】、`cardGo[2]` 必须是【闪】。策划/美术在 Inspector 里拖动一下列表顺序，30 张【杀】就可能变成 30 张【闪】，代码不会报错。新增一张牌也必须同时改代码和 Inspector，且保证下标对齐。
3. **洗牌不是 Fisher-Yates**：`for i = 0..n-1` 每次和 `[0, n-1]` 的随机位置交换，不能保证所有排列等概率。一个直观的反例：`n = 3` 时，随机过程有 `3^3 = 27` 种等可能路径，而 3 个元素有 `3! = 6` 种排列，27 不能被 6 整除，所以不可能均匀。牌堆小的时候影响不明显，但这是"实现正确性"问题，修起来只要 5 行。

正确的 Fisher-Yates：

```csharp
for (int i = list.Count - 1; i > 0; i--)
{
    int j = UnityEngine.Random.Range(0, i + 1); // 0..i 闭区间
    (list[i], list[j]) = (list[j], list[i]);
}
```

`Random.Range(int, int)` 的上界是**开区间**，所以 `Range(0, i + 1)` 才是 `0..i`。

### 5.5 `AddCardList`（117–125 行）

```csharp
public void AddCardList(int Number, GameObject CardGo)
{
    CaedList caedList = new CaedList(CardGo.ToString(), CardGo);
    for(int i = 0; i < Number; i++)
    {
        cardLists.Add(caedList);
    }
}
```

- 只创建**一个** `CaedList` 实例，然后往列表里加 N 次同一个引用。因为 `CaedList` 没有 setter、内容不变，这样共享是安全的，也省内存。
- `Name` 参数用 `CardGo.ToString()` 而不是 `CardGo.name`。`CaedList.Name` 在整个工程里**从未被读取**，所以这个参数/字段没有实际作用，可以直接删掉；如果要保留，应该统一用 `CardGo.name`，它的语义更明确。
- `Number <= 0` 时静默无操作；`CardGo == null` 时仍会创建条目，直到 `Instantiate(null)` 才炸。应该在方法入口校验。

### 5.6 `CaedList`（128–147 行）

```csharp
public class CaedList
{
    private string name;
    private GameObject cardGo;

    public string Name { get { return name; } }
    public GameObject CardGo { get { return cardGo; } }

    public CaedList(string Name, GameObject CardGo)
    {
        this.name = Name;
        this.cardGo = CardGo;
    }
}
```

- **类名拼写错误**：`CaedList` 应为 `CardList` 或 `CardEntry`。因为它是 `public` 且和 `CardController` 同文件，改名会影响任何引用它的脚本；当前全工程只有 `CardController` 用它，可以安全重命名。
- **没有 `[System.Serializable]`**：`cardLists` 是 `public` 字段，Unity 会尝试序列化它，但元素类型不可序列化，所以 Inspector 里看不到牌堆内容，也无法在编辑器里检查。建议改成 `private readonly List<CardEntry>`，明确"运行时数据，不参与序列化"。
- **`Name` 从未使用**：可以删掉，只保留 `CardGo`；或者把它变成真正的卡牌 ID 字段，供后续数据化使用。
- **放在同一个文件里**：小工程可以接受；如果按 8.5 做数据化，它会被 `CardData`/`DeckEntry` 替代。

---

## 6. 牌堆构成：99 张、24 种

> 下表按"旧版 Inspector 中 `cardGo` 的常见顺序"推断。数量是 `CreateCardGoList` 里的确定值；**具体哪一张对应哪个下标，以旧场景 Inspector 的实际顺序为准**。如果实际顺序和这张表不一致，正好说明"下标即牌型"的风险已经发生过。

| 下标 | 推断牌名 | 数量 | 类别 | 备注 |
| ---: | --- | ---: | --- | --- |
| 0 | `Jiu`（酒） | 5 | 基本牌 | 与官方标准包一致 |
| 1 | `Sha`（杀） | 30 | 基本牌 | 与官方标准包一致 |
| 2 | `Shan`（闪） | 15 | 基本牌 | 与官方标准包一致 |
| 3 | `Tao`（桃） | 8 | 基本牌 | 与官方标准包一致 |
| 4 | `WuXieKeJi`（无懈可击） | 6 | 锦囊 | 偏多 |
| 5 | `JieDaoShaRen`（借刀杀人） | 2 | 锦囊 | 标准 2 |
| 6 | `WanJianQiFa`（万箭齐发） | 3 | 锦囊 | 偏多 |
| 7 | `NanManRuQin`（南蛮入侵） | 3 | 锦囊 | 标准 3 |
| 8 | `WuZhongShengYou`（无中生有） | 5 | 锦囊 | 偏多 |
| 9 | `ShunShouQianYang`（顺手牵羊） | 1 | 锦囊 | 偏少 |
| 10 | `GuoHeChaiQiao`（过河拆桥） | 1 | 锦囊 | 偏少 |
| 11 | `JueDou`（决斗） | 3 | 锦囊 | 标准 3 |
| 12 | `CiXiongShuangJian`（雌雄双股剑） | 4 | 装备 | 偏多 |
| 13 | `BaiYinShiZi`（白银狮子） | 1 | 装备 | — |
| 14 | `BaGuaZhen`（八卦阵） | 1 | 装备 | — |
| 15 | `GuanShiFu`（贯石斧） | 1 | 装备 | — |
| 16 | `JiaMa`（+1 马） | 1 | 装备 | — |
| 17 | `JianMa`（-1 马） | 1 | 装备 | — |
| 18 | `QiLinGong`（麒麟弓） | 1 | 装备 | — |
| 19 | `QingGangJian`（青釭剑） | 1 | 装备 | — |
| 20 | `QingLongYanYueDao`（青龙偃月刀） | 2 | 装备 | 偏多 |
| 21 | `ZhangBaSheMao`（丈八蛇矛） | 2 | 装备 | 偏多 |
| 22 | `ZhuGeLianNu`（诸葛连弩） | 1 | 装备 | — |
| 23 | `ZhuQueYuShan`（朱雀羽扇） | 1 | 装备 | — |
| | **合计** | **99** | | |

结构：

- 基本牌 58 张（58.6%）：酒 5、杀 30、闪 15、桃 8。
- 锦囊 24 张（24.2%）：无懈 6、无中 5、决斗 3、万箭 3、南蛮 3、借刀 2、顺手 1、过河 1。
- 装备 17 张（17.2%）：12 种，其中雌雄 4、青龙 2、丈八 2，其余各 1。

这张表的顺序和 `CardUIDisPlay.cs` 里 `CardRuleText` 的 24 条键顺序（`Jiu, Sha, Shan, Tao…`）完全一致，所以推断的可信度较高；但最终仍以旧场景 Inspector 的实际顺序为准。

和官方标准包的差异：

- **不是 108 张的标准牌堆**，而是一副 99 张的"已实现卡牌子集"。
- 缺少【桃园结义】【五谷丰登】【乐不思蜀】【闪电】【兵粮寸断】等；这些牌要么没做 prefab，要么没做结算。`ChuPaiState.Panding` / 新工程的 `Period.Panding` 目前是空阶段，也印证了延时锦囊尚未实现。
- 装备数量明显偏多（雌雄 4、青龙 2、丈八 2），顺手/过河各只有 1 张，整体节奏会更偏"拼杀"而不是"控场"。如果这是刻意调的平衡，建议把这张表搬进配置并写注释；如果是随手填的，后续很容易出现"某张牌永远摸不到"（顺手/过河只有 1 张，摸到概率约 1%）。

卡牌身份链（改名会同时打断 4 个系统）：

```
prefab.name ──┬── CardRuleText 的键（悬停说明）
              ├── AudioController.PlayAudio 的音频名
              ├── GeneralThiaData 的 name 比较（出牌、弃牌、找牌）
              └── CardController.InstantiateCard 的改名目标
```

---

## 7. 问题清单

### 7.1 P0：会直接导致错误行为

| # | 行号 | 问题 | 后果 | 建议 |
| ---: | --- | --- | --- | --- |
| 1 | 22–25 | 牌堆空时 `Update` 自动重建整副牌 | 约第 99 次摸牌后出现重复牌；牌堆无限；游戏无法因牌摸完而结束 | 引入弃牌堆；两堆都空时显式失败/平局，不再默认重建 |
| 2 | 78–101 | `cardGo[0..23]` 下标即牌型，数量硬编码 | Inspector 顺序一变就发错牌；新增牌要同时改代码和列表 | 改成 `DeckEntry { prefab, count }` 列表，按 prefab 识别，顺序无关 |
| 3 | 69 + 46 | `InstantiateCard` 取末尾，`SendCard` 末尾 `RemoveAt`，中间无原子性 | 任一步异常就出现"场上多一张、牌堆没减"；`public InstantiateCard` 可重复发牌 | 合并成 `TryDraw(out prefab)` + `Instantiate`，`InstantiateCard` 改私有 |
| 4 | 103–109 | 洗牌不是 Fisher-Yates | 牌序分布有偏，不是等概率 | 从后往前交换 `[0, i]` |
| 5 | 76–110 | `CreateCardGoList` 不清空且 `public` | 调用两次牌堆翻倍；`Awake` 全空异常后 `Update` 每帧重试，部分缺失则留下残缺牌堆 | 加 `Clear`，改私有，只在 `Awake`/显式重开时调用 |
| 6 | 8–13, 40, 56 | 引用无校验 | `cardGo` 全空 → `Awake`/`Update` 每帧异常；只填一部分 → 留下残缺牌堆且不报错；`back` 空 → 敌人发牌炸在 `back.sprite`，牌堆不出堆；`playerTrs` 空 → `OutCardMovePos` 空引用 | `Awake` 统一校验并 `Debug.LogError`；发牌前 `TryDraw` 返回 false |

### 7.2 P1：结构/性能问题

| # | 行号 | 问题 | 后果 | 建议 |
| ---: | --- | --- | --- | --- |
| 7 | 59 | 完成通知是全局 `isGetCard`，`GameController.Update` 轮询 | `CardController` 硬依赖 `GameController`；每批牌落位触发一次双边全量手牌重建，且刷新时机由帧率决定 | 改成 `event Action<PlayerAndEnemy, GameObject> CardDealt` + `Deal(..., onComplete)` |
| 8 | 40–42 | 敌人牌 `Destroy` 三个组件 | 组件先创建再销毁；`Destroy` 延迟到帧末，同帧仍可 `GetComponent`；对象池无法复用 | 改 `enabled = false`，或做两套 prefab（正面/牌背） |
| 9 | 31, 69 | 每张牌 `Instantiate`，出牌后 `Destroy` | GC/实例化开销；99 张牌全部走一遍 | 对象池，按 prefab 分桶 |
| 10 | 29–47 | 4 张牌同帧起飞，目标点相同 | 飞行过程完全重叠，看不出"逐张发牌" | `dealStagger = 0.06s`，或用 DOTween `Sequence` 串行 |
| 11 | 56 | `DOMove` 没有 `SetLink`/`OnKill` | 牌中途被销毁 → `MissingReferenceException` 或泄漏 tween | `.SetLink(card)`，并在 `OnDestroy` 里 `DOTween.Kill` |
| 12 | 58 | 落位后才 `SetParent`，手牌区有布局组件时会二次排位 | 牌先飞到世界坐标，再被 `GridLayoutGroup` 拉回格子，可能看到"跳一下" | 落位前后统一用局部坐标；或让布局组件在落位后再启用 |
| 13 | 全文件 | 没有弃牌堆 | 打出的牌直接 `Destroy`，牌堆只出不进 | `List<GameObject> discardPile` + `ReshuffleDiscard` |
| 14 | 70 + 外部 | `GameObject.name` 同时是显示名、ID、音频键、查表键 | 改一次名，悬停/音频/出牌/找牌全断；重名时无法区分 | 加 `CardView.CardId`，名字只用于兼容；长期换 `CardData.id` |
| 15 | 59 + `PlayerController` | `isGetCard` 不只由发牌置位：`CardNoClick`/`CardYesClick`/`DesCard...` 每帧都会置 true | `Wait`/`MayChuPai`/`NeedOutPai`/`QiPai` 阶段手牌每帧全量重建，`GameObject.Find` 每秒 120 次 | 只在状态切换时刷新；发牌完成用事件 |
| 16 | 11 | `cardGo` 是 `public List<GameObject>` | 任何脚本都能改；Inspector 里没有数量/说明 | `[SerializeField] private List<DeckEntry>` |

### 7.3 P2：代码质量

| # | 行号 | 问题 | 建议 |
| ---: | --- | --- | --- |
| 17 | 1 | `using System.Collections;` 未使用 | 删除 |
| 18 | 7 | 类没有 `sealed`/`[DisallowMultipleComponent]`，无命名空间 | 加 `sealed`/`[DisallowMultipleComponent]`；后续按模块加 namespace |
| 19 | 8–13 | 字段全 `public`，无 `[Header]`/`[Tooltip]` | 改 `[SerializeField] private`，分组标注 |
| 20 | 54 | 参数 `gameObject` 遮蔽 `MonoBehaviour.gameObject` | 改名 `card` |
| 21 | 29, 54, 69 | `playerAndEnemy`、`tarGetPos`、`Go` 命名不一致 | 统一为 `side`、`target`、`card` |
| 22 | 56 | `0.5f`、`5/30/15...` 魔法数字 | 提取 `moveDuration`、牌堆配置表 |
| 23 | 76, 117 | `CreateCardGoList`/`AddCardList` 是 `public` | 私有化；需要外部重开牌堆时提供明确的 `ResetDeck()` |
| 24 | 12 | `cardLists` 是 `public` 可变列表 | 私有；只暴露 `DrawPileCount` |
| 25 | 128 | `CaedList` 拼写错误，且和 `CardController` 同文件 | 重命名 `CardEntry`，可嵌套为 `private sealed class` |
| 26 | 119 | `CardGo.ToString()` 不是明确的 ID 来源，`Name` 从未使用 | 删 `Name`，或改用 `CardGo.name` 并真正使用 |
| 27 | 全文件 | 没有注释说明"牌堆顶是末尾""名字即 ID" | 在字段和 `TryDraw` 上补 XML 注释 |

---

## 8. 优化方案

### 8.1 目标与原则

1. **单一所有权**：只有 `CardController` 能改牌堆；外部只能 `SendCard` / `Deal` / `Discard`，不能直接碰 `cardLists`。
2. **数据与表现分离**：牌堆里存"牌的定义"（prefab 或 `CardData`），场上实例只是它的视图；不要把 `GameObject` 当成牌的数据。
3. **事件代替轮询**：发牌完成用 `CardDealt` 事件或 `Deal` 回调，不要让 `GameController.Update` 每帧看一个 bool。
4. **失败显式化**：牌堆空了就返回 `false`/记日志，不要悄悄重建整副牌。
5. **生命周期安全**：DOTween 用 `SetLink`，卡牌销毁时 tween 必须一起死；协程要有超时兜底。
6. **可配置**：牌的数量写在数据里，不写下标里；新增一张牌只加一条配置。

### 8.2 三条路线

| 路线 | 做什么 | 工作量 | 适用 |
| --- | --- | --- | --- |
| **A. 原地修 P0** | 保留旧 API 和场景引用，修空堆、洗牌、空引用；下标问题先用"按名字配数量"兜住 | 0.5–1 小时 | 旧场景还要继续跑，先止血 |
| **B. 表现层重构** | 事件、错峰、`SetLink`、禁用组件、对象池 | 2–4 小时 | 准备长期维护，手牌数量会变多 |
| **C. 数据/模型分离** | `CardData` + `CardDeck` + `CardView` + 弃牌堆 | 1–2 天 | 要加新牌、做多模式、做存档 |

推荐顺序：**A → B → C**。不要一上来就做 C；先把"牌堆凭空重生"和"下标即牌型"修掉，收益最大、风险最小。

### 8.3 推荐实现（可直接放进当前 `Assets` 工程）

下面这份 `CardController` 不依赖 `GameController`/`GeneralThiaData`，只依赖 `PlayerAndEnemy`、`CardButton`、`CardUIDisPlay`、`Image`、`Toggle`，因此旧工程和新工程都能编译。它保留了 `SendCard(PlayerAndEnemy)` 这个旧入口，同时新增 `Deal`、`Discard`、`CardDealt`。

```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 牌堆与发牌表现。
/// 职责：维护抽牌堆/弃牌堆、抽牌、实例化卡牌、发牌动画、牌面朝向与交互开关。
/// 不负责：牌效结算（由 GeneralThiaData / EnemyAI / General.usecard 负责）、手牌数据列表的维护。
/// </summary>
[DisallowMultipleComponent]
public sealed class CardController : MonoBehaviour
{
    [Serializable]
    public sealed class DeckEntry
    {
        [Tooltip("卡牌 prefab，prefab 名必须等于卡牌 ID")]
        public GameObject prefab;

        [Min(0)] public int count = 1;
    }

    [Header("场景引用")]
    [SerializeField] private Transform playerHand;
    [SerializeField] private Transform enemyHand;
    [SerializeField] private Transform deckAnchor;
    [SerializeField] private Image cardBack;

    [Header("牌堆配置：每张牌一行，顺序无关")]
    [SerializeField] private List<DeckEntry> deckEntries = new List<DeckEntry>();

    [Header("发牌动画")]
    [SerializeField, Min(0f)] private float moveDuration = 0.5f;
    [SerializeField, Min(0f)] private float dealStagger = 0.06f;

    [Header("兜底策略")]
    [Tooltip("抽牌堆与弃牌堆都空时，是否按配置重建整副牌。旧版是无条件重建，会凭空多出已经打出的牌。")]
    [SerializeField] private bool rebuildWhenExhausted = false;

    private readonly List<GameObject> drawPile = new List<GameObject>();
    private readonly List<GameObject> discardPile = new List<GameObject>();
    private readonly HashSet<PlayerAndEnemy> dealingSides = new HashSet<PlayerAndEnemy>();

    /// <summary>一张牌落位后触发：阵营、卡牌实例。</summary>
    public event Action<PlayerAndEnemy, GameObject> CardDealt;

    /// <summary>弃牌堆洗回抽牌堆后触发。</summary>
    public event Action DeckReshuffled;

    public int DrawPileCount => drawPile.Count;
    public int DiscardPileCount => discardPile.Count;

    private void Awake()
    {
        if (playerHand == null) Debug.LogError("[CardController] playerHand 未赋值。", this);
        if (enemyHand == null) Debug.LogError("[CardController] enemyHand 未赋值。", this);
        if (deckAnchor == null) Debug.LogError("[CardController] deckAnchor 未赋值。", this);

        BuildDeck();

        if (drawPile.Count == 0)
        {
            Debug.LogError("[CardController] 牌堆为空：请检查 deckEntries。", this);
        }
    }

    private void OnValidate()
    {
        moveDuration = Mathf.Max(0f, moveDuration);
        dealStagger = Mathf.Max(0f, dealStagger);
    }

    private void OnDisable()
    {
        // 禁用时主动停掉发牌协程，并清掉并发标记，避免再次启用后误判"正在发牌"
        StopAllCoroutines();
        dealingSides.Clear();
    }

    // ---------------- 对外 API ----------------

    /// <summary>发一张牌到指定阵营。返回 false 表示牌堆已空，调用方应结束摸牌。</summary>
    public bool SendCard(PlayerAndEnemy side)
    {
        if (!TryDraw(out GameObject prefab))
        {
            Debug.LogError("[CardController] 抽牌失败：抽牌堆与弃牌堆都为空。", this);
            return false;
        }

        GameObject card = InstantiateCard(prefab);
        PrepareCard(card, side);
        MoveToHand(card, side);
        return true;
    }

    /// <summary>批量发牌，全部落位后回调一次。推荐用它替代 isGetCard 轮询。</summary>
    public Coroutine Deal(PlayerAndEnemy side, int count, Action onComplete = null)
    {
        if (!dealingSides.Add(side))
        {
            Debug.LogWarning($"[CardController] {side} 正在发牌，忽略重复请求。", this);
            return null;
        }

        return StartCoroutine(DealRoutine(side, Mathf.Max(0, count), onComplete));
    }

    /// <summary>把打出的牌记入弃牌堆并销毁。必须在 Destroy 之前调用。</summary>
    public void Discard(GameObject card)
    {
        if (card == null) return;

        GameObject prefab = FindPrefabByName(card.name);
        if (prefab != null)
        {
            discardPile.Add(prefab);
        }
        else
        {
            Debug.LogWarning($"[CardController] 弃牌 {card.name} 不在牌堆配置里，无法回收。", this);
        }

        Destroy(card);
    }

    // ---------------- 牌堆 ----------------

    private void BuildDeck()
    {
        drawPile.Clear();
        discardPile.Clear();

        for (int i = 0; i < deckEntries.Count; i++)
        {
            DeckEntry entry = deckEntries[i];
            if (entry == null || entry.prefab == null || entry.count <= 0) continue;

            for (int n = 0; n < entry.count; n++)
            {
                drawPile.Add(entry.prefab);
            }
        }

        Shuffle(drawPile);
    }

    private bool TryDraw(out GameObject prefab)
    {
        if (drawPile.Count == 0)
        {
            ReshuffleDiscard();

            if (drawPile.Count == 0 && rebuildWhenExhausted)
            {
                BuildDeck();
                Debug.LogWarning("[CardController] 牌堆耗尽，已按配置重建整副牌。", this);
            }
        }

        if (drawPile.Count == 0)
        {
            prefab = null;
            return false;
        }

        int last = drawPile.Count - 1;
        prefab = drawPile[last];
        drawPile.RemoveAt(last);
        return true;
    }

    private bool ReshuffleDiscard()
    {
        if (discardPile.Count == 0) return false;

        drawPile.AddRange(discardPile);
        discardPile.Clear();
        Shuffle(drawPile);
        DeckReshuffled?.Invoke();
        return true;
    }

    private static void Shuffle<T>(IList<T> list)
    {
        // Fisher-Yates：从后往前，每次只和 [0, i] 交换，才是等概率
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    private GameObject FindPrefabByName(string cardName)
    {
        for (int i = 0; i < deckEntries.Count; i++)
        {
            DeckEntry entry = deckEntries[i];
            if (entry != null && entry.prefab != null && entry.prefab.name == cardName)
            {
                return entry.prefab;
            }
        }
        return null;
    }

    // ---------------- 表现 ----------------

    private GameObject InstantiateCard(GameObject prefab)
    {
        GameObject card = Instantiate(prefab, deckAnchor, false);
        card.name = prefab.name; // 名字就是卡牌 ID：音频、规则文案、手牌列表都靠它
        card.transform.localPosition = Vector3.zero;
        card.transform.localScale = Vector3.one;
        return card;
    }

    private void PrepareCard(GameObject card, PlayerAndEnemy side)
    {
        bool faceUp = side == PlayerAndEnemy.Player;

        Image image = card.GetComponent<Image>();
        if (image != null)
        {
            if (!faceUp && cardBack != null) image.sprite = cardBack.sprite;
            image.raycastTarget = faceUp;
        }

        Toggle toggle = card.GetComponent<Toggle>();
        if (toggle != null)
        {
            toggle.isOn = false;
            toggle.interactable = faceUp;
            toggle.enabled = faceUp;
        }

        CardButton button = card.GetComponent<CardButton>();
        if (button != null) button.enabled = faceUp;

        CardUIDisPlay display = card.GetComponent<CardUIDisPlay>();
        if (display != null) display.enabled = faceUp;
    }

    private void MoveToHand(GameObject card, PlayerAndEnemy side)
    {
        Transform hand = side == PlayerAndEnemy.Player ? playerHand : enemyHand;
        if (hand == null)
        {
            Debug.LogError("[CardController] 目标手牌区未赋值，卡牌停在牌堆位置。", this);
            return;
        }

        card.transform
            .DOMove(hand.position, moveDuration)
            .SetEase(Ease.OutQuad)
            .SetLink(card)
            .OnComplete(() =>
            {
                if (card == null) return;

                // true：保持世界坐标。随后由手牌区上的布局组件（GridLayoutGroup 等）排位。
                card.transform.SetParent(hand, true);
                CardDealt?.Invoke(side, card);
            });
    }

    private IEnumerator DealRoutine(PlayerAndEnemy side, int count, Action onComplete)
    {
        int sent = 0;
        int landed = 0;

        Action<PlayerAndEnemy, GameObject> onLanded = (landedSide, card) =>
        {
            if (landedSide == side) landed++;
        };

        CardDealt += onLanded;
        try
        {
            for (int i = 0; i < count; i++)
            {
                if (SendCard(side)) sent++;
                if (dealStagger > 0f) yield return new WaitForSeconds(dealStagger);
            }

            // 等最后一张落位；超时兜底，避免动画被销毁后永久卡住
            float timeout = Time.unscaledTime + moveDuration + 1f;
            while (landed < sent && Time.unscaledTime < timeout)
            {
                yield return null;
            }
        }
        finally
        {
            CardDealt -= onLanded;
            dealingSides.Remove(side);
        }

        onComplete?.Invoke();
    }
}
```

#### 这份实现相对旧版的关键变化

| 变化 | 旧版 | 新版 |
| --- | --- | --- |
| 牌堆配置 | `cardGo[0..23]` + 24 行 `AddCardList` | `List<DeckEntry>`，每张牌一行，顺序无关 |
| 洗牌 | 有偏的交换 | Fisher-Yates |
| 空牌堆 | `Update` 无条件重建 | 先洗回弃牌堆；两堆都空时返回 `false`，可选重建 |
| 抽牌/出堆 | `InstantiateCard` 与 `RemoveAt` 分离 | `TryDraw` 一次完成 |
| 完成通知 | `isGetCard = true` | `CardDealt` 事件 + `Deal` 回调 |
| 发牌节奏 | 4 张同帧重叠 | `dealStagger` 错峰 |
| 敌人牌组件 | `Destroy` | `enabled = false`（可池化） |
| 动画生命周期 | 无保护 | `SetLink(card)` |
| 弃牌 | 直接销毁 | `Discard` 记入弃牌堆 |
| 空引用 | 运行时炸 | `Awake` 校验 + `TryDraw` 返回 false |

编译验证：把上面这段代码连同 `Assets/Scripts/EnumType.cs`、`CardButton.cs`、`General.cs`、`Mainmanager.cs`、`playercontroller.cs`、`canchoosecnt.cs`、`musicmanager.cs`、`UI/CardUIDisPlay.cs` 一起，用 Unity 2022.3 的 netstandard2.1 + UnityEngine 模块 + DOTween 做离线编译，**0 error**；4 条 `CS0649`（`playerHand`/`enemyHand`/`deckAnchor`/`cardBack` 从未赋值）是 Inspector 赋值字段的正常警告，Unity 编辑器里不会影响运行。

`CardButton` 和 `CardUIDisPlay` 这两个**组件**可以不出现在 prefab 上：`GetComponent` 返回 null，代码会跳过，不会报错。但这两个脚本类型本身需要在工程里（当前 `Assets` 已有），否则编译不过。

行为差异：旧版敌人牌上的 `CardButton`/`CardUIDisPlay`/`Toggle` 是 `Destroy` 掉的，`GetComponent` 返回 null；新版是 `enabled = false`，`GetComponent` 仍返回一个禁用组件。如果以后加"敌人牌不能点"的判断，请用 `enabled` / `interactable`，不要用 `GetComponent != null`，否则会得到相反的结果。

`Deal` 对同一阵营做了并发保护：上一次 `Deal` 没结束时再次调用会返回 `null`，不会排队。调用方如果依赖 `onComplete` 推进状态机，先判断返回值，避免"摸牌阶段卡住"。

还有一个没有在代码里彻底解决的问题：落位仍是"飞到 `hand.position` → `SetParent` → 布局组重排"。如果 `GridLayoutGroup` 在同一帧立即重排，可能看到 1 帧回跳。要彻底消除，需要在起飞前算出目标槽位的世界坐标（先临时挂到手牌区、`LayoutRebuilder.ForceRebuildLayoutImmediate`，再取位置），或者让布局组在落位后再启用。这属于表现层优化，不影响牌堆正确性；第 7.2 节第 12 条有同样的记录。

#### 新工程接入示例

在 `Mainmanager` 里挂一个引用：

```csharp
public class Mainmanager : MonoBehaviour
{
    // ... 现有字段 ...
    public CardController cardController;
}
```

`CardDealt` 每张牌都会触发。按"一次发几张"分两种接法，不要混用：

**接法 A：单张发牌（例如【无中生有】），逐张刷新**

```csharp
private void Start()
{
    // ... 现有初始化 ...

    if (Mainmanager.manager != null && Mainmanager.manager.cardController != null)
    {
        Mainmanager.manager.cardController.CardDealt += OnCardDealt;
    }
}

private void OnDestroy()
{
    if (Mainmanager.manager != null && Mainmanager.manager.cardController != null)
    {
        Mainmanager.manager.cardController.CardDealt -= OnCardDealt;
    }
}

private void OnCardDealt(PlayerAndEnemy side, GameObject card)
{
    if (side == PlayerAndEnemy.Player)
    {
        playerGeneral.updatecardlist();   // General 里已有的刷新方法
    }
}
```

**接法 B：批量发牌（摸牌阶段），在 `Deal` 完成时只刷一次**

```csharp
public virtual void MopaiEnter()
{
    StartCoroutine(MopaiRoutine());
}

private IEnumerator MopaiRoutine()
{
    yield return Mainmanager.manager.cardController.Deal(
        PlayerAndEnemy.Player,
        2,
        () =>
        {
            playerGeneral.updatecardlist();
            ChangePeriod(Period.ChuPai);
        });
}
```

接法 B 里**不要**再订阅 `CardDealt` 做逐张刷新，否则 2 张牌会刷 2 次、5 张牌会刷 5 次；`CardDealt` 可以留给音效、飘字这类"每张牌都要表现"的逻辑。这样既不需要 `isGetCard`，也不需要每帧 `Update` 里轮询。

### 8.4 旧场景兼容：字段/引用迁移

如果旧场景还要继续用，注意 Unity 的序列化规则：

- `[FormerlySerializedAs]` 只在**字段类型不变**时可靠。把 `GameObject playerTrs` 改成 `Transform playerHand` 属于类型变化，Unity 不保证自动迁移，引用可能丢失。
- 把 `List<GameObject> cardGo` 改成 `List<DeckEntry>` 更是**元素类型变化**，旧数据一定不会自动转换；必须在 Inspector 里重新填 24 条。
- 如果不想重填 24 个 prefab：保留 `List<GameObject> cardGo` 原字段（类型不变，引用不丢），另加一张"按名字配数量"的表；`BuildDeck` 用名字查 prefab。这样只新增 24 条数量配置，不碰 prefab 列表：

```csharp
[Serializable]
public struct CardCount
{
    public string cardId;      // 必须等于 prefab.name
    [Min(0)] public int count;
}

[SerializeField] private List<GameObject> cardGo = new List<GameObject>();
[SerializeField] private List<CardCount> cardCounts = new List<CardCount>();

private GameObject FindPrefab(string cardId)
{
    for (int i = 0; i < cardGo.Count; i++)
    {
        if (cardGo[i] != null && cardGo[i].name == cardId) return cardGo[i];
    }
    return null;
}
```

- 最稳妥的做法：
  1. 先截图/抄下旧 `cardGo` 的 24 个 prefab 顺序和名称；
  2. 替换脚本；
  3. 重新拖 `playerHand`/`enemyHand`/`deckAnchor`/`cardBack`；
  4. 按 6 节的表重新填 `deckEntries`（prefab + 数量），顺序随意；
  5. 在 `GameController` 里订阅 `CardDealt`：

```csharp
private void OnEnable()
{
    if (cardController != null) cardController.CardDealt += OnCardDealt;
}

private void OnDisable()
{
    if (cardController != null) cardController.CardDealt -= OnCardDealt;
}

private void OnCardDealt(PlayerAndEnemy side, GameObject card)
{
    isGetCard = true;   // 兼容旧版 GameController.Update 的轮询
}
```

这个补丁只是恢复旧行为。要继续降低刷新次数，把 `GameController.PlayerSendCard`/`EnemySendCard` 的 `for` 循环换成 `cardController.Deal(side, n, () => isGetCard = true)`，不要逐张置位。

- 把 `GeneralThiaData.DestroyCard` 改成回收：

```csharp
public void DestroyCard(GameObject gameObject)
{
    thisCard.Remove(gameObject);

    if (GameController.Instance != null && GameController.Instance.cardController != null)
    {
        GameController.Instance.cardController.Discard(gameObject);
    }
    else
    {
        Destroy(gameObject);
    }
}
```

`DestroyCard` 只在 `OutCardMoveTarGetPos` 的 `OnComplete` 里被调用（`GeneralThiaData.cs:256`），也就是"牌飞到展示区/弃牌区之后"，所以把这里改成 `Discard` 是安全的；被敌人抽走/顺走的牌走的是 `EnemyCardMovePlayerCard`，不会误入弃牌堆。

- 新工程的 `General.clearchild` 也要改，否则展示区里的牌还是被直接销毁：

```csharp
public void clearchild()
{
    Transform t = displayarea.transform;
    for (int i = t.childCount - 1; i >= 0; i--)
    {
        GameObject card = t.GetChild(i).gameObject;
        if (Mainmanager.manager != null && Mainmanager.manager.cardController != null)
        {
            Mainmanager.manager.cardController.Discard(card);
        }
        else
        {
            Destroy(card);
        }
    }
}
```

### 8.5 方案 C：数据化牌堆（建议在加新牌前做）

当牌种超过 30、或需要多套牌堆（标准/军争/自定义）时，把 prefab 列表换成 `ScriptableObject`：

```csharp
public enum CardCategory { Basic, Trick, Equip }

[CreateAssetMenu(menuName = "Cards/Card Data")]
public sealed class CardData : ScriptableObject
{
    public string id;                 // "Sha"、"Shan"……与 prefab 名、音频名一致
    public string displayName;        // "杀"
    public CardCategory category;     // 基本牌/锦囊/装备
    public Sprite face;
    public AudioClip voice;
    [TextArea] public string rule;
}
```

```csharp
[CreateAssetMenu(menuName = "Cards/Deck Definition")]
public sealed class DeckDefinition : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public CardData card;
        [Min(0)] public int count;
    }

    public List<Entry> entries = new List<Entry>();
}
```

牌堆模型独立成纯 C# 类，不依赖 `MonoBehaviour`：

```csharp
public sealed class CardDeck
{
    private readonly List<CardData> draw = new List<CardData>();
    private readonly List<CardData> discard = new List<CardData>();

    public event Action Reshuffled;
    public int DrawCount => draw.Count;
    public int DiscardCount => discard.Count;

    public void Reset(DeckDefinition definition)
    {
        draw.Clear();
        discard.Clear();

        if (definition == null) return;

        foreach (DeckDefinition.Entry entry in definition.entries)
        {
            if (entry.card == null || entry.count <= 0) continue;
            for (int i = 0; i < entry.count; i++) draw.Add(entry.card);
        }
        Shuffle(draw);
    }

    public bool TryDraw(out CardData card)
    {
        if (draw.Count == 0 && discard.Count > 0)
        {
            draw.AddRange(discard);
            discard.Clear();
            Shuffle(draw);
            Reshuffled?.Invoke();
        }

        if (draw.Count == 0) { card = null; return false; }

        int last = draw.Count - 1;
        card = draw[last];
        draw.RemoveAt(last);
        return true;
    }

    public void Discard(CardData card)
    {
        if (card != null) discard.Add(card);
    }

    private static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }
}
```

视图层用一个 `CardView` 统一管理牌面/牌背/交互，不再 `Destroy` 组件：

```csharp
[DisallowMultipleComponent]
public sealed class CardView : MonoBehaviour
{
    [SerializeField] private Image image;
    [SerializeField] private Toggle toggle;
    [SerializeField] private CardButton button;
    [SerializeField] private CardUIDisPlay tooltip;

    public CardData Data { get; private set; }

    public void Bind(CardData data, bool faceUp, Sprite backSprite)
    {
        Data = data;
        gameObject.name = data.id;

        if (image != null)
        {
            image.sprite = faceUp ? data.face : backSprite;
            image.raycastTarget = faceUp;
        }
        if (toggle != null) { toggle.isOn = false; toggle.enabled = faceUp; toggle.interactable = faceUp; }
        if (button != null) button.enabled = faceUp;
        if (tooltip != null) tooltip.enabled = faceUp;
    }
}
```

这样 `CardController` 只负责 `CardDeck` + 实例化/回收 `CardView`，牌效系统拿 `CardData` 而不是 `GameObject.name`，新增牌只需要加一条 `DeckDefinition.Entry`。

> 注意：方案 C 会改动 `GeneralThiaData`/`General` 里所有用 `name` 比较的地方。建议先只把"牌堆"数据化，保留 `name` 兼容层；等牌效系统也迁移到 `CardData` 后再删名字比较。

### 8.6 与现有脚本的映射

| 旧版（Docx/Scripts） | 新工程（Assets/Scripts） | 说明 |
| --- | --- | --- |
| `GameController.cardController` | `Mainmanager.cardController` | 新增字段，集中持有 |
| `CardController.playerTrs` | `Mainmanager.playercardlist` / `General.cardlistcontrol` | 玩家手牌根节点 |
| `CardController.enemyTrs` | 敌人手牌根节点（需要新建） | 新工程目前只有玩家手牌 |
| `CardController.targetTrs` | `deckAnchor` | 发牌起点 |
| `CardController.back` | `cardBack` | 牌背 Sprite 来源 |
| `CardController.cardGo` | `deckEntries` 或 `General.allcardlist` | 牌种 prefab 表 |
| `GameController.isGetCard` | `CardDealt` 事件 / `Deal` 回调 | 不再轮询 |
| `GeneralThiaData.ThisCard` | `General.updatecardlist()` | 新方法只扫描一层子物体 |
| `GeneralThiaData.OutCardMoveTarGetPos` | `General.usecard()` + `CardController.Discard` | 出牌后回收 |
| `GameController.PlayerSendCard` | `CardController.Deal(PlayerAndEnemy.Player, n, cb)` | 批量发牌 |
| `ChuPaiState` | `Period` | 状态机枚举已替换 |
| `GeneralThiaData.thisCard` | `General.cardlist` | 手牌列表 |

### 8.7 分步实施

| 步骤 | 内容 | 验证 |
| ---: | --- | --- |
| 0 | 备份旧 `CardController.cs` 和旧场景（工程无 git，手工留底） | 备份文件存在 |
| 1 | 用 8.3 的代码替换 `Assets/Scripts/CardController.cs` | Unity 编译 0 error |
| 2 | 在场景里挂 `CardController`，拖 3 个 `Transform` + `cardBack` | Inspector 无丢失引用 |
| 3 | 按 6 节表填 `deckEntries`（24 条） | `DrawPileCount == 99` |
| 4 | 订阅 `CardDealt`，接上 `General.updatecardlist()` | 发牌后 `cardlist` 数量正确 |
| 5 | 把 `General.usecard`/`clearchild` 改成 `Discard` | 出牌后 `DiscardPileCount` 增加 |
| 6 | 用 `Deal` 替换 `PlayerSendCard`/`EnemySendCard` 的循环 | 4 张牌错峰落位 |
| 7 | 抽空牌堆，验证洗回 | 弃牌堆清空、抽牌堆恢复、日志有 `DeckReshuffled` |
| 8 | 可选：对象池 / `CardData` 数据化 | Profiler GC 下降、加牌只改配置 |

### 8.8 验证清单

| # | 步骤 | 预期 |
| ---: | --- | --- |
| 1 | 开局发 4 张 | 4 张牌依次落位（间隔约 0.06s），不重叠飞行 |
| 2 | 连续发 8 张 | 手牌区布局正确，`DrawPileCount` 从 99 减到 91 |
| 3 | 敌人发 4 张 | 牌面朝下，鼠标悬停无提示，点击无反应 |
| 4 | 玩家打出一张牌 | `DiscardPileCount` +1，手牌列表少一张 |
| 5 | 抽牌堆抽空 | 自动洗回弃牌堆；日志/事件 `DeckReshuffled` 只触发一次 |
| 6 | 两堆都空且 `rebuildWhenExhausted = false` | `SendCard` 返回 false，控制台一条 Error，不凭空多牌 |
| 7 | 发牌动画中途销毁目标牌 | 无 `MissingReferenceException`，`Deal` 超时后仍回调 |
| 8 | `Time.timeScale = 0` 时发牌 | 注意：`WaitForSeconds` 会暂停；如需暂停发牌，改用 `WaitForSecondsRealtime` |
| 9 | Inspector 里打乱 `deckEntries` 顺序 | 牌堆构成不变（顺序无关） |
| 10 | 新增一张牌 | 只加一条 `DeckEntry`，不改代码 |

### 8.9 收益对照

| 指标 | 旧版 | 新版 |
| --- | --- | --- |
| 牌堆耗尽 | 自动重建整副 → 重复牌 | 弃牌堆洗回；两堆都空则显式失败 |
| 牌型配置 | 下标即牌型，顺序敏感 | 每张牌独立条目，顺序无关 |
| 洗牌 | 有偏 | Fisher-Yates 均匀 |
| 发牌完成 | 全局 bool 轮询，每批牌全量重建手牌（且被别处每帧置位） | `CardDealt` / `Deal` 回调，按需刷新 |
| 敌人牌 | 每张 `Destroy` 3 个组件 | 禁用组件，可池化 |
| 空引用 | 运行时炸 | 启动校验 + `TryDraw` 返回 false |
| 动画 | 4 张重叠、无生命周期保护 | 错峰 + `SetLink` + 超时兜底 |
| 扩展新牌 | 改 24 行 + Inspector 对齐 | 加一条 `DeckEntry` |
| 代码行数 | 147 | 约 240（含注释） |

---

## 9. 附录

### 9.1 方法索引

| 方法 | 行号 | 作用 |
| --- | ---: | --- |
| `Awake` | 16–18 | 构建牌堆 |
| `Update` | 21–26 | 牌堆空时重建（问题点） |
| `SendCard` | 29–47 | 发一张牌 |
| `OutCardMovePos` | 54–61 | 飞行动画 + 落位 + 通知 |
| `InstantiateCard` | 67–74 | 克隆牌堆顶的 prefab |
| `CreateCardGoList` | 76–110 | 填 99 张牌 + 洗牌 |
| `AddCardList` | 117–125 | 按数量追加同一种牌 |
| `CaedList` 构造函数 | 142–146 | 保存名字和 prefab |

### 9.2 关联文件

| 文件 | 与 `CardController` 的关系 |
| --- | --- |
| `GameController.cs` | 唯一调用方；消费 `isGetCard` |
| `GeneralThiaData.cs` | 手牌列表、出牌/弃牌、牌效结算；`DestroyCard` 是弃牌回收点 |
| `CardUIDisPlay.cs` | 依赖 `gameObject.name` 查规则文案；敌人牌上被销毁 |
| `CardButton.cs` | 玩家牌的选中/出牌组件；敌人牌上被销毁 |
| `EnumType.cs` | `PlayerAndEnemy` 枚举 |
| `SetGrid.cs` / `adjustdis.cs` | 手牌区布局，决定落位后的间距 |

### 9.3 一句话总结

`CardController` 的代码量不大，但它同时承担了"牌堆规则、UI 实例化、动画、全局回合通知"四件事。**先把它拆成"牌堆模型 + 发牌视图"两半，再谈对象池和数据化**；否则每加一张牌、每改一次发牌节奏，都会碰到同一堆隐式契约。
