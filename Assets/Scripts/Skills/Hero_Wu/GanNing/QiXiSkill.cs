using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 标甘宁：奇袭。
/// 将一张黑色手牌当【过河拆桥】使用。
/// </summary>
public sealed class QiXiSkill : SkillBase
{
    public override string Id => "QiXi";
    public override string DisplayName => "奇袭";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => -1;
    public override int AIPriority => 55;

    public override bool CanActivate()
    {
        if (Owner == null || Owner.isdeath) return false;
        if (Owner.cardlistcontrol == null) return false;

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) return false;
        if (!General.TargetHasAnyCard(target)) return false;

        return FindBlackCard(Owner) != null;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        target ??= Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;

        GameObject cost = null;

        if (Owner != Mainmanager.manager.playerGeneral)
        {
            cost = FindBlackCard(Owner);
            if (cost == null) yield break;
        }
        else
        {
            SkillChooseRequest req = new SkillChooseRequest
            {
                PlayerText = "请选择一张黑色手牌作为奇袭",
                CenterText = "奇袭：黑色手牌当【过河拆桥】",
                MinSelect = 1,
                MaxSelect = 1
            };

            yield return SkillChooseUI.Instance.Ask(req);

            if (!req.Confirmed || req.SelectedCards.Count != 1)
                yield break;

            cost = req.SelectedCards[0];
            if (!IsBlack(cost))
            {
                SkillTextUI.ShowText(
                    SkillTextAnchor.Center,
                    "奇袭只能使用黑色手牌",
                    Color.yellow,
                    1.5f);
                yield break;
            }
        }

        CardUseContext context = CardUseContext.FromCard(
            Owner,
            cost,
            "GuoHeChaiQiao",
            CardUsage.Use,
            CardUseForm.Transformed);

        context.TagSource =
            CardController.Instance.FindCard("GuoHeChaiQiao");
        context.Targets.Add(target);

        yield return Owner.UseCardAsync(context);
    }

    private static GameObject FindBlackCard(General owner)
    {
        Transform hand = owner.cardlistcontrol.transform;
        GameObject best = null;
        int bestScore = int.MaxValue;

        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject card = hand.GetChild(i).gameObject;
            if (!IsBlack(card)) continue;

            int score = GameAI.DiscardScore(card.name);
            if (score < bestScore)
            {
                best = card;
                bestScore = score;
            }
        }

        return best;
    }

    private static bool IsBlack(GameObject card)
    {
        if (card == null) return false;

        CardButton button = card.GetComponent<CardButton>();
        if (button == null) return false;

        return button.huase == HuaSe.HeiTao ||
               button.huase == HuaSe.MeiHua;
    }
}


