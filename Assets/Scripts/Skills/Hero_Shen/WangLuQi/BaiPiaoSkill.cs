using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 王璐琦：白嫖。
///
/// 出牌阶段开始时：
/// 1. 可以获得一名其他角色的一张牌；
/// 2. 结算后若其手牌数大于你，可以再获得其一张牌。
///
/// 复用现有 ChouPaiUI / ApplyChouPai("ShunShouQianYang")，
/// 不新增抽牌/获得牌底层逻辑。
/// </summary>
public sealed class BaiPiaoSkill : SkillBase
{
    public override string Id => "BaiPiao";
    public override string DisplayName => "白嫖";

    public override bool IsActive => false;

    public override IEnumerator OnPlayPhaseStartAsync()
    {
        if (Owner == null || Owner.isdeath) yield break;

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;
        if (!General.TargetHasAnyCard(target)) yield break;

        bool use = false;
        yield return AskYesNo(
            "白嫖：是否获得目标一张牌？",
            value => use = value);

        if (!use) yield break;

        yield return StealOne(target);

        if (Owner != Mainmanager.manager.playerGeneral) 
        {
            SkillTextUI.ShowText(
                SkillTextUI.AnchorOf(Owner),
                "\"" + Owner.endname + "\"发动技能：白嫖，获得一张牌",
                Color.yellow,
                1.2f);
            yield return new WaitForSeconds(1.2f);
        }

        if (target == null || target.isdeath) yield break;
        if (!General.TargetHasAnyCard(target)) yield break;

        int targetHand = HandCount(target);
        int ownerHand = HandCount(Owner);

        if (targetHand <= ownerHand) yield break;

        bool again = false;
        yield return AskYesNo(
            "白嫖：目标手牌数大于你，是否再获得其一张牌？",
            value => again = value);

        if (!again) yield break;

        yield return StealOne(target);

        if (Owner != Mainmanager.manager.playerGeneral)
        {
            SkillTextUI.ShowText(
                SkillTextUI.AnchorOf(Owner),
                "\"" + Owner.endname + "\"再次发动技能：白嫖，获得一张牌",
                Color.yellow,
                1.2f);
            yield return new WaitForSeconds(1.2f);
        }
    }

    private IEnumerator StealOne(General target)
    {
        if (target == null || target.isdeath) yield break;
        if (!General.TargetHasAnyCard(target)) yield break;

        ChouPaiPick pick = null;

        if (Owner == Mainmanager.manager.playerGeneral &&
            ChouPaiUI.Instance != null)
        {
            ChouPaiUI.Instance.Show(target, new ChouPaiRequest
            {
                Title = "白嫖",
                AllowHand = true,
                AllowEquip = true,
                AllowJudgment = true,
                MinCount = 1,
                MaxCount = 1
            });

            yield return new WaitUntil(
                () => ChouPaiUI.Instance.Confirmed);

            if (ChouPaiUI.Instance.Choices.Count > 0)
                pick = ChouPaiUI.Instance.Choices[0];

            ChouPaiUI.Instance.Hide();
        }
        else
        {
            pick = Owner.ChooseAIChouPai(target);
        }

        if (pick != null)
            yield return Owner.ApplyChouPai(
                "ShunShouQianYang",
                target,
                pick);

        ResponseFlow.SyncUI();
    }

    private static int HandCount(General who)
    {
        if (who == null || who.cardlistcontrol == null)
            return 0;

        return who.cardlistcontrol.transform.childCount;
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
