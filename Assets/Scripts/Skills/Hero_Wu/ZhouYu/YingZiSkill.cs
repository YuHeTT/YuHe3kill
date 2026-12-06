using UnityEngine;

public sealed class YingZiSkill : SkillBase
{
    public override string Id => "YingZi";
    public override string DisplayName => "英姿";

    public override bool IsLocked => true;
    public override bool IsGlobal => true;

    public override int ModifyDrawCount(int count)
    {
        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + (Owner != null ? Owner.endname : "周瑜") +
                "\"发动技能：英姿",
            Color.green,
            1f);
        return count + 2;
    }

    public override int ModifyHandLimit(int limit)
    {
        // 界周瑜：手牌上限 = 体力上限
        return Owner != null ? Owner.HPmax : limit;
    }
}
