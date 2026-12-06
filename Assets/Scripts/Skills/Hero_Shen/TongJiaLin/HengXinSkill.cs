using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 仝家霖：恒心。
///
/// 出牌阶段限一次：
/// 与一名其他角色拼点；
/// 若你赢，获得其所有手牌，其摸一张牌；
/// 若你没赢，可以再次对其发动此技能。
///
/// “没赢再发动”在一次技能结算内部连续处理：
/// 失败 → 弹确认框 → 确认后立即再次拼点。
/// 不再把技能按钮刷新成“可再次发动”。
/// </summary>
public sealed class HengXinSkill : SkillBase
{
    public override string Id => "HengXin";
    public override string DisplayName => "恒心";

    public override bool IsActive => true;
    public override int MaxUsesPerPlayPhase => 1;
    public override int AIPriority => 80;

    private bool usedThisPlayPhase;
    private bool wonThisPlayPhase;

    public override void OnGameStart()
    {
        usedThisPlayPhase = false;
        wonThisPlayPhase = false;
    }

    public override IEnumerator OnPlayPhaseStartAsync()
    {
        usedThisPlayPhase = false;
        wonThisPlayPhase = false;
        yield break;
    }

    public override bool CanActivate()
    {
        if (Owner == null || Owner.isdeath) return false;
        if (Owner.cardlistcontrol == null) return false;
        if (usedThisPlayPhase || wonThisPlayPhase) return false;

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) return false;
        if (target.cardlistcontrol == null) return false;
        if (target.cardlistcontrol.transform.childCount == 0)
            return false;
        if (Owner.cardlistcontrol.transform.childCount == 0)
            return false;

        return true;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        target ??= Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;

        usedThisPlayPhase = true;

        for (int guard = 0; guard < 20; guard++)
        {
            if (Owner == null || Owner.isdeath) yield break;
            if (target == null || target.isdeath) yield break;
            if (Owner.cardlistcontrol == null ||
                target.cardlistcontrol == null)
                yield break;
            if (Owner.cardlistcontrol.transform.childCount == 0)
                yield break;
            if (target.cardlistcontrol.transform.childCount == 0)
                yield break;

            PindianResult result = new PindianResult();
            yield return PindianFlow.Ask(
                new PindianRequest
                {
                    Source = Owner,
                    Target = target,
                    Reason = "恒心"
                },
                result);

            if (result.Canceled) yield break;

            if (result.SourceWon)
            {
                wonThisPlayPhase = true;

                SkillTextUI.ShowText(
                    SkillTextUI.AnchorOf(Owner),
                    "\"" + Owner.endname + "\"发动技能：恒心，拼点赢",
                    Color.cyan,
                    1.4f);

                yield return GainAllHand(target);
                target.DrawCards(1);
                yield return new WaitForSeconds(0.6f);
                yield break;
            }

            // 没赢（含平局）：询问是否连续再次发动。
            bool again = false;
            yield return AskYesNo(
                "恒心没赢，是否再次对其发动？",
                value => again = value);

            if (!again) yield break;
        }
    }

    private IEnumerator GainAllHand(General target)
    {
        if (target == null || target.cardlistcontrol == null)
            yield break;

        Transform hand = target.cardlistcontrol.transform;

        while (hand.childCount > 0)
        {
            GameObject card = hand.GetChild(0).gameObject;
            card.transform.SetParent(null, false);
            Owner.ReceiveCard(card);
            yield return null;
        }
    }

    private IEnumerator AskYesNo(string text, Action<bool> result)
    {
        General player = Mainmanager.manager != null
            ? Mainmanager.manager.playerGeneral
            : null;

        if (Owner != player || SkillChooseUI.Instance == null)
        {
            result?.Invoke(true);
            yield break;
        }

        SkillChooseRequest request = new SkillChooseRequest
        {
            CenterText = text,
            MinSelect = 0,
            MaxSelect = 0,
            NoCancel = false
        };

        yield return SkillChooseUI.Instance.Ask(request);
        result?.Invoke(request.Confirmed);
    }
}
