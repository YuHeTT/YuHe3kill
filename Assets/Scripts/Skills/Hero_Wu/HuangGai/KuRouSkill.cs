using System.Collections;
using UnityEngine;

/// <summary>
/// 标黄盖：苦肉。
/// 出牌阶段失去 1 点体力，摸两张牌。
/// AI 只在体力大于 1 时发动。
/// </summary>
public sealed class KuRouSkill : SkillBase
{
    public override string Id => "KuRou";
    public override string DisplayName => "苦肉";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => -1;
    public override int AIPriority => 90;

    public override bool CanActivate()
    {
        if (Owner == null || Owner.isdeath) return false;

        // 玩家可以苦肉到濒死；AI 只在体力 > 1 时发动。
        if (Owner != Mainmanager.manager.playerGeneral)
            return Owner.HPnow > 1;

        return Owner.HPnow > 0;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        Owner.LoseHP(1);
        yield return FlowGate.WaitForEffects();

        if (Owner.isdeath) yield break;
        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            yield break;

        Owner.DrawCards(2);
        yield return FlowGate.WaitForEffects();
    }
}
