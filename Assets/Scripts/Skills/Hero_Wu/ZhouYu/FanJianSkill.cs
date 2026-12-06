using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class FanJianSkill : SkillBase
{
    public override string Id => "FanJian";
    public override string DisplayName => "反间";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => 1;
    public override int AIPriority => 60;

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

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) return false;

        return Owner.cardlistcontrol != null &&
               Owner.cardlistcontrol.transform.childCount > 0;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        target ??= Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;

        if (Owner == Mainmanager.manager.playerGeneral)
            yield return PlayerUse(target);
        else
            yield return EnemyUse(target);
    }

    // 玩家使用：先选一张手牌交给敌方
    private IEnumerator PlayerUse(General target)
    {
        SkillChooseRequest select = new SkillChooseRequest
        {
            PlayerText = "请选择一张手牌交给敌方",
            MinSelect = 1,
            MaxSelect = 1
        };

        yield return SkillChooseUI.Instance.Ask(select);

        if (!select.Confirmed || select.SelectedCards.Count != 1)
            yield break;

        usedThisPlayPhase = true;

        GameObject card = select.SelectedCards[0];
        HuaSe suit = card.GetComponent<CardButton>().huase;

        card.transform.SetParent(null, false);
        target.ReceiveCard(card);

        // 交出的牌本身就是同花色，两个选项都合法。
        // P4 的敌方 AI 默认选择确认弃牌。
        yield return DiscardAllSameSuit(target, suit, true);
    }

    // 敌方使用：AI 展示一张，玩家二选一
    private IEnumerator EnemyUse(General target)
    {
        List<GameObject> cards = GameAI.TakeDiscards(Owner, 1);
        if (cards.Count == 0) yield break;

        usedThisPlayPhase = true;

        GameObject given = cards[0];
        HuaSe suit = given.GetComponent<CardButton>().huase;

        target.ReceiveCard(given);

        SkillTextUI.ShowText(
            SkillTextAnchor.Enemy,
            "\"" + Owner.endname + "\"发动技能：反间",
            Color.red,
            0f);

        // 像贯石斧一样把装备移到手牌区，方便玩家观察花色。
        Dictionary<GameObject, GameObject> moved =
            SkillCardTransfer.MoveEquipmentToHand(target);

        SkillChooseRequest choose = new SkillChooseRequest
        {
            CenterText =
                "确认：弃置所有同花色牌（含装备）\n" +
                "取消：失去 1 点体力",
            MinSelect = 0,
            MaxSelect = 0
        };

        yield return SkillChooseUI.Instance.Ask(choose);

        if (choose.Confirmed)
        {
            yield return DiscardAllSameSuit(target, suit, true, moved);
            SkillCardTransfer.RestoreMovedEquipment(moved);
        }
        else
        {
            SkillCardTransfer.RestoreMovedEquipment(moved);
            target.LoseHP(1);
        }
    }

    private static IEnumerator DiscardAllSameSuit(
        General target,
        HuaSe suit,
        bool includeEquip,
        Dictionary<GameObject, GameObject> moved = null)
    {
        List<GameObject> discard = new List<GameObject>();

        if (target.cardlistcontrol != null)
        {
            for (int i = target.cardlistcontrol.transform.childCount - 1;
                 i >= 0; i--)
            {
                GameObject go = target.cardlistcontrol
                    .transform.GetChild(i).gameObject;
                CardButton card = go.GetComponent<CardButton>();

                if (card != null && card.huase == suit)
                {
                    // 从装备槽移过来的牌：一并清掉装备槽显示件。
                    if (moved != null &&
                        moved.TryGetValue(go, out GameObject display))
                    {
                        target.RemoveEquipmentCard(display);
                        moved.Remove(go);
                    }

                    go.transform.SetParent(null, false);
                    discard.Add(go);
                }
            }
        }

        if (includeEquip && target.equiplist != null)
        {
            for (int i = 0; i < target.equiplist.Count; i++)
            {
                Transform slot = target.equiplist[i].transform;
                if (slot.childCount == 0) continue;

                GameObject display = slot.GetChild(0).gameObject;

                // 已经移到手牌区的装备由 moved 处理，避免重复。
                if (moved != null && moved.ContainsValue(display))
                    continue;

                // 装备槽里的 display 通常没有 CardButton；
                // 花色保存在它链接的实际 handCard 上。
                EquipmentCard link = display.GetComponent<EquipmentCard>();
                GameObject sourceCard = link != null
                    ? link.handCard
                    : null;

                CardButton card = sourceCard != null
                    ? sourceCard.GetComponent<CardButton>()
                    : display.GetComponent<CardButton>();

                if (card != null && card.huase == suit)
                {
                    GameObject removed =
                        target.RemoveEquipmentCard(display);

                    if (removed != null)
                        discard.Add(removed);
                }
            }
        }

        target.discard(discard);
        yield return FlowGate.WaitForEffects();
    }
}
