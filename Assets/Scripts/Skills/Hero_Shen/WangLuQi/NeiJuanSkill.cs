using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 王璐琦：内卷。
///
/// 原效果：
/// - 出牌阶段没有使用牌指定其他角色；
/// - 跳过弃牌阶段并获得一层“卷”。
///
/// 觉醒后的“修改·内卷”：
/// - 有角色进入濒死时，可以减 1 点体力上限并获得 1 层卷；
/// - 自己结束阶段若没有卷，可以失去 1 点体力并获得 1 层卷。
/// </summary>
public sealed class NeiJuanSkill : SkillBase
{
    public override string Id => "NeiJuan";
    public override string DisplayName => "内卷";

    public override bool IsActive => false;

    private bool usedCardOnOther;
    private bool skippedThisTurn;
    private int juan;

    /// <summary>是否已经由封神修改。</summary>
    private bool modified;

    public int JuanCount => juan;

    public override void OnGameStart()
    {
        usedCardOnOther = false;
        skippedThisTurn = false;
        modified = false;
        juan = 0;
        RefreshSign();
    }

    /// <summary>封神觉醒后调用。</summary>
    public void EnableModified()
    {
        modified = true;
    }

    /// <summary>
    /// 回合开始就重置内卷记录。
    ///
    /// 不能只在 OnPlayPhaseStartAsync 重置：
    /// 乐不思蜀会跳过整个出牌阶段，导致该钩子不执行，
    /// 上一回合的 skippedThisTurn / usedCardOnOther 会残留。
    /// </summary>
    public override IEnumerator OnTurnStartAsync()
    {
        usedCardOnOther = false;
        skippedThisTurn = false;
        RefreshSign();
        yield break;
    }

    public override IEnumerator OnPlayPhaseStartAsync()
    {
        usedCardOnOther = false;
        skippedThisTurn = false;
        RefreshSign();
        yield break;
    }

    /// <summary>
    /// 使用牌钩子：只记录“本出牌阶段是否指定过其他角色”。
    /// 具体目标判断由 CardTargetRules 统一提供。
    /// </summary>
    public override void OnUseCard(CardMeta meta)
    {
        if (Owner == null || Owner.isdeath) return;
        if (!Owner.IsOwnPlayPhase()) return;
        if (!CardTargetRules.TargetsOther(meta.Id)) return;

        usedCardOnOther = true;
    }

    /// <summary>
    /// 弃牌阶段开始查询。
    /// 返回 true 时控制器直接进入结束阶段。
    /// </summary>
    public override bool ShouldSkipDiscardPhase()
    {
        if (Owner == null || Owner.isdeath) return false;
        if (usedCardOnOther) return false;

        if (!skippedThisTurn)
        {
            skippedThisTurn = true;
            juan++;
            RefreshSign();

            SkillTextUI.ShowText(
                SkillTextUI.AnchorOf(Owner),
                "\"" + Owner.endname + "\"发动技能：内卷，跳过弃牌阶段",
                Color.green,
                1.2f);
        }

        return true;
    }

    /// <summary>神谕消耗一层“卷”。</summary>
    public bool TryConsumeJuan()
    {
        if (juan <= 0) return false;

        juan--;
        RefreshSign();
        return true;
    }

    /// <summary>自己进入濒死：修改·内卷。</summary>
    public override IEnumerator OnDying()
    {
        yield return AskLoseMaxForJuan();
    }

    /// <summary>其他角色进入濒死：修改·内卷。</summary>
    public override IEnumerator OnOtherDyingAsync(General other)
    {
        yield return AskLoseMaxForJuan();
    }

    /// <summary>自己结束阶段：没有卷时失去 1 点体力换 1 层卷。</summary>
    public override IEnumerator OnTurnEndAsync()
    {
        if (!modified) yield break;
        if (Owner == null || Owner.isdeath) yield break;
        if (juan > 0) yield break;

        bool use = false;
        yield return AskYesNo(
            "修改·内卷：是否失去1点体力并获得1层卷？",
            value => use = value);

        if (!use || Owner == null || Owner.isdeath) yield break;

        Owner.LoseHP(1);
        yield return FlowGate.WaitForEffects();

        if (Owner != null && !Owner.isdeath)
        {
            juan++;
            RefreshSign();
        }
    }

    private IEnumerator AskLoseMaxForJuan()
    {
        if (!modified) yield break;
        if (Owner == null || Owner.isdeath) yield break;

        bool use = false;
        yield return AskYesNo(
            "修改·内卷：是否减少1点体力上限，获得1层卷？",
            value => use = value);

        if (!use || Owner == null || Owner.isdeath) yield break;

        Owner.LoseHPmax(1);

        if (!Owner.isdeath)
        {
            juan++;
            RefreshSign();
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

    private void RefreshSign()
    {
        if (Owner == null || Owner.skillSigns == null)
            return;

        if (juan > 0)
            Owner.skillSigns.Show(2, "卷\n" + juan);
        else
            Owner.skillSigns.Hide(2);
    }
}

