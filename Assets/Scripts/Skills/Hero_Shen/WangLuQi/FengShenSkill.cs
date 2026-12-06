using System.Collections;
using UnityEngine;

/// <summary>
/// 王璐琦：封神。
///
/// 觉醒技，准备阶段：
/// 若“卷”的数量大于 1：
/// - 失去“白嫖”；
/// - 增加 2 点体力上限；
/// - 获得“神谕”；
/// - 修改“内卷”。
/// </summary>
public sealed class FengShenSkill : SkillBase
{
    public override string Id => "FengShen";
    public override string DisplayName => "封神";

    public override bool IsAwakening => true;
    public override bool IsLocked => true;

    private bool awakened;

    /// <summary>封神是否已经觉醒。</summary>
    public bool IsAwakened => awakened;

    public override bool ShouldAISkipPlayPhase()
    {
        // 未觉醒的王璐琦不需要主动出牌：
        // 跳过出牌可以让内卷稳定获得“卷”。
        // 觉醒后恢复正常 AI 出牌。
        return !awakened;
    }

    public override void OnGameStart()
    {
        awakened = false;
    }

    public override IEnumerator OnTurnStartAsync()
    {
        if (awakened) yield break;
        if (Owner == null || Owner.isdeath) yield break;

        NeiJuanSkill neiJuan =
            Owner.Skills != null
                ? Owner.Skills.Get<NeiJuanSkill>()
                : null;

        if (neiJuan == null || neiJuan.JuanCount <= 1)
            yield break;

        awakened = true;

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"觉醒：封神",
            Color.yellow,
            2f);

        Owner.Skills.Remove("BaiPiao");

        Owner.HPmax += 2;
        Owner.UpdateHPUI();

        if (Owner.Skills.Find("ShenYu") == null)
            Owner.Skills.Grant(new ShenYuSkill());

        neiJuan.EnableModified();

        yield return new WaitForSeconds(1.8f);
    }
}
