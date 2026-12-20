using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

/// <summary>
/// 每个 General 一个 SkillHost，持有该武将的所有技能。
///
/// 调用方只调用本类的钩子，不认识具体技能类；
/// 具体技能在 HeroDatabase 里按 thisname 组合。
///
/// P1 阶段 skills 列表为空，所有钩子都是空转发。
/// </summary>
[DisallowMultipleComponent]
public class SkillHost : MonoBehaviour
{
    public General Owner { get; private set; }

    private readonly List<SkillBase> skills = new List<SkillBase>();
    private Coroutine running;

    /// <summary>当前武将所有技能，只读。</summary>
    public IReadOnlyList<SkillBase> All => skills;

    /// <summary>是否有技能钩子/主动技正在结算。</summary>
    public bool IsBusy => running != null || FlowGate.IsSettling;

    public bool gameStarted { get; private set; }

    public event Action SkillsChanged;

    public void Grant(SkillBase skill)
    {
        if (skill == null) return;
        if (Find(skill.Id) != null) return;

        Add(skill);
        skill.Owner = Owner;
        skill.OnAttach();

        if (gameStarted)
        {
            if (IsSkillEnabled(skill))
                skill.OnGameStart();
        }

        SkillsChanged?.Invoke();
    }

    public bool Remove(string id)
    {
        SkillBase skill = Find(id);
        if (skill == null) return false;

        skills.Remove(skill);
        SkillsChanged?.Invoke();
        return true;
    }


    /// <summary>按武将 ID 组合技能。由 General.Awake 调用。</summary>
    public void Init(General owner, string heroId)
    {
        Owner = owner;
        skills.Clear();

        HeroDatabase.Build(heroId, this);

        for (int i = 0; i < skills.Count; i++)
        {
            skills[i].Owner = owner;
            skills[i].OnAttach();
        }
    }

    /// <summary>添加一个技能。HeroDatabase 的 AddSkills 里调用。</summary>
    public void Add(SkillBase skill)
    {
        if (skill == null) return;

        skill.Owner = Owner;
        skills.Add(skill);
    }

    public SkillBase Find(string id)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (skills[i].Id == id) return skills[i];
        }

        return null;
    }

    public T Get<T>() where T : SkillBase
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (skills[i] is T t) return t;
        }

        return null;
    }

    /// <summary>
    /// 非锁定技失效时，只有锁定技继续参与。
    /// 这是查询过滤，不删除技能对象。
    /// </summary>
    private bool IsSkillEnabled(SkillBase skill)
    {
        if (skill == null) return false;

        // 锁定技不受“非锁定技失效”影响
        if (skill.IsLocked) return true;

        return Owner == null ||
               !Owner.nonLockedSkillsDisabled;
    }

    // ============================================================
    // 主动技
    // ============================================================

    /// <summary>主动技是否可点。running 期间不可重复点。</summary>
    public bool CanActivate(string id)
    {
        if (running != null) return false;

        SkillBase skill = Find(id);
        return skill != null &&
               IsSkillEnabled(skill) &&
               skill.CanActivate();
    }

    /// <summary>玩家主动发动技能。协程挂在 SkillHost 上。</summary>
    public bool TryActivate(string id, General target = null)
    {
        if (running != null) return false;
        if (FlowGate.IsSettling) return false;

        SkillBase skill = Find(id);
        if (skill == null ||
            !IsSkillEnabled(skill) ||
            !skill.CanActivate())
            return false;

        running = StartCoroutine(Run(skill, target));
        return true;
    }

    /// <summary>
    /// 弃牌阶段开始时查询：是否有技能要求跳过整个弃牌阶段。
    /// </summary>
    public bool ShouldSkipDiscardPhase()
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            if (skills[i].ShouldSkipDiscardPhase())
                return true;
        }

        return false;
    }

    /// <summary>
    /// AI 出牌阶段开始时查询：
    /// 是否有技能要求在执行完出牌阶段开始技能后跳过出牌。
    /// </summary>
    public bool ShouldAISkipPlayPhase()
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            if (skills[i].ShouldAISkipPlayPhase())
                return true;
        }

        return false;
    }

    private IEnumerator Run(SkillBase skill, General target)
    {
        FlowLease lease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            blocksInput: true,
            blocksSettlement: true,
            hidesPlayUI: true,
            label: "PlayerSkill:" + skill.Id);

        try
        {
            yield return skill.Activate(target);

            // 等伤害/请求/濒死等外部效果；忽略 Skill/CardUse 自身。
            yield return FlowGate.WaitForEffects();
        }
        finally
        {
            FlowGate.Release(lease);
            running = null;
        }
    }

    /// <summary>
    /// AI 主动技。每次选当前最高优先级、可发动的技能；
    /// 发动后继续找下一个，直到没有可用主动技。
    /// </summary>
    public IEnumerator ActivateAI()
    {
        if (running != null || FlowGate.IsSettling) yield break;

        FlowLease lease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            blocksInput: true,
            blocksSettlement: true,
            hidesPlayUI: true,
            label: "AISkills");

        try
        {
            HashSet<SkillBase> triedOnce = new HashSet<SkillBase>();
            int guard = 0;

            while (guard++ < 40)
            {
                if (Owner == null || Owner.isdeath) yield break;
                if (GameController.Instance != null &&
                    GameController.Instance.IsGameOver)
                    yield break;

                SkillBase best = null;

                for (int i = 0; i < skills.Count; i++)
                {
                    SkillBase skill = skills[i];

                if (!IsSkillEnabled(skill)) continue;

                    // 限一次技能标记一次，其余技能可以反复检查。
                    if (skill.MaxUsesPerPlayPhase <= 1 &&
                        triedOnce.Contains(skill))
                        continue;

                    if (!skill.CanActivate()) continue;

                    if (best == null || skill.AIPriority > best.AIPriority)
                        best = skill;
                }

                if (best == null) yield break;

                if (best.MaxUsesPerPlayPhase <= 1)
                    triedOnce.Add(best);

                yield return best.Activate(null);

                // 等伤害/请求/濒死等外部效果；忽略 Skill/CardUse 自身。
                yield return FlowGate.WaitForEffects();
                yield return new WaitForSeconds(1.2f);
            }
        }
        finally
        {
            FlowGate.Release(lease);
        }
    }

    // ============================================================
    // 生命周期：游戏 / 轮 / 回合
    // ============================================================

    public void OnGameStart()
    {
        gameStarted = true;
        for (int i = 0; i < skills.Count; i++)
        {
            if (IsSkillEnabled(skills[i]))
                skills[i].OnGameStart();
        }
    }

    public IEnumerator OnGameStartAsync()
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i].OnGameStartAsync();
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnRoundStartAsync()
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i].OnRoundStartAsync();
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnTurnStartAsync()
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i].OnTurnStartAsync();
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnPlayPhaseStartAsync()
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;
                yield return skills[i].OnPlayPhaseStartAsync();
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnTurnEndAsync()
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                // 允许技能在 OnTurnEnd 中移除自己/其他技能。
                if (!skills.Contains(snapshot[i])) continue;
                if (!IsSkillEnabled(snapshot[i])) continue;

                yield return snapshot[i].OnTurnEndAsync();
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    // ============================================================
    // 生命周期：其他角色
    // ============================================================

    public IEnumerator OnOtherTurnStartAsync(General other)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i].OnOtherTurnStartAsync(other);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnOtherPlayPhaseStart(General other)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;
                yield return skills[i].OnOtherPlayPhaseStart(other);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnOtherTurnEndAsync(General other)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;
                yield return skills[i].OnOtherTurnEndAsync(other);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    // ============================================================
    // 数值修正
    // ============================================================

    public int ModifyDrawCount(int count)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            count = skills[i].ModifyDrawCount(count);
        }

        return count;
    }

    public int ModifyHandLimit(int limit)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            limit = skills[i].ModifyHandLimit(limit);
        }

        return limit;
    }

    /// <summary>
    /// 来源造成伤害时的修正。
    /// 只遍历来源自己的技能，不遍历目标技能。
    /// </summary>
    public int ModifyDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            amount = skills[i].ModifyDamageDealt(
                target,
                amount,
                damageType);
        }

        return Mathf.Max(0, amount);
    }

    /// <summary>
    /// 受到伤害时的自身修正。
    /// 只遍历目标自己的技能。
    /// </summary>
    public int ModifyDamageTaken(
        General source,
        int amount,
        DamageType damageType)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            amount = skills[i].ModifyDamageTaken(
                source,
                amount,
                damageType);
        }

        return Mathf.Max(0, amount);
    }

    // ============================================================
    // 生命周期：牌
    // ============================================================

    public void OnUseCard(string cardId)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            skills[i].OnUseCard(cardId);
        }
    }

    public void OnUseCard(CardMeta meta)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            skills[i].OnUseCard(meta);
        }
    }

    /// <summary>其他角色使用牌的异步观察入口，按技能顺序等待。</summary>
    public IEnumerator OnOtherUseCardAsync(
        General source,
        CardUseContext context)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill, this, HandInputMode.Disabled,
            true, true, true, "SkillHook");

        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i]
                    .OnOtherUseCardAsync(source, context);
            }
        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public void OnPlayCard(CardMeta meta)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            skills[i].OnPlayCard(meta);
        }
    }

    public void OnLoseCard(GameObject card, string reason)
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            skills[i].OnLoseCard(card, reason);
        }
    }

    /// <summary>
    /// 使用牌指定目标后、结算前。
    /// 允许技能弹询问 UI、封锁目标技能、给本次使用加伤害。
    /// </summary>
    public IEnumerator OnCardTargetedAsync(
        CardUseContext context,
        General target)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");

        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i].OnCardTargetedAsync(context, target);
            }
        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    /// <summary>一次使用牌最后结算，逐技能等待 Finish。</summary>
    public IEnumerator OnCardUseFinishedAsync(
        CardUseContext context,
        CardUseOutcome outcome)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill, this, HandInputMode.Disabled,
            true, true, true, "SkillHook");

        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i]
                    .OnCardUseFinishedAsync(context, outcome);
            }
        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnBecomingCardTarget(CardMeta meta)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i].OnBecomingCardTarget(meta);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnCardCanceled(string cardId)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;
                yield return skills[i].OnCardCanceled(cardId);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnCardDodged(
        string cardId,
        General target)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;
                yield return skills[i].OnCardDodged(cardId, target);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    // ============================================================
    // 生命周期：伤害 / 濒死 / 死亡
    // ============================================================

    public IEnumerator OnDamaged(
        General source,
        int amount,
        DamageType damageType)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;
                yield return skills[i].OnDamaged(source, amount, damageType);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;

                yield return skills[i].OnDamageDealt(
                    target,
                    amount,
                    damageType);
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public IEnumerator OnDying()
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            for (int i = 0; i < skills.Count; i++)
            {
                if (!IsSkillEnabled(skills[i])) continue;
                yield return skills[i].OnDying();
            }

        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    /// <summary>其他角色进入濒死。</summary>
    public IEnumerator OnOtherDyingAsync(General other)
    {
        FlowLease flowLease = FlowGate.Begin(
            FlowKind.Skill,
            this,
            HandInputMode.Disabled,
            true,
            true,
            true,
            "SkillHook");
        try
        {
            SkillBase[] snapshot = skills.ToArray();

            for (int i = 0; i < snapshot.Length; i++)
            {
                if (!IsSkillEnabled(snapshot[i])) continue;
                yield return snapshot[i].OnOtherDyingAsync(other);
            }
        }
        finally
        {
            FlowGate.Release(flowLease);
        }
    }

    public bool TryPreventDeath()
    {
        for (int i = 0; i < skills.Count; i++)
        {
            if (!IsSkillEnabled(skills[i])) continue;
            if (skills[i].TryPreventDeath())
                return true;
        }

        return false;
    }
}
