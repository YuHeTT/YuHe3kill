using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 凶残：
/// 出牌阶段主动技，限 20 次。
///
/// 先失去 1 点体力；
/// 然后必须弃置 X 张牌（X = 目标已损体力）；
/// 最后对目标造成 1 点伤害。
///
/// 弃牌可以来自手牌或装备区：
/// 发动时先把装备移到手牌区，选完再恢复未选中的装备。
/// </summary>
public sealed class XiongCanSkill : SkillBase
{
    public override string Id => "XiongCan";
    public override string DisplayName => "凶残";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => 20;
    public override int AIPriority => 80;

    /// <summary>本局通过凶残造成的伤害点数，狂吠觉醒用。</summary>
    public int DamageDealt { get; private set; }

    private int usedThisPlayPhase;

    public override void OnGameStart()
    {
        DamageDealt = 0;
        usedThisPlayPhase = 0;
    }

    public override IEnumerator OnPlayPhaseStartAsync()
    {
        usedThisPlayPhase = 0;
        yield break;
    }

    public override bool CanActivate()
    {
        if (usedThisPlayPhase >= MaxUsesPerPlayPhase)
            return false;

        if (Owner == null || Owner.isdeath) return false;

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) return false;
        if (Owner.cardlistcontrol == null) return false;

        int lost = Mathf.Max(0, target.HPmax - target.HPnow);
        int total = CountOwnCards(Owner);

        // 玩家和 AI 都要求：总牌数 >= 对方已损体力。
        // 等于也可以。
        if (total < lost) return false;

        // AI 额外要求当前体力 > 1
        if (Owner != Mainmanager.manager.playerGeneral &&
            Owner.HPnow <= 1)
            return false;

        return true;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        target ??= Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;

        int lost = Mathf.Max(0, target.HPmax - target.HPnow);

        if (Owner != Mainmanager.manager.playerGeneral)
        {
            SkillTextUI.ShowText(
                SkillTextUI.AnchorOf(Owner),
                "\"" + Owner.endname + "\"发动技能：凶残",
                Color.red,
                1f);

            // AI 不弹 UI，直接按保留分从手牌/装备中选最该弃的。
            List<GameObject> aiDiscards =
                ChooseAIDiscards(Owner, lost);

            Owner.discard(aiDiscards);
        }
        else
        {
            // 玩家：装备区也参与选择，先临时移到手牌区。
            Dictionary<GameObject, GameObject> moved =
                SkillCardTransfer.MoveEquipmentToHand(Owner);

            SkillChooseRequest req = new SkillChooseRequest
            {
                PlayerText = "请弃置 " + lost + " 张牌",
                CenterText =
                    "确认：弃置 " + lost + " 张牌，然后造成1点伤害",
                MinSelect = lost,
                MaxSelect = lost,
                NoCancel = true
            };

            yield return SkillChooseUI.Instance.Ask(req);

            if (!req.Confirmed ||
                req.SelectedCards.Count != lost)
            {
                SkillCardTransfer.RestoreMovedEquipment(moved);
                yield break;
            }

            // 选中的装备要清掉装备槽显示件，再从手牌区弃置。
            for (int i = 0; i < req.SelectedCards.Count; i++)
            {
                GameObject card = req.SelectedCards[i];
                if (card == null) continue;

                if (moved.TryGetValue(card, out GameObject display))
                {
                    Owner.RemoveEquipmentCard(display);
                    moved.Remove(card);
                }
            }

            Owner.discard(req.SelectedCards);

            // 没被选中的装备恢复。
            SkillCardTransfer.RestoreMovedEquipment(moved);
        }

        yield return new WaitForSeconds(0.2f);
        // 先失去体力；可能进入濒死。
        Owner.LoseHP(1);
        yield return FlowGate.WaitForEffects();

        if (Owner.isdeath) yield break;
        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            yield break;

        yield return new WaitForSeconds(0.2f);
        // 伤害后的等待由 SkillHost.ActivateAI 的通用等待统一处理。
        target.TakeDamage(1, Owner, DamageType.Normal);

        DamageDealt += 1;
        usedThisPlayPhase += 1;
    }

    private static List<GameObject> ChooseAIDiscards(
        General owner,
        int count)
    {
        List<AIDiscardCandidate> candidates =
            new List<AIDiscardCandidate>();

        if (owner.cardlistcontrol != null)
        {
            Transform hand = owner.cardlistcontrol.transform;

            for (int i = 0; i < hand.childCount; i++)
            {
                GameObject card = hand.GetChild(i).gameObject;
                candidates.Add(new AIDiscardCandidate
                {
                    Card = card,
                    Display = null,
                    Score = GameAI.DiscardScore(card.name)
                });
            }
        }

        if (owner.equiplist != null)
        {
            for (int i = 0; i < owner.equiplist.Count; i++)
            {
                Transform slot = owner.equiplist[i].transform;
                if (slot.childCount == 0) continue;

                GameObject display = slot.GetChild(0).gameObject;
                EquipmentCard link = display.GetComponent<EquipmentCard>();
                if (link == null || link.handCard == null) continue;

                candidates.Add(new AIDiscardCandidate
                {
                    Card = link.handCard,
                    Display = display,
                    Score = GameAI.DiscardScore(link.handCard.name)
                });
            }
        }

        candidates.Sort((a, b) => a.Score.CompareTo(b.Score));

        List<GameObject> result = new List<GameObject>();

        for (int i = 0; i < candidates.Count && result.Count < count; i++)
        {
            AIDiscardCandidate pick = candidates[i];
            if (pick.Card == null) continue;

            if (pick.Display != null)
                owner.RemoveEquipmentCard(pick.Display);
            else
                pick.Card.transform.SetParent(null, false);

            result.Add(pick.Card);
        }

        return result;
    }

    private struct AIDiscardCandidate
    {
        public GameObject Card;
        public GameObject Display;
        public int Score;
    }

    private static int CountOwnCards(General owner)
    {
        int total = owner.cardlistcontrol != null
            ? owner.cardlistcontrol.transform.childCount
            : 0;

        if (owner.equiplist != null)
        {
            for (int i = 0; i < owner.equiplist.Count; i++)
            {
                Transform slot = owner.equiplist[i].transform;
                if (slot.childCount > 0) total++;
            }
        }

        return total;
    }
}
