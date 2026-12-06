using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 界夏侯惇：刚烈。
///
/// 受到伤害后：
/// - 玩家可以先选择是否发动；
/// - 本次伤害为 X，则连续结算 X 次；
/// - 每次判定：
///   红色：伤害来源受到 1 点伤害；
///   黑色：界夏侯惇令伤害来源弃置一张牌。
///
/// 每一次完整结算结束后，才进入下一次。
/// </summary>
public sealed class GangLieSkill : SkillBase
{
    public override string Id => "GangLie";
    public override string DisplayName => "刚烈";

    public override bool IsActive => false;

    public override IEnumerator OnDamaged(
        General source,
        int amount,
        DamageType damageType)
    {
        if (Owner == null || Owner.isdeath) yield break;
        if (source == null || source.isdeath) yield break;
        if (amount <= 0) yield break;


        for (int i = 0; i < amount; i++)
        {
            bool activate = false;
            yield return AskActivate(value => activate = value);

            if (!activate) yield break;

            if (Owner == null || Owner.isdeath) yield break;
            if (source == null || source.isdeath) yield break;
            if (GameController.Instance != null &&
                GameController.Instance.IsGameOver)
                yield break;

            yield return ResolveOnce(source);
        }
    }

    private IEnumerator ResolveOnce(General source)
    {
        yield return new WaitForSeconds(0.5f);

        DisplayFlow.ScopeHandle scope =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(Owner)
                : null;

        yield return PanDingUI.Instance.SimpleJudge("刚烈");

        if (scope != null && DisplayFlow.Instance != null)
            DisplayFlow.Instance.EndScope(scope, 1.2f);

        CardButton result = PanDingUI.Instance.SimpleResult;
        if (result == null) yield break;

        bool red =
            result.huase == HuaSe.HongTao ||
            result.huase == HuaSe.FangKuai;

        bool black =
            result.huase == HuaSe.HeiTao ||
            result.huase == HuaSe.MeiHua;

        if (!red && !black) yield break;

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：刚烈",
            Color.green,
            1.2f);

        if (red)
        {
            source.TakeDamage(1, Owner, DamageType.Normal);
            yield return FlowGate.WaitForEffects(Owner);
            yield return new WaitForSeconds(1.2f);
            yield break;
        }

        // 黑色：界夏侯惇令伤害来源弃置一张牌。
        // 只是弃一张牌，不视为使用过河拆桥。
        if (!General.TargetHasAnyCard(source)) yield break;

        DisplayFlow.ScopeHandle displayScope =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(Owner)
                : null;

        ChouPaiPick pick = null;

        yield return new WaitForSeconds(0.5f);

        if (Owner == Mainmanager.manager.playerGeneral)
        {
            if (ChouPaiUI.Instance == null)
            {
                if (displayScope != null)
                    DisplayFlow.Instance.EndScope(displayScope, 0f);
                yield break;
            }

            ChouPaiUI.Instance.Show(source, new ChouPaiRequest
            {
                Title = "刚烈",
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
            // 夏侯惇是 AI：由夏侯惇选择伤害来源的牌。
            pick = Owner.ChooseAIChouPai(source);
        }

        if (pick != null)
        {
            yield return Owner.ApplyChouPai(
                "GuoHeChaiQiao",
                source,
                pick);
        }

        if (displayScope != null)
            DisplayFlow.Instance.EndScope(displayScope, 1.2f);

        ResponseFlow.SyncUI();
    }

    private IEnumerator AskActivate(Action<bool> result)
    {
        result?.Invoke(true);

        if (Owner != Mainmanager.manager.playerGeneral)
            yield break;

        if (SkillChooseUI.Instance == null)
            yield break;

        SkillChooseRequest request = new SkillChooseRequest
        {
            CenterText = "刚烈：是否发动？",
            MinSelect = 0,
            MaxSelect = 0,
            NoCancel = false
        };

        yield return SkillChooseUI.Instance.Ask(request);
        result?.Invoke(request.Confirmed);
    }
}
