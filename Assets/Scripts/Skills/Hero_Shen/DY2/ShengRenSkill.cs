using UnityEngine;

public sealed class ShengRenSkill : SkillBase
{
    public override string Id => "ShengRen";
    public override string DisplayName => "圣人";

    public override bool IsLocked => true;

    public override bool TryPreventDeath()
    {
        if (Owner == null || Owner.isdeath) return false;
        if (Owner.HPmax > 4) return false;

        Owner.HPmax += 1;
        Owner.Heal(Owner.HPmax - Owner.HPnow);
        Owner.ResetHp(Owner.HPmax);

        // 用 DrawCards，不要写死 SendPlayerCard：
        // 敌人拥有圣人时也能正确摸牌。
        Owner.DrawCards(Owner.HPmax);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname +
                "\"发动技能：圣人，增加1点体力上限并回满体力摸牌",
            Color.green,
            2f);

        return true;
    }
}
