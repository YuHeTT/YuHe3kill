using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class GouJiaoSkill : SkillBase
{
    public override string Id => "GouJiao";
    public override string DisplayName => "狗叫";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => 1;

    private bool usedThisPlayPhase;

    public override IEnumerator OnPlayPhaseStartAsync()
    {
        usedThisPlayPhase = false;
        yield break;
    }

    public override bool CanActivate()
    {
        if (usedThisPlayPhase) return false;
        if (Owner == null || Owner.isdeath) return false;

        General opponent = Owner.GetOpponent();
        return opponent != null && !opponent.isdeath;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        usedThisPlayPhase = true;

        // 当前文本在 middle 通道
        SkillTextUI.ShowText(
            SkillTextAnchor.Center,
            "\"" + Owner.endname + "\"发动技能：狗叫，" +
                "失去1点体力，造成1点伤害",
            Color.white,
            1.2f);

        Owner.LoseHP(1);
        yield return FlowGate.WaitForEffects();

        if (Owner.isdeath) yield break;

        General opponent = Owner.GetOpponent();
        if (opponent == null || opponent.isdeath) yield break;
        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver) yield break;

        opponent.TakeDamage(1, Owner);
        yield return FlowGate.WaitForEffects();
    }
}
