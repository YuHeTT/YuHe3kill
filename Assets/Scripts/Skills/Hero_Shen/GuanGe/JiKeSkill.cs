using System.Collections;
using UnityEngine;

/// <summary>
/// 管哥：饥渴。
///
/// 锁定技：
/// - 受到其他角色造成的伤害时：
///   导管的可发动次数永久 +2 × 伤害值；
///   进入“狂躁”状态。
/// - 狂躁状态下的伤害 +1 暂不实现，只保留标记。
/// - 每累计发动 5 次导管失去 1 点体力、退出狂躁的逻辑
///   放在 DaoGuanSkill 内统一处理。
/// </summary>
public sealed class JiKeSkill : SkillBase
{
    public override string Id => "JiKe";
    public override string DisplayName => "饥渴";

    public override bool IsLocked => true;
    public override bool IsActive => false;

    public override IEnumerator OnDamaged(
        General source,
        int amount,
        DamageType damageType)
    {
        if (Owner == null || Owner.isdeath) yield break;
        if (amount <= 0) yield break;

        DaoGuanSkill daoGuan =
            Owner.Skills != null
                ? Owner.Skills.Get<DaoGuanSkill>()
                : null;

        if (daoGuan == null) yield break;

        // “实际执行 2 × 伤害值”：
        // 受到 1 点伤害 +2 次，受到 2 点伤害 +4 次。
        daoGuan.OnDamagedByOther(amount);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：饥渴",
            Color.red,
            1.5f);

        yield return new WaitForSeconds(1.5f);
        yield break;
    }
}
