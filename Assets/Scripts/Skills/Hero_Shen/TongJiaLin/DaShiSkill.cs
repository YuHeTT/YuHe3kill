using System.Collections;
using UnityEngine;

/// <summary>
/// 仝家霖：大师。
///
/// 锁定技：
/// 当你造成伤害时，摸 X 张牌。
/// X = 本局已造成伤害 - 本局已受到伤害，至少 1。
///
/// 本次造成的伤害不计入 X，
/// 所以在摸牌后才把本次伤害加入“已造成伤害”。
/// </summary>
public sealed class DaShiSkill : SkillBase
{
    public override string Id => "DaShi";
    public override string DisplayName => "大师";

    public override bool IsLocked => true;
    public override bool IsActive => false;

    private int damageDealt;
    private int damageTaken;

    public override void OnGameStart()
    {
        damageDealt = 0;
        damageTaken = 0;
    }

    public override IEnumerator OnDamaged(
        General source,
        int amount,
        DamageType damageType)
    {
        if (amount > 0)
            damageTaken += amount;

        yield break;
    }

    public override IEnumerator OnDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        if (Owner == null || Owner.isdeath) yield break;
        if (amount <= 0) yield break;

        // 先计算，不包含本次伤害。
        int x = Mathf.Max(1, damageDealt - damageTaken + 1);
        Owner.DrawCards(x);
        SkillTextUI.ShowText(
             SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：大师，摸 "+ x +" 张牌",
             Color.cyan,
             1.6f);

        // 本次伤害结算完成后才计入。
        damageDealt += amount;

        yield return new WaitForSeconds(1.6f);
    }
}
