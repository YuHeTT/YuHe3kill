using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 界孙权：制衡。
///
/// 出牌阶段限一次：
/// - 弃置任意张手牌或装备牌；
/// - 摸等量牌；
/// - 如果弃置了全部手牌，额外摸一张。
/// </summary>
public sealed class ZhiHengSkill : SkillBase
{
    public override string Id => "ZhiHeng";
    public override string DisplayName => "制衡";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => 1;
    public override int AIPriority => 70;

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
        if (Owner.cardlistcontrol == null) return false;

        return CountCards(Owner) > 0;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        int handBefore = Owner.cardlistcontrol.transform.childCount;

        // 记录原始手牌，供 AI 分支使用。
        List<GameObject> handCards = new List<GameObject>();
        Transform hand = Owner.cardlistcontrol.transform;

        for (int i = 0; i < hand.childCount; i++)
            handCards.Add(hand.GetChild(i).gameObject);

        // 玩家可以选择装备牌：先把装备移到手牌区。
        Dictionary<GameObject, GameObject> moved =
            SkillCardTransfer.MoveEquipmentToHand(Owner);

        if (Owner != Mainmanager.manager.playerGeneral)
        {
            if (handBefore <= 0)
            {
                SkillCardTransfer.RestoreMovedEquipment(moved);
                yield break;
            }

            Owner.discard(handCards);

            // AI 不弃装备，移动过的装备必须恢复，不能留在手牌区。
            SkillCardTransfer.RestoreMovedEquipment(moved);

            // AI 弃置全部手牌，额外摸一张。
            Owner.DrawCards(handBefore + 1);

            usedThisPlayPhase = true;
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        int total = CountCards(Owner);

        SkillChooseRequest req = new SkillChooseRequest
        {
            PlayerText = "请选择要制衡的牌",
            CenterText =
                "制衡：弃置任意张手牌/装备，摸等量牌\n" +
                "弃置全部手牌时额外摸一张",
            MinSelect = 1,
            MaxSelect = total
        };

        yield return SkillChooseUI.Instance.Ask(req);

        if (!req.Confirmed || req.SelectedCards.Count == 0)
        {
            SkillCardTransfer.RestoreMovedEquipment(moved);
            yield break;
        }

        int selectedHand = 0;

        for (int i = 0; i < req.SelectedCards.Count; i++)
        {
            GameObject card = req.SelectedCards[i];
            if (card == null) continue;

            if (moved != null && moved.TryGetValue(card, out GameObject display))
            {
                Owner.RemoveEquipmentCard(display);
                moved.Remove(card);
            }
            else
            {
                selectedHand++;
            }
        }

        bool allHand =
            handBefore > 0 &&
            selectedHand >= handBefore;

        Owner.discard(req.SelectedCards);
        SkillCardTransfer.RestoreMovedEquipment(moved);

        int draw = req.SelectedCards.Count + (allHand ? 1 : 0);
        Owner.DrawCards(draw);

        usedThisPlayPhase = true;

        yield return FlowGate.WaitForEffects();
    }

    private static int CountCards(General owner)
    {
        int total = owner.cardlistcontrol != null
            ? owner.cardlistcontrol.transform.childCount
            : 0;

        if (owner.equiplist != null)
        {
            for (int i = 0; i < owner.equiplist.Count; i++)
            {
                if (owner.equiplist[i].transform.childCount > 0)
                    total++;
            }
        }

        return total;
    }
}
