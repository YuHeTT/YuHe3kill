using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 王璐琦：神谕。
///
/// 当你使用杀或伤害类锦囊指定目标后：
/// 1. 可以令其中一个目标本回合非锁定技失效；
/// 2. 若“卷”标记数大于 0，可以移去一层：
///    - 此牌不计入次数
///    - 伤害 +1
///    - 不可被响应
///
/// 1v1 中“其中一个目标”就是对手。
/// </summary>
public sealed class ShenYuSkill : SkillBase
{
    public override string Id => "ShenYu";
    public override string DisplayName => "神谕";

    public override bool IsActive => false;

    private General suppressedTarget;

    public override void OnGameStart()
    {
        ClearSuppression();
    }

    public override IEnumerator OnTurnEndAsync()
    {
        ClearSuppression();
        yield break;
    }

    public override IEnumerator OnOtherTurnEndAsync(General other)
    {
        if (other != null && other == suppressedTarget)
            ClearSuppression();

        yield break;
    }

    public override IEnumerator OnCardTargetedAsync(
        CardMeta meta,
        General target)
    {
        if (Owner == null || Owner.isdeath) yield break;
        if (target == null || target.isdeath || target == Owner)
            yield break;
        if (!CardTargetRules.IsDamageCard(meta.Id))
            yield break;

        // 1. 是否令目标本回合非锁定技失效。
        bool suppress = false;
        yield return AskYesNo(
            "神谕：是否令目标本回合非锁定技失效？",
            value => suppress = value);

        if (suppress)
        {
            ClearSuppression();
            suppressedTarget = target;
            target.nonLockedSkillsDisabled = true;

            SkillTextUI.ShowText(
                SkillTextUI.AnchorOf(target),
                "\"" + Owner.endname + "\"发动技能：神谕",
                Color.cyan,
                1.2f);
        }

        // 2. 是否消耗一层卷，强化这张牌。
        NeiJuanSkill neiJuan =
            Owner.Skills != null
                ? Owner.Skills.Get<NeiJuanSkill>()
                : null;

        if (neiJuan == null || neiJuan.JuanCount <= 0)
            yield break;

        bool strengthen = false;
        yield return AskYesNo(
            "神谕：是否移去一层“卷”，令此牌不计次数、伤害+1且不可响应？",
            value => strengthen = value);

        if (!strengthen) yield break;
        if (!neiJuan.TryConsumeJuan()) yield break;

        // 这些标记由 usecard/UseCardCore 的最后一次 Consume 读取。
        CardUseFlagService.MarkSkipUseCount(meta.Card);
        CardUseFlagService.MarkDamageBonus(meta.Card, 1);
        CardUseFlagService.MarkUnrespondable(meta.Card);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "神谕：此牌不可被响应，伤害+1",
            Color.yellow,
            1.2f);

        yield return new WaitForSeconds(1.2f);
    }

    /// <summary>
    /// 玩家弹确认框；AI 默认选择“是”。
    /// 没有 UI 时自动按“是”处理，方便测试。
    /// </summary>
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

    private void ClearSuppression()
    {
        if (suppressedTarget != null)
            suppressedTarget.nonLockedSkillsDisabled = false;

        suppressedTarget = null;
    }
}
