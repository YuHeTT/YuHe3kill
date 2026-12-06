using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 郑艳林觉醒后：乱吠。
///
/// 锁定技：准备阶段，选择一项：
/// - 失去 1 点体力；
/// - 减少 1 点体力上限。
/// 然后对敌方造成 1 点伤害。
///
/// 玩家：确认 = 失去体力，取消 = 减少体力上限。
/// AI：体力小于上限时减少上限，否则失去体力。
/// </summary>
public sealed class LuanFeiSkill : SkillBase
{
    public override string Id => "LuanFei";
    public override string DisplayName => "乱吠";

    public override bool IsLocked => true;
    public override bool IsActive => false;

    public override IEnumerator OnTurnStartAsync()
    {
        if (Owner == null || Owner.isdeath) yield break;


        bool loseHp = false;
        yield return ChooseLoseHp(value => loseHp = value);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：乱吠",
            Color.yellow,
            1.5f);

        if (loseHp)
            Owner.LoseHP(1);
        else
            Owner.LoseHPmax(1);

        // 失去体力可能进入濒死，必须等濒死结算结束。
        yield return FlowGate.WaitForEffects();

        if (Owner == null || Owner.isdeath) yield break;
        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            yield break;

        yield return new WaitForSeconds(1.2f);

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) yield break;

        target.TakeDamage(1, Owner, DamageType.Normal);

        // 伤害后的 OnDamaged / OnDamageDealt 由 Damage lease 等待。
        yield return FlowGate.WaitForEffects();
    }

    /// <summary>
    /// 是否选择“失去 1 点体力”。
    /// false 表示“减少 1 点体力上限”。
    /// </summary>
    private IEnumerator ChooseLoseHp(Action<bool> result)
    {
        if (Owner != Mainmanager.manager.playerGeneral)
        {
            // AI：体力小于上限时减少上限，否则失去体力。
            result?.Invoke(Owner.HPnow >= Owner.HPmax);
            yield break;
        }

        if (SkillChooseUI.Instance == null)
        {
            result?.Invoke(false);
            yield break;
        }

        SkillChooseRequest request = new SkillChooseRequest
        {
            CenterText = "乱吠：确认失去1点体力，取消减少1点体力上限",
            MinSelect = 0,
            MaxSelect = 0,
            NoCancel = false
        };

        yield return SkillChooseUI.Instance.Ask(request);
        result?.Invoke(request.Confirmed);
    }
}
