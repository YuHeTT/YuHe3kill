using System.Collections;
using UnityEngine;

/// <summary>
/// 郑艳林觉醒后：狂躁。
///
/// 锁定技：当你对其他角色造成伤害后，
/// 你与其均减少 1 点体力上限（郑艳林先减）。
/// </summary>
public sealed class KuangZaoSkill : SkillBase
{
    public override string Id => "KuangZao";
    public override string DisplayName => "狂躁";

    public override bool IsLocked => true;
    public override bool IsActive => false;

    public override IEnumerator OnDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        if (Owner == null || Owner.isdeath) yield break;
        if (target == null || target == Owner) yield break;

        yield return new WaitForSeconds(0.2f);

        SkillTextUI.ShowText(
            SkillTextAnchor.Center,
            "\"" + Owner.endname + "\"发动技能：狂躁，双方各减1体力上限",
            Color.red,
            1.2f);

        yield return new WaitForSeconds(0.5f);

        // 郑艳林先减上限；HPmax 归零时直接死亡，没有濒死。
        Owner.LoseHPmax(1);

        if (Owner.isdeath) yield break;

        // 目标已经因本次伤害死亡时，不再减少其上限。
        if (target.isdeath) yield break;

        target.LoseHPmax(1);
    }
}
