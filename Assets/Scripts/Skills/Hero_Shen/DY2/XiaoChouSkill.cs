using System.Collections;
using UnityEngine;

public sealed class XiaoChouSkill : SkillBase
{
    public override string Id => "XiaoChou";
    public override string DisplayName => "小丑";

    public override bool IsLocked => true;

    // P3 补：令对手获得腰斩。
    // 这里先保留入口，P2 不调用 Grant。
    public override void OnGameStart()
    {
        if (Owner == null) return;

        General opponent = Owner.GetOpponent();
        if (opponent == null || opponent.Skills == null) return;
        if (opponent.Skills.Find("YaoZhan") != null) return;

        opponent.Skills.Grant(new YaoZhanSkill());
    }

    public override IEnumerator OnCardCanceled(string cardId)
    {
        yield return Play();
    }

    public override IEnumerator OnCardDodged(
        string cardId,
        General target)
    {
        yield return Play();
    }

    private IEnumerator Play()
    {
        if (Owner == null || Owner.isdeath) yield break;

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname +
                "\"发动技能：小丑，失去1点体力",
            Color.red,
            1.2f);

        // 当前 DY2 行为：掉 1 点体力，不进入伤害结算。
        Owner.LoseHP(1);

        // 可能进入濒死；先等桃/酒/死亡结束。
        // 文本由 SkillTextUI 自己计时隐藏，不在这里等。
        yield return FlowGate.WaitForEffects();
    }
}
