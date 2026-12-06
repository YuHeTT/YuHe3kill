using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class GouWeiSkill : SkillBase
{
    public override string Id => "GouWei";
    public override string DisplayName => "狗威";

    public override bool IsActive => false;

    public override IEnumerator OnTurnStartAsync()
    {
        if (Owner == null || Owner.isdeath) yield break;

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;

        if (Owner == Mainmanager.manager.playerGeneral)
        {
            // 玩家选择是否发动
            SkillChooseRequest req = new SkillChooseRequest
            {
                PlayerText = "是否发动狗威？",
                CenterText = "确认：令对手交出一张牌或受到1点伤害\n取消：不发动",
                MinSelect = 0,
                MaxSelect = 0
            };

            yield return SkillChooseUI.Instance.Ask(req);

            if (!req.Confirmed) yield break;

            // 目标是 AI：默认受到伤害
            target.TakeDamage(1, Owner, DamageType.Normal);
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        // AI 郑艳林对玩家：玩家选择给牌或受伤
        Dictionary<GameObject, GameObject> moved =
            SkillCardTransfer.MoveEquipmentToHand(target);

        SkillChooseRequest choose = new SkillChooseRequest
        {
            PlayerText = "请选择一张牌交给郑艳林，或取消受到1点伤害",
            CenterText = "确认：交出一张牌\n取消：受到1点伤害",
            EnemyText="郑艳林发动技能\"狗威\"",
            MinSelect = 1,
            MaxSelect = 1
        };

        yield return SkillChooseUI.Instance.Ask(choose);

        if (choose.Confirmed && choose.SelectedCards.Count == 1)
        {
            GameObject card = choose.SelectedCards[0];

            // 选中的是装备：先清装备槽，再交给郑艳林。
            if (moved != null &&
                moved.TryGetValue(card, out GameObject display))
            {
                target.RemoveEquipmentCard(display);
                moved.Remove(card);
            }

            card.transform.SetParent(null, false);
            Owner.ReceiveCard(card);
            SkillCardTransfer.RestoreMovedEquipment(moved);
        }
        else
        {
            SkillCardTransfer.RestoreMovedEquipment(moved);
            target.TakeDamage(1, Owner, DamageType.Normal);
            yield return FlowGate.WaitForEffects();
        }
    }
}
