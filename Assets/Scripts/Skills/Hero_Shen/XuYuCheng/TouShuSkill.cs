using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class TouShuSkill : SkillBase
{
    public override string Id => "TouShu";
    public override string DisplayName => "偷术";

    public override bool IsActive => false;

    public override IEnumerator OnOtherTurnStartAsync(General other)
    {
        if (Owner == null || Owner.isdeath) yield break;
        if (other == null || other.isdeath) yield break;
        if (!General.TargetHasAnyCard(other)) yield break;

        // AI 徐钰程：不弹“是否发动”，直接发动并显示敌方文字。
        if (Owner != Mainmanager.manager.playerGeneral)
        {
            SkillTextUI.ShowText(
                SkillTextAnchor.Enemy,
                "\"" + Owner.endname + "\"发动技能：偷术",
                Color.red,
                1f);

            yield return StealOneCardAsync(other, "偷术");
            yield break;
        }

        SkillChooseRequest req = new SkillChooseRequest
        {
            PlayerText = "是否发动偷术？",
            CenterText =
                "确认：获得对方一张牌\n取消：不发动",
            MinSelect = 0,
            MaxSelect = 0
        };

        yield return SkillChooseUI.Instance.Ask(req);

        if (!req.Confirmed) yield break;

        yield return StealOneCardAsync(other, "偷术");
    }

    /// <summary>
    /// 偷术专用：选牌 + 获得。
    /// 放在偷术脚本里，避免 General 承担具体技能语义。
    /// </summary>
    private IEnumerator StealOneCardAsync(
        General target,
        string title)
    {
        if (!General.TargetHasAnyCard(target)) yield break;

        ChouPaiPick pick = null;

        // 目标 AI：玩家操作徐钰程，弹选牌 UI。
        // 目标玩家：AI 徐钰程自动选牌，不弹 UI。
        if (target != Mainmanager.manager.playerGeneral)
        {
            ChouPaiUI.Instance.Show(target, new ChouPaiRequest
            {
                Title = title,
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
            // 目标玩家：AI 徐钰程自动选牌，优先装备。
            pick = Owner.ChooseAIChouPai(target);
        }

        if (pick != null)
            yield return Owner.ApplyChouPai(
                "ShunShouQianYang",
                target,
                pick);

        ResponseFlow.SyncUI();
    }
}
