using System.Collections;
using UnityEngine;

/// <summary>
/// 管哥：疯狂。
///
/// 限定技：
/// 出牌阶段，你可以令本回合“导管”可发动次数 +20。
/// 结束阶段恢复。
///
/// 具体清零由 DaoGuanSkill.OnTurnEndAsync 处理。
/// </summary>
public sealed class FengKuangSkill : SkillBase
{
    public override string Id => "FengKuang";
    public override string DisplayName => "疯狂";

    public override bool IsLimited => true;
    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => 1;
    public override int AIPriority => 50;

    private bool used;

    public override void OnGameStart()
    {
        used = false;
    }

    public override bool CanActivate()
    {
        if (used) return false;
        if (Owner == null || Owner.isdeath) return false;

        return true;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        DaoGuanSkill daoGuan =
            Owner.Skills != null
                ? Owner.Skills.Get<DaoGuanSkill>()
                : null;

        if (daoGuan == null) yield break;

        used = true;
        daoGuan.AddTemporaryUses(20);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动限定技：疯狂，导管次数+20",
            Color.yellow,
            2f);

        yield return new WaitForSeconds(1.8f);

        yield return FlowGate.WaitForEffects(Owner);
    }
}
