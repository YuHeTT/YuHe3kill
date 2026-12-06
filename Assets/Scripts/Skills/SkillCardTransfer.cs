using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 技能共用的“装备移到手牌区”工具。
///
/// 反间、狗威都需要让玩家从手牌/装备中选牌：
/// 先把装备槽里的 handCard 临时移到手牌区，
/// 选完后再把未选中的装备恢复。
/// </summary>
public static class SkillCardTransfer
{
    public static Dictionary<GameObject, GameObject> MoveEquipmentToHand(
        General target)
    {
        Dictionary<GameObject, GameObject> moved =
            new Dictionary<GameObject, GameObject>();

        if (target == null ||
            target.cardlistcontrol == null ||
            target.equiplist == null)
            return moved;

        Transform hand = target.cardlistcontrol.transform;

        for (int i = 0; i < target.equiplist.Count; i++)
        {
            Transform slot = target.equiplist[i].transform;
            if (slot.childCount == 0) continue;

            GameObject display = slot.GetChild(0).gameObject;
            EquipmentCard link = display.GetComponent<EquipmentCard>();

            if (link == null || link.handCard == null) continue;

            GameObject card = link.handCard;
            card.SetActive(true);
            card.transform.SetParent(hand, false);

            CardFace face = card.GetComponent<CardFace>();
            if (face != null) face.ShowFront();

            CardButton button = card.GetComponent<CardButton>();
            if (button != null) button.EnableForHand();

            moved[card] = display;
        }

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();

        return moved;
    }

    public static void RestoreMovedEquipment(
        Dictionary<GameObject, GameObject> moved)
    {
        if (moved == null || moved.Count == 0) return;

        foreach (KeyValuePair<GameObject, GameObject> pair in moved)
        {
            if (pair.Key != null && CardController.Instance != null)
                CardController.Instance.HideEquippedCard(pair.Key);
        }

        moved.Clear();

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();
    }
}
