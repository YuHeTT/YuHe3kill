using System.Collections;
using UnityEngine;

/// <summary>
/// 狂吠：觉醒技。
///
/// 结束阶段检查：郑艳林通过凶残累计造成 >= 3 点伤害时觉醒。
/// 本阶段只展示文字，并失去狗威、狂吠。
/// </summary>
public sealed class KuangFeiSkill : SkillBase
{
    public override string Id => "KuangFei";
    public override string DisplayName => "狂吠";

    public override bool IsAwakening => true;
    public override bool IsActive => false;

    private bool awakened;

    public override void OnGameStart()
    {
        awakened = false;
    }

    public override IEnumerator OnTurnEndAsync()
    {
        if (awakened) yield break;
        if (Owner == null || Owner.isdeath) yield break;

        XiongCanSkill xiongCan = Owner.Skills.Get<XiongCanSkill>();
        if (xiongCan == null) yield break;
        if (xiongCan.DamageDealt < 3) yield break;

        awakened = true;

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动觉醒技能：狂吠",
            Color.yellow,
            2.5f);

        while (Owner.HPnow <= Owner.HPmax / 2) 
        {
            Owner.LoseHPmax(1);
            Owner.Heal(2);
        }

        yield return new WaitForSeconds(0.5f);

        // SkillHost.OnTurnEndAsync 使用快照遍历，允许在这里直接移除。
        Owner.Skills.Remove("GouWei");
        Owner.Skills.Remove("KuangFei");

        // 觉醒后获得狂躁、乱吠。
        Owner.Skills.Add(new KuangZaoSkill());
        Owner.Skills.Add(new LuanFeiSkill());
    }
}
