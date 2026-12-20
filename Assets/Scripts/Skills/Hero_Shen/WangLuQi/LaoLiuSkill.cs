using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 王璐琦：老六。
///
/// 一名其他角色的回合开始时：
/// 你可以选择一种花色；
/// 当其于本回合内使用此花色的牌时，
/// 你对其造成 1 点伤害。
///
/// SuitChooseUI 已制作，脚本只负责：
/// - 回合开始询问是否发动；
/// - 询问花色；
/// - 通过 OnOtherUseCard 观察目标用牌；
/// - 命中花色时由 Owner 对目标造成伤害。
/// </summary>
public sealed class LaoLiuSkill : SkillBase
{
    public override string Id => "LaoLiu";
    public override string DisplayName => "老六";

    public override bool IsActive => false;

    private General watchedTarget;
    private HuaSe watchedSuit = HuaSe.None;
    private bool active;

    public override void OnGameStart()
    {
        // 场景里的 SuitChooseUI 可能在启动时是显示的，
        // 先确保脚本已挂上并隐藏。
        SuitChooseUI.Ensure();
        ClearWatch();
    }

    public override IEnumerator OnOtherTurnStartAsync(General other)
    {
        ClearWatch();

        if (Owner == null || Owner.isdeath) yield break;
        if (other == null || other.isdeath || other == Owner)
            yield break;

        // 先询问是否发动；玩家弹出确认框，AI 默认发动。
        bool use = false;
        yield return AskYesNo(
            "老六：是否对" + other.endname + "发动？",
            value => use = value);

        if (!use || Owner == null || Owner.isdeath) yield break;

        SuitChooseRequest request = new SuitChooseRequest
        {
            Source = Owner,
            Target = other
        };

        if (Owner == Mainmanager.manager.playerGeneral)
        {
            SuitChooseUI ui = SuitChooseUI.Ensure();
            if (ui == null) yield break;

            yield return ui.Ask(request);

            if (!request.Confirmed ||
                request.Selected == HuaSe.None)
            {
                yield break;
            }
        }
        else
        {
            // AI 默认随机选择一种花色。
            request.Selected = (HuaSe)UnityEngine.Random.Range(0, 4);
            request.Confirmed = true;
        }

        watchedTarget = other;
        watchedSuit = request.Selected;
        active = true;

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：老六，已选择花色\"" ,
            Color.green,
            1.2f);
    }

    public override IEnumerator OnOtherTurnEndAsync(General other)
    {
        if (other != null && other == watchedTarget)
            ClearWatch();

        yield break;
    }

    /// <summary>
    /// 观察其他角色用牌。
    /// 这张牌的花色等于老六选择的花色时，由 Owner 对目标造成 1 点伤害。
    /// </summary>
    public override IEnumerator OnOtherUseCardAsync(
        General source,
        CardUseContext context)
    {
        if (!active) yield break;
        if (Owner == null || Owner.isdeath) yield break;
        if (source == null || source != watchedTarget) yield break;
        if (source.isdeath) yield break;
        if (context == null) yield break;
        if (context.Meta.Suit != watchedSuit) yield break;

        SkillTextUI.ShowText(
            SkillTextAnchor.Center,
            "\"" + Owner.endname + "\"发动技能：老六，造成1点伤害",
            Color.red,
            1.5f);

        source.TakeDamage(1, Owner);
        yield return FlowGate.WaitForEffects();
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

    private void ClearWatch()
    {
        watchedTarget = null;
        watchedSuit = HuaSe.None;
        active = false;
    }
}
