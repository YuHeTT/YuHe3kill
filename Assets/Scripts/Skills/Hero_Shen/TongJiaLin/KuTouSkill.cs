using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 仝家霖：酷头。
///
/// 每回合限一次，当你造成伤害时：
/// 可以令受伤角色回复 1 点体力；
/// 若如此做，获得 1 层“酷头”，本回合使用杀次数 +1。
///
/// 当你受到伤害时：
/// 可以移去 1 层“酷头”，令本次伤害 -1。
///
/// 受伤减伤通过 ModifyDamageTaken 在 ChangeHp 前生效，
/// 不再使用“伤害后回复 1 点”的近似。
/// 当前为自动使用：有酷头时受到伤害自动消耗 1 层。
/// </summary>
public sealed class KuTouSkill : SkillBase
{
    public override string Id => "KuTou";
    public override string DisplayName => "酷头";

    public override bool IsLocked => false;
    public override bool IsActive => false;

    private int kouTou;
    private bool triggeredThisTurn;

    public override void OnGameStart()
    {
        kouTou = 0;
        triggeredThisTurn = false;
        RefreshSign();
    }

    public override IEnumerator OnTurnStartAsync()
    {
        triggeredThisTurn = false;
        yield break;
    }

    /// <summary>
    /// 受到伤害前：移去 1 层酷头，防止伤害。
    /// 这是同步查询，无法弹异步确认框；当前为自动使用。
    /// </summary>
    public override int ModifyDamageTaken(
        General source,
        int amount,
        DamageType damageType)
    {
        if (amount <= 0 || kouTou <= 0) return amount;

        kouTou--;
        RefreshSign();

        SkillTextUI.ShowText(
           SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：酷头，防止此伤害",
            Color.green,
            1f);

        return 0;
    }

    /// <summary>造成伤害时：治疗目标并换酷头。</summary>
    public override IEnumerator OnDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        if (triggeredThisTurn) yield break;
        if (Owner == null || Owner.isdeath) yield break;
        if (target == null || target.isdeath) yield break;
        if (amount <= 0) yield break;
        if (target.HPnow >= target.HPmax) yield break;

        bool use = false;
        yield return AskYesNo(
            "酷头：是否令" + target.endname + "回复1点体力，并获得1层酷头？",
            value => use = value);

        if (!use || Owner == null || Owner.isdeath) yield break;
        if (target == null || target.isdeath) yield break;

        int healed = target.Heal(1);
        if (healed <= 0) yield break;

        triggeredThisTurn = true;
        kouTou++;
        Owner.cnt_sha += 1;
        RefreshSign();

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：酷头",
            Color.magenta,
            1.2f);

        yield return new WaitForSeconds(1.2f);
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

        if (kouTou > 0)
            Owner.skillSigns.Show(2, "酷头\n" + kouTou);
        else
            Owner.skillSigns.Hide(2);
    }
}
