using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 技能生命周期基类。
///
/// 生命周期按“范围/时机”分组，不是调用顺序：
///
/// 1. 游戏 / 轮 / 回合
///    - OnGameStart            游戏开始
///    - OnRoundStartAsync      每轮开始（敌方回合结束、玩家回合开始之前）
///    - OnTurnStartAsync       自己回合开始（准备阶段，可等待 UI/濒死）
///    - OnPlayPhaseStartAsync   自己出牌阶段开始（可等待）
///    - OnTurnEndAsync         自己回合结束（结束阶段，可等待）
///
/// 2. 其他角色
///    - OnOtherTurnStartAsync  其他角色准备阶段开始（可等待）
///    - OnOtherPlayPhaseStart  其他角色出牌阶段开始
///    - OnOtherTurnEndAsync    其他角色回合结束（可等待）
///
/// 3. 牌
///    - OnUseCard             使用牌时（不含“打出”）
///    - OnPlayCard            打出牌时（响应）
///    - OnLoseCard            失去牌时（弃置、被获得、重铸等，范围最大）
///    - OnBecomingCardTarget  成为牌的目标时
///    - OnCardCanceled        使用的牌被无懈
///    - OnCardDodged          使用的杀被闪
///
/// 4. 伤害 / 濒死 / 死亡
///    - OnDamaged             受到伤害后
///    - OnDying               进入濒死，询问桃/酒之前
///    - TryPreventDeath       即将死亡（例如 DY2 圣人）
///
/// 技能类型：
/// - 锁定技/被动：IsLocked = true，通常全局生效；
/// - 限定技：IsLimited = true，正常时机 + 全局一次；
/// - 觉醒技：IsAwakening = true，满足条件后变成锁定技；
/// - 每阶段/每轮次数：MaxUsesPerPlayPhase / MaxUsesPerRound。
///
/// 注意：P1 只定义接口，是否真正调用由 SkillHost 的接线决定。
/// </summary>
public abstract class SkillBase
{
    /// <summary>技能持有者。由 SkillHost.Init 注入。</summary>
    public General Owner { get; internal set; }

    /// <summary>技能 ID，默认用类名。</summary>
    public virtual string Id => GetType().Name;

    /// <summary>显示名，默认同 Id。</summary>
    public virtual string DisplayName => Id;

    /// <summary>AI 主动技能优先级，越大越优先。</summary>
    public virtual int AIPriority => 0;

    // ---------- 技能类型标记（只用于 AI/UI/文档，不自动改变行为） ----------

    /// <summary>是否是主动技。只有主动技需要玩家按钮。</summary>
    public virtual bool IsActive => false;

    /// <summary>锁定技/被动技。一般全局生效，例如周瑜英姿。</summary>
    public virtual bool IsLocked => false;

    /// <summary>全局生效的被动技。用来区分“需要主动按钮”的技能。</summary>
    public virtual bool IsGlobal => false;

    /// <summary>限定技：正常时机 + 全局一次。</summary>
    public virtual bool IsLimited => false;

    /// <summary>觉醒技：达成条件的锁定技。</summary>
    public virtual bool IsAwakening => false;

    /// <summary>出牌阶段最多发动几次。-1 表示不限，0 表示不能主动发动。</summary>
    public virtual int MaxUsesPerPlayPhase => -1;

    /// <summary>每轮最多发动几次。-1 表示不限。</summary>
    public virtual int MaxUsesPerRound => -1;

    // ---------- 游戏 / 轮 / 回合 ----------

    /// <summary>技能挂载到 General 时调用。不要在这里访问手牌/装备。</summary>
    public virtual void OnAttach() { }

    /// <summary>游戏开始。用于重置每局状态。</summary>
    public virtual void OnGameStart() { }

    /// <summary>游戏开始（可等待判定/UI）。</summary>
    public virtual IEnumerator OnGameStartAsync()
    {
        yield break;
    }

    /// <summary>每轮开始。可等待 UI/伤害/濒死。</summary>
    public virtual IEnumerator OnRoundStartAsync()
    {
        yield break;
    }

    /// <summary>自己回合开始（准备阶段）。需要等待 UI/濒死的技能覆写这个。</summary>
    public virtual IEnumerator OnTurnStartAsync()
    {
        yield break;
    }

    /// <summary>自己出牌阶段开始。</summary>
    public virtual IEnumerator OnPlayPhaseStartAsync()
    {
        yield break;
    }

    /// <summary>自己回合结束（结束阶段）。</summary>
    public virtual IEnumerator OnTurnEndAsync()
    {
        yield break;
    }

    // ---------- 其他角色 ----------

    /// <summary>其他角色准备阶段开始。可能等待 UI/伤害/濒死。</summary>
    public virtual IEnumerator OnOtherTurnStartAsync(General other)
    {
        yield break;
    }

    /// <summary>其他角色出牌阶段开始。可能造成伤害，所以返回协程。</summary>
    public virtual IEnumerator OnOtherPlayPhaseStart(General other)
    {
        yield break;
    }

    /// <summary>其他角色回合结束。</summary>
    public virtual IEnumerator OnOtherTurnEndAsync(General other)
    {
        yield break;
    }

    // ---------- 数值修正 ----------

    /// <summary>摸牌阶段摸牌数修正。</summary>
    public virtual int ModifyDrawCount(int count) => count;

    /// <summary>弃牌阶段手牌上限修正。</summary>
    public virtual int ModifyHandLimit(int limit) => limit;

    /// <summary>
    /// 弃牌阶段开始时是否直接跳过。
    /// 目前供“内卷”使用。
    /// </summary>
    public virtual bool ShouldSkipDiscardPhase() => false;

    /// <summary>
    /// AI 出牌阶段策略：是否在执行完出牌阶段开始技能后，
    /// 直接跳过主动出牌和主动技能。
    ///
    /// 只对 AI 控制器生效；玩家控制器不使用此查询。
    /// </summary>
    public virtual bool ShouldAISkipPlayPhase() => false;

    /// <summary>
    /// 造成伤害时的来源修正。
    /// 例如狂躁：造成的伤害 +1。
    ///
    /// 调用顺序：在目标防具修正之前。
    /// 返回最终伤害值。
    /// </summary>
    public virtual int ModifyDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        return amount;
    }

    /// <summary>
    /// 受到伤害时的自身修正。
    /// 例如酷头：移去标记，令本次伤害 -1。
    ///
    /// 调用顺序在来源 ModifyDamageDealt 之后、目标防具之前。
    /// </summary>
    public virtual int ModifyDamageTaken(
        General source,
        int amount,
        DamageType damageType)
    {
        return amount;
    }

    // ---------- 主动技 ----------

    /// <summary>主动技当前是否可以发动。</summary>
    public virtual bool CanActivate() => false;

    /// <summary>主动技结算。P1 没有具体技能。</summary>
    public virtual IEnumerator Activate(General target = null)
    {
        yield break;
    }

    // ---------- 牌 ----------

    /// <summary>使用牌时（主动使用/视为使用；不含“打出”）。</summary>
    public virtual void OnUseCard(string cardId) { }

    /// <summary>
    /// 使用牌时（带实体牌信息）。
    /// 用于判断“这一张牌实例是否带特殊标记”。
    /// </summary>
    public virtual void OnUseCard(CardMeta meta) { }

    /// <summary>
    /// 其他角色使用牌的异步观察钩子。
    /// 新管线在来源 OnUseCard 之后按技能顺序 yield 等待。
    /// </summary>
    public virtual IEnumerator OnOtherUseCardAsync(
        General source,
        CardUseContext context)
    {
        yield break;
    }

    /// <summary>
    /// 使用牌指定目标时（来源视角）。
    /// target 为 null 表示无目标牌；实现必须对 null 直接返回。
    /// 该钩子早于目标的 OnBecomingCardTarget 和无懈询问。
    /// </summary>
    public virtual IEnumerator OnCardTargetedAsync(
        CardUseContext context,
        General target)
    {
        yield break;
    }

    /// <summary>
    /// 一次使用牌的最后结算钩子。
    /// 成功、被无懈、被闪抵消、失败都会触发，每张牌一次。
    /// </summary>
    public virtual IEnumerator OnCardUseFinishedAsync(
        CardUseContext context,
        CardUseOutcome outcome)
    {
        yield break;
    }

    /// <summary>打出牌时（响应）。</summary>
    public virtual void OnPlayCard(CardMeta meta) { }

    /// <summary>
    /// 失去牌时。范围比“使用/打出”大：
    /// 包括弃置、被获得、重铸等。
    /// </summary>
    public virtual void OnLoseCard(GameObject card, string reason) { }

    /// <summary>成为牌的目标时（目标确定后）。</summary>
    public virtual IEnumerator OnBecomingCardTarget(CardMeta meta)
    {
        yield break;
    }

    /// <summary>使用的牌被无懈可击抵消时。</summary>
    public virtual IEnumerator OnCardCanceled(string cardId)
    {
        yield break;
    }

    /// <summary>使用的杀被闪抵消时。</summary>
    public virtual IEnumerator OnCardDodged(
        string cardId,
        General target)
    {
        yield break;
    }

    // ---------- 伤害 / 濒死 / 死亡 ----------

    /// <summary>受到伤害后。如果需要修改伤害值，后续再加 ModifyDamage。</summary>
    public virtual IEnumerator OnDamaged(
        General source,
        int amount,
        DamageType damageType)
    {
        yield break;
    }

    /// <summary>
    /// 造成伤害后（来源视角）。
    /// 结算顺序：先目标 OnDamaged，再来源 OnDamageDealt。
    /// </summary>
    public virtual IEnumerator OnDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        yield break;
    }

    /// <summary>进入濒死，询问桃/酒之前。</summary>
    public virtual IEnumerator OnDying()
    {
        yield break;
    }

    /// <summary>
    /// 其他角色进入濒死。
    /// 用于“有角色进入濒死时”的技能。
    /// </summary>
    public virtual IEnumerator OnOtherDyingAsync(General other)
    {
        yield break;
    }

    /// <summary>
    /// 即将死亡。返回 true 表示已经阻止死亡。
    /// 例如 DY2 圣人。
    /// </summary>
    public virtual bool TryPreventDeath() => false;
}
