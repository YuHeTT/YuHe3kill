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

        if (Owner != Mainmanager.manager.playerGeneral)
        {
            GameObject cost = FindBlackCard(Owner);
            if (cost == null) yield break;

            // 实体牌作为过河拆桥的牌源，meta 必须在移牌前生成。
            CardMeta aiMeta = CardMeta.FromCard(
                cost, "GuoHeChaiQiao", Owner);

            cost.transform.SetParent(null, false);
            Owner.discard(new List<GameObject> { cost });

            ChouPaiPick pick = Owner.ChooseAIChouPai(target);

            DisplayFlow.ScopeHandle scope =
                DisplayFlow.Instance != null
                    ? DisplayFlow.Instance.BeginScope(Owner)
                    : null;

            if (target.Skills != null)
                yield return target.Skills.OnBecomingCardTarget(aiMeta);

            if (pick != null)
            {
                yield return Owner.ApplyChouPai(
                    "GuoHeChaiQiao",
                    target,
                    pick);
            }

            if (scope != null)
                DisplayFlow.Instance.EndScope(scope, 1.2f);

            yield return FlowGate.WaitForEffects();
            yield break;
        }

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

        GameObject costCard = req.SelectedCards[0];
        if (!IsBlack(costCard))
        {
            SkillTextUI.ShowText(
                SkillTextAnchor.Center,
                "奇袭只能使用黑色手牌",
                Color.yellow,
                1.5f);
            yield break;
        }

        costCard.transform.SetParent(null, false);
        Owner.discard(new List<GameObject> { costCard });

        // 虚拟【过河拆桥】也携带实体牌 meta，
        // 这样目标成为牌目标时的技能可以正常触发。
        CardMeta meta = CardMeta.FromCard(
            costCard, "GuoHeChaiQiao", Owner);

        DisplayFlow.ScopeHandle displayScope =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(Owner)
                : null;

        if (target.Skills != null)
            yield return target.Skills.OnBecomingCardTarget(meta);

        if (ChouPaiUI.Instance == null)
        {
            if (displayScope != null)
                DisplayFlow.Instance.EndScope(displayScope, 0f);
            yield break;
        }

        ChouPaiUI.Instance.Show(target, new ChouPaiRequest
        {
            Title = "奇袭",
            AllowHand = true,
            AllowEquip = true,
            AllowJudgment = true,
            MinCount = 1,
            MaxCount = 1
        });

        yield return new WaitUntil(
            () => ChouPaiUI.Instance.Confirmed);

        if (ChouPaiUI.Instance.Choices.Count > 0)
        {
            yield return Owner.ApplyChouPai(
                "GuoHeChaiQiao",
                target,
                ChouPaiUI.Instance.Choices[0]);
        }

        ChouPaiUI.Instance.Hide();

        if (displayScope != null)
            DisplayFlow.Instance.EndScope(displayScope, 1.2f);

        ResponseFlow.SyncUI();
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


