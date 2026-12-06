using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class YaoZhanSkill : SkillBase
{
    public override string Id => "YaoZhan";
    public override string DisplayName => "腰斩";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => 1;
    public override int AIPriority => 100;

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
        if (Owner.cardlistcontrol == null) return false;

        // 腰斩必须一次弃 need 张；手牌不足不能发动。
        int need = Mathf.Max(target.HPnow, 2);
        return Owner.cardlistcontrol.transform.childCount >= need;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        target ??= Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;

        if (Owner == Mainmanager.manager.playerGeneral)
            yield return ActivatePlayer(target);
        else
            yield return ActivateAI(target);
    }

    private IEnumerator ActivatePlayer(General target)
    {
        int need = Mathf.Max(target.HPnow, 2);

        SkillChooseRequest req = new SkillChooseRequest
        {
            PlayerText =
                "请弃置 " + need + " 张牌",
            CenterText = "确认执行腰斩 / 取消",
            MinSelect = need,
            MaxSelect = need
        };

        yield return SkillChooseUI.Instance.Ask(req);

        if (!req.Confirmed) yield break;
        if (req.SelectedCards.Count != need) yield break;

        usedThisPlayPhase = true;

        Owner.discard(req.SelectedCards);

        SkillTextUI.ShowText(
            SkillTextAnchor.Player,
            "\"" + Owner.endname + "\"发动技能：腰斩，斩杀\"" +
                target.endname + "\"",
            Color.red,
            2.4f);

        if (DyingFlow.Instance != null)
            DyingFlow.Instance.Finish(target, true);

        yield return new WaitForSeconds(2.4f);
    }

    private IEnumerator ActivateAI(General target)
    {
        int need = Mathf.Max(target.HPnow, 2);

        if (Owner.cardlistcontrol == null ||
            Owner.cardlistcontrol.transform.childCount < need)
            yield break;

        usedThisPlayPhase = true;

        List<GameObject> cards = GameAI.TakeDiscards(Owner, need);

        if (cards.Count < need)
        {
            // 不应发生；如果发生，不吞牌、不斩杀。
            Debug.LogWarning(
                "[YaoZhan] 实际弃牌数不足：" +
                cards.Count + "/" + need, Owner);

            Owner.discard(cards);
            yield break;
        }

        Owner.discard(cards);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：腰斩，斩杀\"" +
                target.endname + "\"",
            Color.red,
            2.4f);

        // 腰斩直接斩杀，不走桃/酒；圣人仍可阻止
        if (DyingFlow.Instance != null)
            DyingFlow.Instance.Finish(target, true);

        yield return new WaitForSeconds(2.4f);
    }
}
