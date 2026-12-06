# GameController 源码详解与重建方案（无计时条版）

> 分析对象：`Docx/Scripts/GameController.cs`（313 行，旧版回合引擎）
> 当前工程：`Assets/Scripts/Controller/GameController.cs`（18 行空壳）
> 关联脚本：`playercontroller.cs`、`Enemycontroller.cs`、`Docx/Scripts/Player/PlayerController.cs`、`Docx/Scripts/Enemy/EnemyAI.cs`、`CardController.cs`
> 版本：v1.0 ｜ 日期：2026-10-21 ｜ 环境：Unity 2022.3.62f2c1 / C# 9 / uGUI / DOTween
> 说明：本文只做源码分析、重建方案与落地步骤，不修改 `Assets` 下任何脚本。

---

## 0. 结论先行

1. 旧版 `GameController` 不是单纯的“游戏总控”，而是 **回合引擎 + 计时器 + 时间条 UI + 发牌触发器 + 手牌刷新开关 + 玩家按钮入口** 的混合体。313 行里有 120 行是 `PlayerAndEnemyDataSwitch`，它实际上就是整个回合状态机。
2. 旧版的“时间条”不是装饰：`playerTimer` 控制玩家回合何时结束，`playerNeedTimer` 控制响应窗口何时自动取消，`enemyTimer` 既显示在敌人时间条上，又被当作“当前是谁的回合”的标记；敌人真正的行动节奏还藏在 `EnemyAI.outCardTimer` 里。**时间条就是状态机的时钟**，所以移除时间条不能只删 UI，必须改成显式推进。
3. 重建方向：`GameController` 只保留 **对局生命周期、回合顺序、初始发牌、胜负判断、响应请求路由**；各阶段的内部逻辑交给 `playercontroller` 和 `Enemycontroller`；牌堆/发牌继续由 `CardController` 负责。
4. 无计时条后的行为要明确：玩家回合只在点击“结束出牌”时结束；响应窗口只用“确认/取消”结束；敌人行动由 AI 协程/决策驱动，不再有 20 秒/10 秒/2 秒倒计时。**不再有自动超时**。
5. 当前工程还不能直接跑回合循环：`GameController` 是空壳且没有挂到场景；`Enemycontroller` 没有挂到敌人身上；敌人对象没有 `General`；`Mainmanager` 没有 `enemyGeneral`/`enemycontroller` 引用；`Enemycontroller.MopaiEnter` 还把牌发给了玩家。这些是落地前必须先补的。
6. 本文第 7 节给出一份可直接落地的 `GameController`，第 8 节给出 `playercontroller`/`Enemycontroller` 的改造契约，第 9 节给出场景接线和分步迁移，第 10 节给出验证清单。

一句话总结：

> 旧版把“时间”当成了回合状态本身；新版要把时间拿掉，把“回合结束/响应结束”变成明确的按钮和事件，让 `GameController` 只负责换人，让两个 `*controller` 负责自己回合内的事。

---

## 1. 两份 GameController 与当前工程现状

### 1.1 文件对照

| 路径 | 行数 | 状态 | 是否参与编译 |
| --- | ---: | --- | --- |
| `Docx/Scripts/GameController.cs` | 313 | 旧版完整回合引擎 | 否，`Docx` 在 `Assets` 之外 |
| `Assets/Scripts/Controller/GameController.cs` | 18 | **空壳**，只有空的 `Start`/`Update` | 是 |
| `Docx/Scripts/Player/PlayerController.cs` | 348 | 旧版玩家动作/响应/UI 逻辑 | 否 |
| `Docx/Scripts/Enemy/EnemyAI.cs` | 588 | 旧版敌人出牌/响应/牌效逻辑 | 否 |
| `Assets/Scripts/Controller/playercontroller.cs` | 177 | 新版玩家阶段状态机（空框架） | 是 |
| `Assets/Scripts/Controller/Enemycontroller.cs` | 173 | 新版敌人阶段状态机（从玩家版复制） | 是 |

### 1.2 场景现状（重建前必须知道）

在 `Assets/Scenes/SampleScene.unity` 里检索脚本 GUID：

- `GameController` 的 GUID `ffb4d73a...` **没有出现在场景里**，当前没有任何对象挂它。
- `Enemycontroller` 的 GUID `b9a9c994...` **没有出现在场景里**，敌人对象上没有这个组件。
- `playercontroller` 挂在 `player` 对象上；它的 `currentPeriod` 序列化值是 `6`，即 `Period.HuiHeWai`。
- `enemy` 对象只有 `RectTransform`，**没有 `General`，也没有 `Enemycontroller`**。
- `ChuPai` 面板下的 `Confirm`/`Cancel` 按钮目前 `onClick` 都是空的；`End` 按钮绑定的是 `playercontroller.chupaitoqipai`。
- `Mainmanager` 只有 `player`、`enemy`、`playercardlist`、`enemycardlist`、`plcontrol`、`playerGeneral`、`plcanchoosecnt`；没有 `enemyGeneral`、`enemycontroller`、`gameController`。

这意味着：**即使现在把 GameController 写成完整逻辑，也会因为没挂组件、没引用、敌人没 General 而跑不起来**。第 9 节会给出接线表。

### 1.3 新版两个控制器的现状

`playercontroller` 已经有一套 `Period` 状态机和 `ChangePeriod`，但只是空框架：

- `Start` 里先调用 `ZhunBeiEnter()`，再给 `playerGeneral`/`playercardlist` 赋值（`playercontroller.cs:26–28`）。如果 `ZhunBeiEnter` 后续用到这两个字段，会拿到 null。
- `ZhunBeiUpdate` 每帧调用 `ZhunBeiEnd`，`ZhunBeiEnd` 每帧 `Invoke("ZhunBeiToPanding", 0.5f)`（`playercontroller.cs:50–57`），会排出大量重复的定时调用。
- `MopaiEnter` 已经会 `SendPlayerCard(2)` 并 1 秒后进入 `ChuPai`（`playercontroller.cs:77–81`）。
- `QiPaiUpdate` 在手牌数 ≤ HP 时直接进入 `End`（`playercontroller.cs:118–123`），但没有“弃牌确认”这一步；`canchoosecnt` 允许选牌，玩家选完却没有入口确认。
- `EndEnter` 是空的（`playercontroller.cs:130–133`），所以 `End` 阶段不会通知任何人“这一回合结束了”，回合循环走不下去。

`Enemycontroller` 是从玩家版复制来的：

- 顶部注释还写着“玩家回合状态机”（`Enemycontroller.cs:5–10`）。
- `MopaiEnter` 调用的是 `SendPlayerCard(2)`，把敌人的摸牌发给了玩家（`Enemycontroller.cs:75`）——这是当前最直接的 bug。
- `enemyGeneral` 从未赋值，`QiPaiUpdate` 里的 `enemyGeneral.HPnow` 会空引用（`Enemycontroller.cs:116`）。
- `ChuPai`/`End` 都是空的，没有敌人 AI，也没有回合结束通知。
- 场景里没有挂这个组件。

所以，“重建 GameController”实际上要同时做三件事：**写薄 GameController、把两个控制器补成能自洽推进的阶段机、把场景引用接上**。

---

## 2. 旧版 GameController 到底做了什么

### 2.1 八个职责

| # | 职责 | 典型代码 | 应该归属 |
| ---: | --- | --- | --- |
| 1 | 单例与引用查找 | `Awake`、`Start` 的 `FindGameObjectWithTag` | GameController（改用 Inspector 引用） |
| 2 | 初始发牌 | `Start` 里 `PlayerSendCard(4)` / `EnemySendCard(4)` | GameController 调用 CardController |
| 3 | 回合所有权/时间条 | `playerTimer`、`enemyTimer`、两个 `Slider` | **删除**，改成显式 `CurrentTurn` |
| 4 | 阶段状态机 | `PlayerAndEnemyDataSwitch` 里的两个 `switch` | 下放到 playercontroller/Enemycontroller |
| 5 | 响应窗口 | `NeedOutPai` + `playerNeedTimer` | 下放到玩家/敌人控制器，改成无计时条的响应流程 |
| 6 | 手牌刷新 | `isGetCard` + 两边 `ThisCard` | CardController 完成回调，或各控制器自己刷新 |
| 7 | 玩家按钮入口 | `PlayerOutCard`、`PlayerOutOff`、`PlayerEndOutCard` | playercontroller |
| 8 | 每回合重置 | `InitPlayeAndEnemy` | 各控制器的 `BeginTurn`/`ResetTurnState` |
| — | 胜负判断 | **没有** | GameController 新增 `CheckGameOver` |

### 2.2 依赖关系

```
GameController
  ├─ PlayerController (thisData: GeneralThiaData)
  │    ├─ 手牌/UI/响应/出牌按钮
  │    └─ chuPaiState
  ├─ EnemyAI (thisData: GeneralThiaData)
  │    ├─ outCardTimer（敌人自己的 2 秒行动节奏）
  │    └─ chuPaiState
  ├─ CardController（发牌）
  ├─ playerSlider / enemySlider（时间条）
  └─ playerBtn（结束出牌按钮）
```

`GameController` 不直接做牌效，但它通过 `playerController.thisData` / `enemyAI.thisData` 直接读写两边的状态、HP、手牌，导致它事实上知道两边的一切。

### 2.3 旧版一次完整回合的时序

```
Start
  ├─ player.chuPaiState = MayChuPai
  ├─ isGetCard = true
  ├─ PlayerSendCard(4) / EnemySendCard(4)
  ├─ isPlayerSendCard = true
  └─ playerTimer = 20

第一帧 Update
  └─ 玩家 MayChuPai 分支看到 isPlayerSendCard
       └─ PlayerSendCard(2)  ← 玩家实际开局 6 张，不是 4 张

玩家 MayChuPai（时间条 20 秒，出牌会重置回 20）
  ├─ 玩家点“出牌” → PlayerOutCard → OutCrad，playerTimer = 20
  ├─ 玩家点“结束出牌” → playerTimer = 0 → QiPai
  └─ 时间条归零
       ├─ 手牌 > HP → QiPai
       └─ 手牌 ≤ HP → 玩家 Wait / 敌人 MayChuPai，enemyTimer = 20

玩家 QiPai
  └─ 手牌 ≤ HP → 玩家 Wait / 敌人 MayChuPai，enemyTimer = 20

敌人 MayChuPai
  ├─ isEnemySendCard → EnemySendCard(2)
  ├─ enemyTimer 递减（但 GameController 从不检查它归零）
  └─ EnemyAI 用自己的 outCardTimer=2 秒决定出牌/结束
       └─ 没牌可出 → enemy QiPai，enemyTimer = 0

敌人 QiPai
  └─ 每帧弃掉最后一张，直到手牌 ≤ HP
       └─ 玩家 MayChuPai，playerTimer = 20，isPlayerSendCard = true

响应窗口（NeedOutPai）
  └─ 玩家响应敌人打出的牌，playerNeedTimer = 10
       ├─ 10 秒到 → 自动取消/恢复
       └─ 玩家出牌/取消 → 根据 enemyTimer 决定恢复玩家回合还是继续等敌人
```

### 2.4 时间条到底在控制什么

| 字段 | 初始值/重置点 | 递减位置 | 作用 |
| --- | --- | --- | --- |
| `playerTimer` | `Start`、每次出牌、响应恢复、玩家回合开始 | 玩家 `MayChuPai` | 玩家回合倒计时；**出牌会重置回 20**，所以它不是“回合总时长”，而是“距离下次自动结束的秒数” |
| `playerNeedTimer` | 旧版 `PlayerController.SetChuPaiZhuangTai` 设为 10 | 玩家 `NeedOutPai` | 玩家响应窗口倒计时，归零自动取消 |
| `enemyTimer` | 敌人回合开始设为 20 | 敌人 `MayChuPai` | 只用于 `enemySlider.value`；**GameController 从不检查它归零**；`NeedOutPai` 分支还用 `enemyTimer <= 0` 判断“现在是玩家回合还是敌人回合” |
| `EnemyAI.outCardTimer` | 2 秒 | `EnemyAI.Update` | 敌人真正的出牌节奏，完全不在 GameController 里 |

结论：

- 玩家回合有超时，敌人回合没有超时（敌人由 `outCardTimer` 驱动）。
- 玩家响应有 10 秒超时，敌人响应没有。
- `enemyTimer` 是一个“显示 + 回合标记”的混合字段，既不是真计时器，也不是明确状态。
- `playerTimer` 每次出牌重置，导致玩家可以靠不断出牌把回合无限延长；这不是一个干净的“回合限时”。

### 2.5 `NeedOutPai` 的 `enemyTimer <= 0` 判定

旧版在玩家响应结束时反复出现：

```csharp
if (enemyTimer <= 0)
{
    // 恢复玩家 MayChuPai
}
else
{
    // 玩家 Wait，继续等敌人
}
```

它的隐含语义是：

- `enemyTimer > 0`：当前是敌人回合，玩家只是“回合外响应”，响应完应回到 Wait。
- `enemyTimer <= 0`：当前是玩家回合，响应完恢复玩家出牌。

但 `enemyTimer` 同时还是敌人时间条的显示值，且只在敌人 `MayChuPai` 递减；用它的正负来判断回合归属，既隐晦又容易被其他地方改坏。**这是旧版最典型的“状态没有显式建模”问题。**

---

## 3. 旧版代码逐段解释

### 3.1 字段（7–18 行）

| 行 | 字段 | 作用 |
| ---: | --- | --- |
| 7–9 | `playerController`、`enemyAI`、`cardController` | 三个外部引用 |
| 10 | `playerNeedTimer` | 玩家响应倒计时 |
| 11 | `playerTimer` | 玩家回合/出牌倒计时 |
| 12 | `enemyTimer` | 敌人时间条显示 + 回合标记 |
| 13–14 | `playerSlider`、`enemySlider` | 两条时间条 |
| 15 | `playerBtn` | 玩家“结束出牌/操作”按钮 |
| 16 | `isGetCard` | 手牌刷新脏标记 |
| 17–18 | `isPlayerSendCard`、`isEnemySendCard` | 摸牌阶段只发一次 2 张的标记 |

### 3.2 `Awake`（29–35 行）

```csharp
void Awake()
{
    if (instance == null) instance = this;
}
```

标准单例，但没有 `OnDestroy` 置空，也没有处理重复实例。新工程有 `Mainmanager.manager`，`GameController` 可以继续用单例，也可以由 `Mainmanager` 持有；建议保留单例方便外部查询。

### 3.3 `Start`（38–47 行）

```csharp
playerController = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>();
enemyAI = GameObject.FindGameObjectWithTag("Enemy").GetComponent<EnemyAI>();
playerController.thisData.chuPaiState = ChuPaiState.MayChuPai;
isGetCard = true;
PlayerSendCard(4);
EnemySendCard(4);
isPlayerSendCard = true;
playerTimer = 20;
```

它做了四件事：

1. 用 Tag 查两边控制器。
2. 把玩家状态设为 `MayChuPai`。
3. 双方各发 4 张。
4. 设置“玩家回合开始”，计时 20 秒。

这里有两个隐含行为：

- `isPlayerSendCard = true` 会让第一帧 `Update` 的玩家 `MayChuPai` 分支再发 2 张，所以**玩家开局实际是 6 张**，敌人是 4 张（等敌人回合再摸 2 张）。
- 敌人状态没有显式初始化，默认 `ChuPaiState.Wait`（枚举 0）；靠后面的 `switch` 自然兜住。

### 3.4 `Update`（50–59 行）

```csharp
PlayerAndEnemyDataSwitch();

if (isGetCard)
{
    enemyAI.thisData.ThisCard(enemyAI.thisData.playerAndEnemy);
    playerController.thisData.ThisCard(playerController.thisData.playerAndEnemy);
    isGetCard = false;
}
```

`Update` 每帧做两件事：

- 跑一遍完整的回合状态机。
- 如果有“新牌到了”的脏标记，就清空并重建两边手牌列表。

`ThisCard` 会 `RemoveRange` 后递归 `FindChild` 手牌根节点，所以每次新牌落位都要全量扫描；旧版在很多地方把 `isGetCard` 置 true，实际刷新频率比“发牌完成”高得多。

### 3.5 玩家 switch（63–140 行）

| 状态 | 每帧动作 | 转移条件 | 下一步 |
| --- | --- | --- | --- |
| `Wait` | 只更新时间条 | 无 | 等敌人/响应逻辑改状态 |
| `MayChuPai` | 时间条赋值；`isPlayerSendCard` 时摸 2；`playerTimer -= dt`；显示 `playerBtn` | `playerTimer <= 0` 且手牌 > HP | `QiPai` |
| | | `playerTimer <= 0` 且手牌 ≤ HP | 玩家 `Wait`，敌人 `MayChuPai`，`enemyTimer = 20` |
| `NeedOutPai` | 时间条赋值；`playerNeedTimer -= dt`；显示按钮 | `playerNeedTimer <= 0` 且 `enemyTimer <= 0` | 玩家 `MayChuPai`，`playerTimer = 20` |
| | | `playerNeedTimer <= 0` 且 `enemyTimer > 0` | 玩家 `Wait` |
| `QiPai` | 时间条赋值 | 手牌 ≤ HP | 玩家 `Wait`，敌人 `MayChuPai`，`enemyTimer = 20` |
| | | 手牌 > HP | 什么都不做，等玩家弃牌 |

注意 `QiPai` 分支里没有 `InitPlayeAndEnemy()`；而 `MayChuPai` 的超时分支调用了 `InitPlayeAndEnemy()`。同样是“结束玩家回合”，两条路的重置行为不一致。

### 3.6 敌人 switch（141–179 行）

| 状态 | 每帧动作 | 转移条件 | 下一步 |
| --- | --- | --- | --- |
| `Wait` | 敌人时间条赋值 | 无 | 等玩家回合结束 |
| `MayChuPai` | 时间条赋值；`isEnemySendCard` 时摸 2；`enemyTimer -= dt` | **没有超时判断** | 由 `EnemyAI.outCardTimer` 决定出牌/结束 |
| `NeedOutPai` | `isGetCard = true` | 无 | 由 `EnemyAI` 结算响应 |
| `QiPai` | 手牌 > HP 时弃最后一张（每帧一张） | 手牌 ≤ HP | 敌人 `Wait`，玩家 `MayChuPai`，`playerTimer = 20`，`isPlayerSendCard = true` |

敌人 `MayChuPai` 的 `enemyTimer` 只递减、从不检查归零；真正让敌人结束出牌的是 `EnemyAI.EnemyOutCard()`：它有自己的 `outCardTimer`，没牌可出时把 `enemyTimer` 设为 0 并进入 `QiPai`。这进一步说明时间条和真实状态机是两套东西。

### 3.7 `InitPlayeAndEnemy`（182–188 行）

```csharp
playerController.thisData.currentOutCardName = "";
enemyAI.thisData.currentOutCardName = "";
playerController.thisData.outShaNum = 1;
enemyAI.thisData.outShaNum = 1;
```

只重置了四个字段。旧版 `GeneralThiaData` 里还有 `isJiu`、`isWuXie`、`isOutWuXie`、`isNeedOutCard`、`isJueDou` 等每回合/每次结算标志，并没有在这里统一重置，容易跨回合残留。

### 3.8 发牌包装（194–211 行）

```csharp
public void PlayerSendCard(int number)
{
    for (int i = 0; i < number; i++)
        cardController.SendCard(PlayerAndEnemy.Player);
}
```

只是循环调用 `CardController.SendCard`。新 `CardController` 已经提供 `SendPlayerCard(int)` / `SendEnemyCard(int)`，这两个包装可以删除。

### 3.9 玩家按钮入口（216–312 行）

#### `PlayerOutCard`（216–255 行）

同时处理三种状态：

- `MayChuPai`：出牌，`playerTimer = 20`，`OutCrad`。
- `QiPai`：弃牌，`DisCard`。
- `NeedOutPai`：打出响应牌，然后根据 `enemyTimer` 决定回到玩家回合还是 Wait。

一个方法里塞了“出牌/弃牌/响应”三种语义，且 `playerTimer = 20` 把“出牌”和“重置倒计时”绑在一起。

#### `PlayerOutOff`（259–282 行）

只在 `NeedOutPai` 生效，清响应标志，然后再次用 `enemyTimer` 判断恢复玩家回合还是继续 Wait。

#### `PlayerEndOutCard`（286–312 行）

```csharp
playerTimer = 0;
playerController.thisData.chuPaiState = ChuPaiState.QiPai;

if (playerController.thisData.chuPaiState == ChuPaiState.NeedOutPai)
{
    // 永远不会执行
}
```

这是一个明确的死代码：

- 第 289 行已经把状态设为 `QiPai`。
- 第 291 行再判断 `== NeedOutPai`，永远为 false。
- 所以“结束出牌”时如果本来在响应窗口，响应标志不会被清理；同时也没有调用 `InitPlayeAndEnemy()`。
- 另外，当前场景的 `End` 按钮绑定的是 `playercontroller.chupaitoqipai`，不是这个方法；旧方法可能已经无人调用。

### 3.10 旧版状态转移图

```
                 ┌──────────────────────────────┐
                 │ Start: 玩家 MayChuPai, 20s    │
                 └──────────────┬───────────────┘
                                │ 出牌重置 20s / 时间到
              ┌─────────────────┴─────────────────┐
              ▼                                   ▼
        手牌 > HP → QiPai                  手牌 ≤ HP → 玩家 Wait
              │                                   │
              ▼                                   ▼
        玩家弃到 ≤ HP ──────────────────▶ 敌人 MayChuPai, 20s
                                                  │
                                          EnemyAI outCardTimer
                                                  │
                                          ┌───────┴────────┐
                                          ▼                ▼
                                    敌人 QiPai        敌人出牌/响应
                                          │
                                     弃到 ≤ HP
                                          ▼
                                  玩家 MayChuPai, 20s
```

响应窗口是横切在中间的：敌人出牌时把玩家状态改成 `NeedOutPai`，玩家 10 秒内响应或超时，再根据 `enemyTimer` 回到玩家/敌人回合。

---

## 4. 旧版问题清单

### 4.1 P0：正确性问题

| # | 行号 | 问题 | 后果 |
| ---: | --- | --- | --- |
| 1 | 10–15, 66–69, 75, 98–99, 123, 144, 147, 153 | 计时器/时间条就是状态机 | 去掉时间条就不知道回合怎么结束；UI 与规则强耦合 |
| 2 | 286–312 | `PlayerEndOutCard` 先设 `QiPai` 再判断 `NeedOutPai`，死代码 | 响应标志不清理；结束出牌不重置每回合计数 |
| 3 | 77–95 vs 122–137 | 玩家两条结束路径，一条 `Init` 一条不 `Init` | `outShaNum`/`currentOutCardName` 跨回合残留，下一回合可能多出杀 |
| 4 | 105, 237, 266, 296 | 用 `enemyTimer <= 0` 判断“当前是谁的回合” | 隐式状态，任何地方改 `enemyTimer` 都可能让响应恢复错边 |
| 5 | 141–179 | 敌人 `enemyTimer` 只递减、不检查归零 | 敌人时间条是“假倒计时”，真实节奏在 `EnemyAI.outCardTimer` |
| 6 | 53–58 | `isGetCard` 全局脏标记 + 双边 `ThisCard` | 每批牌全量扫描手牌；发牌/刷新耦合 |
| 7 | 38–47, 70–74 | `isPlayerSendCard = true` 导致玩家开局 6 张 | 与“各发 4 张”的直觉不符，平衡和测试都会困惑 |
| 8 | 全文件 | 没有胜负/死亡判断 | HP ≤ 0 后游戏不会结束 |
| 9 | 216–312 | `GameController` 直接处理玩家按钮和 `thisCard.Count > currentHP` | UI、规则、回合引擎全混在一起，无法单独测试 |
| 10 | 61–180 | 同一个转移在多处重复（超时、按钮、QiPai 分支） | 容易出现双重转移、状态竞争 |

### 4.2 P1：结构/性能问题

| # | 行号 | 问题 | 影响 |
| ---: | --- | --- | --- |
| 11 | 50–59 | 每帧跑完整状态机 | 状态机不可暂停/不可测试；等待期间也在跑 |
| 12 | 222, 239, 268, 298 | 每次出牌把 `playerTimer` 重置为 20 | 回合时长取决于出牌次数，不是真正的回合限时 |
| 13 | 46, 93, 107, 135, 176 | 魔法数字 20 / 10 / 2 | 调平衡要改多处 |
| 14 | 76, 88, 100, 117, 130 | `playerBtn` 显隐不统一 | 某些状态下按钮可能残留/消失 |
| 15 | 259–282, 216–253 | 响应取消/响应出牌两套重复清理 | 标志漏清、回到错误状态 |
| 16 | 182–188 | `InitPlayeAndEnemy` 只重置 2 个字段 | `isJiu`/`isWuXie`/`isOutWuXie` 等跨回合残留 |
| 17 | 39–40 | 用 Tag 查找控制器 | 当前场景敌人是 `Untagged`，直接照搬会空引用 |
| 18 | 20–27 | 单例没有 `OnDestroy` | 场景切换后可能残留旧引用 |
| 19 | 全文件 | 没有 `GameOver`/重开流程 | 无法结束、无法重开 |
| 20 | 13–14, 66, 69, 98, 123, 144, 147 | Slider 引用没有空校验 | 新版场景没有时间条时直接空引用 |

### 4.3 P2：代码质量

| # | 行号 | 问题 | 建议 |
| ---: | --- | --- | --- |
| 21 | 61–180 | 120 行巨型方法，名字叫“数据切换” | 拆成阶段方法，下放到两个控制器 |
| 22 | 全文件 | 没有注释解释 20/10/2 的语义 | 删除计时器后自然消失 |
| 23 | 7–8 | 字段名 `playerController`/`enemyAI` 与新命名不一致 | 统一为 `player`/`enemy` |
| 24 | 7–18 | 全 public 字段 | 改 `[SerializeField] private` |
| 25 | 6 | 没有命名空间 | 后续按模块加 |
| 26 | 4 | `using UnityEngine.UI` 只给 Slider 用 | 删除时间条后可移除 |
| 27 | 182 | `InitPlayeAndEnemy` 拼写 | 改成 `ResetTurnState` |

### 4.4 当前新版代码的问题（落地前要修）

| # | 文件:行 | 问题 | 后果 |
| ---: | --- | --- | --- |
| 1 | `GameController.cs:1–18` | 空壳，没有挂到场景 | 无回合循环 |
| 2 | `Enemycontroller.cs:75` | `MopaiEnter` 调用 `SendPlayerCard(2)` | 敌人摸牌发到玩家手里 |
| 3 | `Enemycontroller.cs:116` | `enemyGeneral` 从未赋值 | 敌人弃牌阶段空引用 |
| 4 | `Enemycontroller.cs:5–10` | 注释还是“玩家回合状态机” | 维护误导 |
| 5 | `playercontroller.cs:26–28` | `Start` 先 `ZhunBeiEnter` 再赋引用 | 进入阶段时字段可能为 null |
| 6 | `playercontroller.cs:50–57` | `Update` 每帧 `Invoke` 0.5 秒 | 重复调度、重复转移 |
| 7 | `playercontroller.cs:130–133` | `EndEnter` 为空 | 回合不会结束 |
| 8 | `playercontroller.cs:118–123` | 手牌 ≤ HP 直接进 `End`，没有弃牌确认 | 玩家没有机会选择弃哪张 |
| 9 | `playercontroller.cs:1–177` / `Enemycontroller.cs:1–173` | 两套状态机几乎完全复制 | 改一处漏一处 |
| 10 | `Mainmanager.cs:7–15` | 缺 `enemyGeneral`/`enemycontroller`/`gameController` | 无法接线 |
| 11 | 场景 | `Enemycontroller` 未挂、敌人无 `General` | 敌人回合跑不起来 |
| 12 | 场景 | `Confirm`/`Cancel` 按钮无 `onClick` | 弃牌/响应无法确认 |
| 13 | `canchoosecnt.cs` | 只有 `ChuPai`/`QiPai` 两档，没有响应模式 | 响应时选不了牌 |
| 14 | `CardButton.cs`/`General.cs` | 出牌后不通知控制器 | 控制器不知道玩家出了什么牌、何时该结束 |

---

## 5. 去掉时间条后，行为会发生什么变化

### 5.1 旧/新对照

| 场景 | 旧版 | 新版 |
| --- | --- | --- |
| 玩家回合结束 | `playerTimer` 归零，自动结束 | 玩家点击“结束出牌”按钮 |
| 玩家出牌 | `playerTimer` 重置 20 | 只出牌，不重置任何倒计时 |
| 玩家响应 | `playerNeedTimer` 10 秒，超时自动取消 | 等待玩家“确认/取消”，不自动取消 |
| 敌人出牌 | `EnemyAI.outCardTimer` 2 秒一次 | 敌人 AI 协程/决策，无倒计时 UI |
| 敌人回合结束 | `EnemyAI` 无牌可出，自行结束 | `Enemycontroller.EndChuPai()` 显式结束 |
| 时间条 UI | 两个 Slider | 删除/隐藏，不再由 GameController 引用 |
| 回合归属 | `playerTimer`/`enemyTimer` 推断 | `GameController.CurrentTurn` 显式记录 |
| 手牌刷新 | `isGetCard` 轮询 | 发牌完成回调/控制器自己刷新 |

### 5.2 动画等待不是回合计时

去掉时间条，不等于去掉所有等待。新版仍然需要等待：

- 发牌动画（0.3 秒/张 + 0.1 秒间隔）。
- 敌人 AI 出一张牌后的短暂停顿。
- 牌飞到展示区/弃牌区的 0.3–0.5 秒。

这些等待应该由 **协程/完成回调** 承担，和“回合倒计时”无关。建议把等待写成：

```csharp
yield return new WaitForSeconds(0.6f); // 等发牌动画，不是回合倒计时
```

或更好：

```csharp
yield return CardController.Instance.SendPlayerCard(2); // 如果发牌函数返回 Coroutine
```

不要让 `GameController` 用 `Update` 里的秒数去推断“动画有没有结束”。

### 5.3 无计时条后的软锁风险

去掉自动超时后，任何“等玩家输入”的地方都必须有可用按钮，否则会永久卡住：

- `ChuPai`：必须有“结束出牌”。
- `QiPai`：必须有“确认弃牌”，且玩家能选够 `手牌数 - HP` 张。
- 响应：必须有“确认”和“取消”。
- 敌人 AI：必须有“无牌可出/主动结束”的兜底分支，不能无限循环。
- 回合切换：`EndTurn` 必须校验 `side == CurrentTurn`，防止重复/越权结束。

---

## 6. 重建后的职责边界

### 6.1 一张表看清谁做什么

| 模块 | 负责 | 不负责 |
| --- | --- | --- |
| `GameController` | 开局、初始发牌、回合顺序、当前行动方、胜负、响应请求路由、对局事件 | 时间条、每帧阶段判断、牌效、手牌列表、UI 按钮 |
| `playercontroller` | 玩家阶段推进、出牌/弃牌/响应 UI、每回合重置、回合结束通知 | 敌人行动、牌堆、全局回合顺序 |
| `Enemycontroller` | 敌人阶段推进、AI 出牌/弃牌/响应、每回合重置、回合结束通知 | 玩家 UI、牌堆、全局回合顺序 |
| `CardController` | 牌堆、洗牌、发牌动画、牌背 | 回合、牌效、手牌列表 |
| `General` | HP、距离、每回合计数、手牌/装备引用 | 回合状态机、UI |
| `Mainmanager` | 场景引用容器 | 回合逻辑 |

### 6.2 新回合时序

```
GameController.StartGame
  ├─ CardController.SendPlayerCard(4)
  ├─ CardController.SendEnemyCard(4)
  └─ 等发牌动画（0.6–0.9 秒，或 CardController 完成事件）
       └─ GameController.StartTurn(Player)
            ├─ enemy.EnterHuiHeWai()
            └─ player.BeginTurn()
                 ├─ ZhunBei
                 ├─ Panding
                 ├─ Mopai：SendPlayerCard(2)，等动画
                 ├─ ChuPai：显示 UI，玩家出牌/结束
                 ├─ QiPai：玩家弃到 HP
                 └─ End：TurnFinished → GameController.EndTurn(Player)
                      ├─ CheckGameOver
                      └─ StartTurn(Enemy)
                           ├─ player.EnterHuiHeWai()
                           └─ enemy.BeginTurn()
                                ├─ ... 同上，AI 驱动
                                └─ End → TurnFinished → StartTurn(Player)
```

整个循环里没有 `Update` 计时、没有 Slider、没有 `isGetCard` 轮询。

### 6.3 响应窗口（原 `NeedOutPai`）

原来的 `NeedOutPai` 是 `ChuPaiState` 的一个状态，并用 `playerNeedTimer` 控制超时。新版建议把它建模成**独立的响应请求**，不占用 `Period`：

```csharp
public sealed class ResponseRequest
{
    public PlayerAndEnemy Target;   // 谁需要响应
    public string CardName;         // 需要什么牌："Shan"/"Sha"/"WuXieKeJi"
    public Action<bool> OnResolved; // true=打出，false=放弃/取消
}
```

流程：

```
牌效系统发现需要响应
  └─ GameController.RequestResponse(target, cardName, onResolved)
       ├─ target == Player → player.BeginResponse(...)
       │    ├─ 显示提示，只允许选需要的牌
       │    ├─ 确认 → 打出 → onResolved(true)
       │    └─ 取消 → onResolved(false)
       └─ target == Enemy → enemy.BeginResponse(...)
            └─ AI 决定 → onResolved(true/false)
```

关键点：

- **没有计时器**，不自动取消。
- 响应期间不改变 `Period`（当前行动方仍在自己的阶段），只用一个 `ResponseState`/`bool isResponding` 标记。
- `GameController` 只负责把请求路由给正确的人，不判断“有没有闪”。
- 响应结束后，牌效系统继续结算；回合归属不变。

---

## 7. 新 GameController 设计

### 7.1 公开 API

| 成员 | 作用 |
| --- | --- |
| `Instance` | 单例，方便牌效/UI 查询 |
| `player` / `enemy` / `cards` | Inspector 引用 |
| `CurrentTurn` | 当前行动方（`Player`/`Enemy`） |
| `IsGameOver` | 对局是否结束 |
| `TurnStarted` / `TurnEnded` | 回合事件 |
| `GameOver` | 胜负事件，参数是赢家 |
| `StartGame()` | 发初始手牌并开始第一回合 |
| `StartTurn(side)` | 设置行动方并调用对应控制器的 `BeginTurn` |
| `EndTurn(side)` | 校验行动方、检查胜负、切换回合 |
| `CheckGameOver()` | HP ≤ 0 时结束对局 |
| `RequestResponse(...)` | 把响应请求路由给玩家/敌人控制器 |

### 7.2 完整代码

> 说明：这份代码依赖第 8 节给 `playercontroller`/`Enemycontroller` 增加的 `BeginTurn`、`EnterHuiHeWai`、`BeginResponse`、`TurnFinished` 和 `Self` 成员；不是直接替换就能编译的孤立文件。

```csharp
using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 对局与回合协调器：只负责“谁行动、何时换人、何时结束”。
/// 阶段内逻辑在 playercontroller / Enemycontroller 中。
/// </summary>
public class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; }

    [Header("引用")]
    [SerializeField] private playercontroller player;
    [SerializeField] private Enemycontroller enemy;
    [SerializeField] private CardController cards;

    [Header("初始手牌")]
    [SerializeField, Min(0)] private int initialHandCount = 4;

    public PlayerAndEnemy CurrentTurn { get; private set; }
    public bool IsGameOver { get; private set; }

    public event Action<PlayerAndEnemy> TurnStarted;
    public event Action<PlayerAndEnemy> TurnEnded;
    public event Action<PlayerAndEnemy> GameOver;

    private void Awake()
    {
        Instance = this;
    }

    private IEnumerator Start()
    {
        yield return null; // 等 player/enemy 的 Start 完成引用初始化
        StartGame();
    }

    public void StartGame()
    {
        if (IsGameOver) return;
        if (player == null || enemy == null || cards == null)
        {
            Debug.LogError("[GameController] player/enemy/cards 引用未赋值。", this);
            return;
        }

        // 订阅两个控制器的“回合结束”事件
        player.TurnFinished -= EndTurn;
        player.TurnFinished += EndTurn;
        enemy.TurnFinished -= EndTurn;
        enemy.TurnFinished += EndTurn;

        cards.SendPlayerCard(initialHandCount);
        cards.SendEnemyCard(initialHandCount);

        StartCoroutine(StartFirstTurn());
    }

    private IEnumerator StartFirstTurn()
    {
        // 只等发牌动画，不是回合倒计时。
        // 如果 CardController 以后提供 DealFinished 事件，这里改成等事件更好。
        float wait = 0.1f * initialHandCount + 0.5f;
        yield return new WaitForSeconds(wait);
        StartTurn(PlayerAndEnemy.Player);
    }

    public void StartTurn(PlayerAndEnemy side)
    {
        if (IsGameOver) return;

        CurrentTurn = side;
        TurnStarted?.Invoke(side);

        if (side == PlayerAndEnemy.Player)
        {
            enemy.EnterHuiHeWai();
            player.BeginTurn();
        }
        else
        {
            player.EnterHuiHeWai();
            enemy.BeginTurn();
        }
    }

    /// <summary>由 playercontroller/Enemycontroller 在 End 阶段调用。</summary>
    public void EndTurn(PlayerAndEnemy side)
    {
        if (IsGameOver) return;
        if (side != CurrentTurn) return;

        TurnEnded?.Invoke(side);
        if (CheckGameOver()) return;

        StartTurn(side == PlayerAndEnemy.Player
            ? PlayerAndEnemy.Enemy
            : PlayerAndEnemy.Player);
    }

    public bool CheckGameOver()
    {
        if (player == null || enemy == null) return false;

        if (player.Self.HPnow <= 0)
        {
            EndGame(PlayerAndEnemy.Enemy);
            return true;
        }

        if (enemy.Self.HPnow <= 0)
        {
            EndGame(PlayerAndEnemy.Player);
            return true;
        }

        return false;
    }

    private void EndGame(PlayerAndEnemy winner)
    {
        IsGameOver = true;
        player.EnterHuiHeWai();
        enemy.EnterHuiHeWai();
        GameOver?.Invoke(winner);
    }

    /// <summary>响应窗口路由：牌效系统调用，GameController 不判断具体牌效。</summary>
    public void RequestResponse(PlayerAndEnemy target, string cardName, Action<bool> onResolved)
    {
        if (target == PlayerAndEnemy.Player) player.BeginResponse(cardName, onResolved);
        else enemy.BeginResponse(cardName, onResolved);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
```

### 7.3 为什么用 `Start` 协程先等一帧

当前 `playercontroller.Start` 才给 `playerGeneral`/`playercardlist` 赋值，`Enemycontroller.Start` 才给 `enemycardlist` 赋值。Unity 不保证不同对象的 `Start` 顺序；如果 `GameController.Start` 立刻 `BeginTurn`，可能拿到 null。

`yield return null` 只等一帧，让所有 `Start` 执行完，再开始发牌/回合。这不是计时器，也不会影响手感。

### 7.4 胜负判断

旧版完全没有胜负判断。新版放在 `GameController`：

- `EndTurn` 时检查一次。
- 受到伤害/回血后，由 `General` 或牌效系统调用 `GameController.Instance.CheckGameOver()`。
- `CheckGameOver` 里先判玩家、再判敌人；双方同时 ≤ 0 时按“敌人赢”处理，具体规则可以再调。
- `EndGame` 调用双方 `EnterHuiHeWai()`，停止协程/AI，再发 `GameOver` 事件。

### 7.5 响应请求路由

`RequestResponse` 是唯一从“牌效/结算”进入“某一边需要响应”的入口：

- 目标是玩家 → `player.BeginResponse`。
- 目标是敌人 → `enemy.BeginResponse`。
- 不改变 `CurrentTurn`；响应者在 `HuiHeWai` 状态下完成响应。

这样 `GameController` 不需要知道“这张杀有没有被闪掉”，只负责把请求交给正确的人。

---

## 8. playercontroller / Enemycontroller 改造

### 8.1 契约：`ITurnActor`

GameController 只依赖这几个成员：

```csharp
using System;

public interface ITurnActor
{
    PlayerAndEnemy Side { get; }
    General Self { get; }
    void BeginTurn();
    void EnterHuiHeWai();
    void BeginResponse(string cardName, Action<bool> onResolved);
    event Action<PlayerAndEnemy> TurnFinished;
}
```

- `Side`：玩家还是敌人。
- `Self`：自己的 `General`（HP/距离/计数）。
- `BeginTurn`：进入自己的回合。
- `EnterHuiHeWai`：别人回合，停止自己的协程/AI。
- `BeginResponse`：进入响应窗口。
- `TurnFinished`：End 阶段发出，GameController 收到后换人。

`playercontroller`/`Enemycontroller` 可以实现这个接口；GameController 的字段仍用具体类型，方便 Inspector 拖引用。

### 8.2 `playercontroller` 需要补的东西

#### 8.2.1 接口成员

```csharp
public class playercontroller : MonoBehaviour, ITurnActor
{
    public PlayerAndEnemy Side => PlayerAndEnemy.Player;
    public General Self => playerGeneral;
    public event Action<PlayerAndEnemy> TurnFinished;

    public void BeginTurn()
    {
        ResetTurnState();
        ChangePeriod(Period.ZhunBei);
    }

    public void EnterHuiHeWai()
    {
        StopAllCoroutines();
        ChangePeriod(Period.HuiHeWai);
    }

    private void ResetTurnState()
    {
        playerGeneral.cnt_sha = 1;
        playerGeneral.cnt_jiu = 1;
        playerGeneral.isjiu = false;
        // 其他每回合标志按需要补
    }

    protected virtual void EndEnter()
    {
        TurnFinished?.Invoke(Side);
    }
}
```

#### 8.2.2 修掉 `Start` 的顺序和重复 `Invoke`

```csharp
void Start()
{
    playerGeneral = Mainmanager.manager.playerGeneral;
    playercardlist = Mainmanager.manager.playercardlist;

    // 不要在这里手动 ZhunBeiEnter；由 GameController.StartTurn 调 BeginTurn
}
```

`ZhunBeiUpdate` 里的每帧 `Invoke` 去掉：

```csharp
public virtual void ZhunBeiEnter()
{
    // 只调度一次，不要放在 Update 里
    Invoke(nameof(ZhunBeiToPanding), 0.5f);
}

public virtual void ZhunBeiUpdate() { }
```

`PandingEnter` 已经是“进入时 Invoke 一次”，保持不变即可；如果要彻底去掉 `Invoke`，改成协程：

```csharp
public virtual void PandingEnter()
{
    StartCoroutine(NextPeriodAfter(0.5f, Period.Mopai));
}

private IEnumerator NextPeriodAfter(float seconds, Period next)
{
    yield return new WaitForSeconds(seconds);
    ChangePeriod(next);
}
```

#### 8.2.3 出牌结束

```csharp
public void EndChuPai()
{
    ChupaiUI.SetActive(false);
    ChangePeriod(Period.QiPai);
}

// 保留旧按钮名，场景里 End 按钮已经绑定它
public void chupaitoqipai()
{
    EndChuPai();
}
```

#### 8.2.4 弃牌确认

`canchoosecnt` 在 `QiPai` 会把上限设为 `手牌数 - HP`，玩家选好后需要一个确认入口：

```csharp
public void ConfirmQiPai()
{
    DiscardSelectedCards(); // 由你实现：弃掉当前勾选的牌

    if (playercardlist.transform.childCount <= playerGeneral.HPnow)
    {
        ChangePeriod(Period.End);
    }
}
```

> 具体弃牌调用可以走 `General.usecard`/`CardController.Discard`，但不要再由 GameController 直接遍历手牌。

#### 8.2.5 响应窗口

```csharp
private Action<bool> responseCallback;

public void BeginResponse(string cardName, Action<bool> onResolved)
{
    responseCallback = onResolved;
    // 显示提示；只允许选 cardName 对应的牌；
    // 把 canchoosecnt 临时设成 1（需要 canchoosecnt 支持响应模式）
}

public void ConfirmResponse()
{
    Action<bool> cb = responseCallback;
    responseCallback = null;
    cb?.Invoke(true);
}

public void CancelResponse()
{
    Action<bool> cb = responseCallback;
    responseCallback = null;
    cb?.Invoke(false);
}
```

无计时条：不 `Invoke` 自动取消，必须等玩家点确认/取消。如果产品以后要超时，单独加一个可配置的 `ResponseTimer`，不要塞回 GameController。

### 8.3 `Enemycontroller` 需要补的东西

#### 8.3.1 修掉当前 bug

```csharp
protected virtual void MopaiEnter()
{
    // 原代码这里错写成 SendPlayerCard(2)
    CardController.Instance.SendEnemyCard(2);
    Invoke(nameof(MopaiToChuPai), 0.8f);
}
```

同时补 `enemyGeneral`：

```csharp
void Start()
{
    enemyGeneral = Mainmanager.manager.enemyGeneral;
    enemycardlist = Mainmanager.manager.enemycardlist;
}
```

`Mainmanager` 需要新增 `public General enemyGeneral;`，敌人对象上需要挂一个 `General` 组件并赋值。

#### 8.3.2 接口成员

与玩家版对称：

```csharp
public class Enemycontroller : MonoBehaviour, ITurnActor
{
    public PlayerAndEnemy Side => PlayerAndEnemy.Enemy;
    public General Self => enemyGeneral;
    public event Action<PlayerAndEnemy> TurnFinished;

    public void BeginTurn()
    {
        ResetTurnState();
        ChangePeriod(Period.ZhunBei);
    }

    public void EnterHuiHeWai()
    {
        StopAllCoroutines();
        ChangePeriod(Period.HuiHeWai);
    }

    protected virtual void EndEnter()
    {
        TurnFinished?.Invoke(Side);
    }
}
```

#### 8.3.3 敌人出牌阶段

不要再用 `outCardTimer`，改成协程：

```csharp
public virtual void ChuPaiEnter()
{
    StartCoroutine(ChuPaiRoutine());
}

private IEnumerator ChuPaiRoutine()
{
    while (TryPlayOneCard())
    {
        yield return new WaitForSeconds(0.4f); // 动画/思考停顿，不是倒计时
    }

    ChangePeriod(Period.QiPai);
}
```

`TryPlayOneCard()` 是 AI 决策的占位：

- 有可用牌 → 出牌，返回 true。
- 没有可用牌/主动结束 → 返回 false。

#### 8.3.4 敌人弃牌阶段

```csharp
public virtual void QiPaiEnter()
{
    StartCoroutine(QiPaiRoutine());
}

private IEnumerator QiPaiRoutine()
{
    while (enemycardlist.transform.childCount > enemyGeneral.HPnow)
    {
        DiscardOneCard();
        yield return new WaitForSeconds(0.2f);
    }

    ChangePeriod(Period.End);
}
```

`DiscardOneCard()` 负责选一张最不值钱的牌弃掉；不要每帧弃一张，也不要由 GameController 遍历敌人手牌。

#### 8.3.5 敌人响应

```csharp
public void BeginResponse(string cardName, Action<bool> onResolved)
{
    // AI 判断：有对应牌就出，没有就放弃。
    bool canRespond = HasCard(cardName);
    if (canRespond) PlayResponseCard(cardName);
    onResolved(canRespond);
}
```

如果 AI 需要“思考 0.3 秒”，可以 `StartCoroutine` 延迟后回调；这仍然不是回合计时。

### 8.4 阶段责任表

| 阶段 | `playercontroller` | `Enemycontroller` | `GameController` |
| --- | --- | --- | --- |
| `ZhunBei` | 重置每回合状态、技能 | 重置每回合状态、技能 | 无 |
| `Panding` | 结算延时锦囊 | 结算延时锦囊 | 无 |
| `Mopai` | `SendPlayerCard(2)`，等动画 | `SendEnemyCard(2)`，等动画 | 无 |
| `ChuPai` | 显示 UI，玩家出牌，End | AI 出牌，主动结束 | 无 |
| `QiPai` | 玩家选牌弃到 HP，确认 | AI 自动弃到 HP | 无 |
| `End` | `TurnFinished` | `TurnFinished` | 收到后换人 |
| `HuiHeWai` | 停止协程/隐藏 UI | 停止 AI/隐藏 UI | 设置非行动方 |
| 响应 | 提示/确认/取消 | AI 决策 | 只路由请求 |

### 8.5 可选：抽一个 `TurnControllerBase`

当前两个控制器各有一份 `ChangePeriod` 的 switch（`playercontroller.cs:145–174`、`Enemycontroller.cs:141–170`），共约 60 行重复。可以抽一个基类：

```csharp
using System;
using UnityEngine;

public abstract class TurnControllerBase : MonoBehaviour, ITurnActor
{
    public Period currentPeriod = Period.HuiHeWai;

    public abstract PlayerAndEnemy Side { get; }
    public abstract General Self { get; }
    public event Action<PlayerAndEnemy> TurnFinished;

    public virtual void BeginTurn()
    {
        ResetTurnState();
        ChangePeriod(Period.ZhunBei);
    }

    public virtual void EnterHuiHeWai()
    {
        StopAllCoroutines();
        ChangePeriod(Period.HuiHeWai);
    }

    protected void ChangePeriod(Period next)
    {
        if (next == currentPeriod) return;

        OnExit(currentPeriod);
        currentPeriod = next;
        OnEnter(next);
    }

    private void OnEnter(Period p)
    {
        switch (p)
        {
            case Period.ZhunBei: ZhunBeiEnter(); break;
            case Period.Panding: PandingEnter(); break;
            case Period.Mopai: MopaiEnter(); break;
            case Period.ChuPai: ChuPaiEnter(); break;
            case Period.QiPai: QiPaiEnter(); break;
            case Period.End: EndEnter(); break;
            case Period.HuiHeWai: HuiHeWaiEnter(); break;
        }
    }

    private void OnExit(Period p)
    {
        switch (p)
        {
            case Period.ChuPai: ChuPaiExit(); break;
            case Period.QiPai: QiPaiExit(); break;
        }
    }

    protected virtual void ZhunBeiEnter() { }
    protected virtual void PandingEnter() { }
    protected abstract void MopaiEnter();
    protected abstract void ChuPaiEnter();
    protected abstract void QiPaiEnter();
    protected virtual void EndEnter() => TurnFinished?.Invoke(Side);
    protected virtual void HuiHeWaiEnter() { }
    protected virtual void ChuPaiExit() { }
    protected virtual void QiPaiExit() { }

    protected abstract void ResetTurnState();
}
```

注意：**不要在 `ZhunBeiEnter`/`PandingEnter` 里同步再调 `ChangePeriod`**，否则 `OnEnter` 会递归、事件顺序也会乱。进入下一阶段用协程/`Invoke` 延迟一帧，或由 `Update` 中的阶段逻辑显式调用 `ChangePeriod`。如果不想处理这些细节，先不做基类，两个控制器各自实现接口即可。

---

## 9. 场景接线与迁移步骤

### 9.1 需要的组件/引用

| 场景对象 | 组件/字段 | 说明 |
| --- | --- | --- |
| `mainmanager` | 新增 `GameController` | 挂在 `mainmanager` 上，或新建 `GameManager` |
| `mainmanager` | `GameController.player` | 拖 `player` 上的 `playercontroller` |
| `mainmanager` | `GameController.enemy` | 拖 `enemy` 上的 `Enemycontroller` |
| `mainmanager` | `GameController.cards` | 拖 `cardcontroller` 上的 `CardController` |
| `enemy` | 新增 `General` | 设 `HPmax`/`HPnow`（例如 4/4） |
| `enemy` | 新增 `Enemycontroller` | 设 `enemyGeneral`、`enemycardlist` |
| `Mainmanager` | 新增 `enemyGeneral` | 拖敌人的 `General` |
| `Mainmanager` | 新增 `enemycontroller` | 拖敌人的 `Enemycontroller` |
| `Mainmanager` | 新增 `gameController` | 拖 `GameController` |
| `player` | `playercontroller` | 已存在；`playerGeneral`/`playercardlist` 可在 Start 赋值 |
| `ChuPai/End` | `onClick` | 已绑定 `playercontroller.chupaitoqipai`，保留 |
| `ChuPai/Confirm` | `onClick` | 新增绑定 `playercontroller.Confirm` |
| `ChuPai/Cancel` | `onClick` | 新增绑定 `playercontroller.Cancel` |
| 旧时间条 | Slider/`playerBtn` | 删除或隐藏；GameController 不再引用 |

另外，`CardController` 在 `Awake` 里清空的是**手牌 UI**；`General.cardlist` 仍是旧引用。玩家摸牌/发牌完成后要调用一次 `playerGeneral.updatecardlist()`，否则 `General.usecard` 里的 `cardlist.Remove(card)` 找不到牌。敌人如果也要维护 `General.cardlist`，在 `Enemycontroller` 里同样刷新。

### 9.2 按钮语义

| 按钮 | 所在阶段 | 行为 |
| --- | --- | --- |
| `Confirm` | `ChuPai` | 打出当前选中的牌 |
| `End` | `ChuPai` | 结束出牌 → `QiPai` |
| `Confirm` | `QiPai` | 弃掉选中的牌；弃够后进入 `End` |
| `Confirm` | 响应 | 打出响应牌 → `onResolved(true)` |
| `Cancel` | 响应 | 放弃响应 → `onResolved(false)` |

当前场景里 `Confirm`/`Cancel` 的 `m_Calls` 是空的，必须补；否则无计时条后会永久等待。

### 9.3 `canchoosecnt` 的响应模式

`canchoosecnt` 现在只根据 `Period` 设上限：

- `ChuPai` → 1
- `QiPai` → `childCount - HPnow`
- 其他 → 0

响应时 `Period` 是 `HuiHeWai`，上限是 0，玩家选不了牌。需要加一个临时覆盖：

```csharp
public bool responseMode;
public int responseLimit = 1;

private void Update()
{
    if (responseMode)
    {
        cnt = responseLimit;
    }
    else if (Mainmanager.manager.plcontrol.currentPeriod == Period.ChuPai)
    {
        cnt = 1;
    }
    else if (Mainmanager.manager.plcontrol.currentPeriod == Period.QiPai)
    {
        cnt = transform.childCount - Mainmanager.manager.playerGeneral.HPnow;
        if (cnt < 0) cnt = 0;
    }
    else
    {
        cnt = 0;
    }
    // ... 原有的 RefreshToggles/ClampSelection
}
```

`playercontroller.BeginResponse` 里设 `responseMode = true; responseLimit = 1;`，响应结束设回 false。

### 9.4 分步迁移

| 步骤 | 内容 | 验证 |
| ---: | --- | --- |
| 0 | 备份旧 `GameController.cs`、场景、`playercontroller`/`Enemycontroller` | 有回滚点 |
| 1 | 新增 `ITurnActor`（可直接写在 `GameController.cs` 或单独文件） | 编译通过 |
| 2 | 用第 7 节代码替换空壳 `GameController.cs` | 编译通过 |
| 3 | 给 `playercontroller` 补 `BeginTurn`/`EnterHuiHeWai`/`BeginResponse`/`TurnFinished`/`ResetTurnState` | 玩家能进入/退出回合 |
| 4 | 给 `Enemycontroller` 补同样成员，修 `SendEnemyCard` 和 `enemyGeneral` | 敌人能摸牌/弃牌 |
| 5 | `Mainmanager` 加 `enemyGeneral`/`enemycontroller`/`gameController` 字段 | Inspector 能拖引用 |
| 6 | 敌人对象加 `General` + `Enemycontroller`；`mainmanager` 加 `GameController` | 场景引用齐全 |
| 7 | 绑定 `Confirm`/`Cancel`，保留 `End` | 按钮可用 |
| 8 | 删除/隐藏时间条和 `playerBtn` 旧引用 | 场景无空引用 |
| 9 | 跑第 10 节验证清单 | 回合循环可闭环 |

### 9.5 旧字段/方法迁移表

| 旧版 | 新版归属 |
| --- | --- |
| `playerTimer`/`enemyTimer`/`playerNeedTimer` | 删除 |
| `playerSlider`/`enemySlider` | 删除 |
| `playerBtn` | `ChupaiUI` + `Confirm/End` 按钮 |
| `isGetCard` | CardController 发牌完成/各控制器刷新 |
| `isPlayerSendCard`/`isEnemySendCard` | 各控制器 `MopaiEnter` 协程 |
| `PlayerAndEnemyDataSwitch` | 两个控制器的阶段方法 |
| `InitPlayeAndEnemy` | 各控制器 `ResetTurnState` |
| `PlayerSendCard`/`EnemySendCard` | `CardController.SendPlayerCard/SendEnemyCard` |
| `PlayerOutCard` | `playercontroller.PlaySelectedCard` |
| `PlayerOutOff` | `playercontroller.CancelResponse` |
| `PlayerEndOutCard` | `playercontroller.EndChuPai` |
| `NeedOutPai` + 10 秒 | `BeginResponse`，无计时 |
| `enemyTimer <= 0` 判断回合 | `GameController.CurrentTurn` |
| `ChuPaiState` | `Period` + 响应状态 |
| `EnemyAI.outCardTimer` | `Enemycontroller` 协程停顿 |

---

## 10. 验证清单

| # | 步骤 | 预期 |
| ---: | --- | --- |
| 1 | 启动场景 | 玩家/敌人各发 4 张起始手牌；玩家进入 `ZhunBei`，没有时间条 |
| 2 | 玩家进入 `Mopai` | 玩家再摸 2 张（共 6 张）；敌人仍是 4 张 |
| 3 | 玩家进入 `ChuPai` | 手牌可选中 1 张；`ChupaiUI` 显示；`End` 可点 |
| 4 | 玩家点 `End` | 进入 `QiPai`；`canchoosecnt` 上限 = 手牌 - HP |
| 5 | 玩家弃够牌并确认 | 进入 `End` → 敌人回合；玩家 UI 隐藏 |
| 6 | 敌人回合 | 敌人摸 2 张（**不是玩家摸**）；AI 出牌/结束/弃牌；回到玩家 |
| 7 | 敌人弃牌 | 每 0.2 秒弃一张，直到手牌 ≤ HP；不空引用 |
| 8 | 玩家 HP 归零 | `GameOver` 触发，双方 `HuiHeWai`，回合停止 |
| 9 | 敌人 HP 归零 | 玩家获胜，回合停止 |
| 10 | 响应窗口 | 敌人打出需要响应的牌，玩家看到提示；不自动超时；确认/取消后继续 |
| 11 | 连续快速点 `End` | 不会重复切换回合（`EndTurn` 校验 `side == CurrentTurn`） |
| 12 | 玩家回合挂机 | 不会自动结束；这是移除时间条后的预期行为 |
| 13 | 敌人 AI 无牌可出 | 正常进入 `QiPai`，不无限循环 |
| 14 | 场景无 `GameController`/`Enemycontroller` 引用 | 启动时明确报错，而不是静默卡死 |
| 15 | 全局搜索 | 不再有 `playerTimer`/`playerNeedTimer`/`enemyTimer`/`playerSlider`/`enemySlider` 的引用 |

---

## 11. 附录

### 11.1 旧版方法索引

| 方法 | 行号 | 作用 | 新归属 |
| --- | ---: | --- | --- |
| `Awake` | 29–35 | 单例 | GameController |
| `Start` | 38–47 | 查引用、初始发牌、玩家 20 秒 | GameController.StartGame |
| `Update` | 50–59 | 每帧状态机 + 手牌刷新 | 删除/下放 |
| `PlayerAndEnemyDataSwitch` | 61–180 | 回合引擎 | 两个控制器阶段方法 |
| `InitPlayeAndEnemy` | 182–188 | 重置 4 个字段 | `ResetTurnState` |
| `PlayerSendCard` | 194–200 | 给玩家发 n 张 | CardController |
| `EnemySendCard` | 205–211 | 给敌人发 n 张 | CardController |
| `PlayerOutCard` | 216–255 | 玩家出牌/弃牌/响应 | playercontroller |
| `PlayerOutOff` | 259–282 | 玩家取消响应 | playercontroller.CancelResponse |
| `PlayerEndOutCard` | 286–312 | 玩家结束出牌（含死代码） | playercontroller.EndChuPai |

### 11.2 状态映射

| 旧 `ChuPaiState` | 含义 | 新表示 |
| --- | --- | --- |
| `Wait` | 非当前行动方/等待 | `Period.HuiHeWai` 或 `CurrentTurn != 自己` |
| `MayChuPai` | 出牌阶段（旧版还混了摸牌） | `Period.ChuPai` |
| `NeedOutPai` | 响应窗口 | `isResponding` + `currentNeedCard` |
| `QiPai` | 弃牌阶段 | `Period.QiPai` |
| `Panding`/`Mopai`/`End` | 同名阶段 | `Period` 同名 |
| `playerTimer <= 0` | 玩家回合结束 | `playercontroller.EndChuPai()` |
| `enemyTimer <= 0` | “玩家回合”标记 | `GameController.CurrentTurn` |
| `playerNeedTimer <= 0` | 响应超时 | 删除；等待确认/取消 |
| `isGetCard` | 手牌刷新 | 发牌完成事件/控制器刷新 |

### 11.3 落地顺序建议

1. **先接线，后优化**：把 `GameController`、`Enemycontroller`、敌人 `General`、`Mainmanager` 引用补齐，先用最小逻辑跑通“玩家 → 敌人 → 玩家”。
2. **再移逻辑**：把 `EndChuPai`、`ConfirmQiPai`、`BeginResponse` 从旧 `GameController`/`PlayerController` 迁到 `playercontroller`；敌人逻辑迁到 `Enemycontroller`。
3. **最后删计时**：确认回合循环闭环后，再删除旧字段、旧 UI、`isGetCard` 和 `Invoke` 链。
4. **不要一次性重写 AI**：`Enemycontroller` 先实现“摸牌 → 能出就出 → 没牌就弃 → 结束”，复杂牌效后续再补。

### 11.4 一句话总结

旧版 `GameController` 用时间条驱动回合；新版用“按钮/事件驱动阶段，阶段驱动回合，GameController 只负责换人”。**时间条删掉后，回合结束和响应结束必须变成显式的用户操作/AI 决策，否则就会软锁。**
