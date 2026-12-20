using System.Collections;
using UnityEngine;

/// <summary>
/// 管哥：玷污。
///
/// 锁定技：
/// 1. 使用带“精液”标记的牌指定其他角色时，
///    令其中一个目标获得一层“玷污”；
/// 2. 有玷污的角色手牌上限 -X；
/// 3. 其结束阶段失去 1 点体力并清除所有玷污。
///
/// 1v1 只有一个其他角色，因此“其中一个目标”直接取对手。
/// </summary>
public sealed class DianWuSkill : SkillBase
{
    public override string Id => "DianWu";
    public override string DisplayName => "玷污";

    public override bool IsLocked => true;
    public override bool IsActive => false;

    /// <summary>
    /// 使用牌时检查：这张牌是否是“精液”牌。
    /// 由 General.usecard 新增的 CardMeta 钩子调用。
    /// </summary>
    public override void OnUseCard(CardMeta meta)
    {
        if (Owner == null || Owner.isdeath) return;
        if (meta.OriginalCards == null) return;

        bool hasJingYe = false;
        for (int i = 0; i < meta.OriginalCards.Count; i++)
        {
            GameObject card = meta.OriginalCards[i].Card;
            if (card != null &&
                SpecialHandCardService.Has(card, "JingYe"))
            {
                hasJingYe = true;
                break;
            }
        }

        if (!hasJingYe) return;

        // 1v1：只有“指定其他角色”的牌才触发玷污。
        // 桃、装备、无中等没有其他目标的牌不触发。
        if (!IsTargetingOtherCard(meta.Id))
            return;

        General target = Owner.GetOpponent();
        if (target == null || target.isdeath) return;

        DirtyMarkState.AddLayers(target, 1);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(target),
            "\"" + Owner.endname + "\"发动技能：玷污",
            Color.magenta,
            1.2f);
    }

    private static bool IsTargetingOtherCard(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;

        if (id == "Sha" || id == "HuoSha" || id == "LeiSha")
            return true;

        switch (id)
        {
            case "JueDou":
            case "GuoHeChaiQiao":
            case "ShunShouQianYang":
            case "HuoGong":
            case "JieDaoShaRen":
            case "NanManRuQin":
            case "WanJianQiFa":
            case "TaoYuanJieYi":
            case "LeBuSiShu":
            case "BingLiangCunDuan":
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// 目标角色的结束阶段：
    /// 失去 1 点体力，然后清除所有玷污。
    ///
    /// 这里由对方控制器调用 OnOtherTurnEndAsync。
    /// </summary>
    public override IEnumerator OnOtherTurnEndAsync(General other)
    {
        if (Owner == null || Owner.isdeath) yield break;
        if (other == null || other.isdeath) yield break;

        int layers = DirtyMarkState.GetLayers(other);
        if (layers <= 0) yield break;

        yield return new WaitForSeconds(0.5f);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(other),
            "\"" + other.endname + "\"因玷污失去1点体力",
            Color.magenta,
            1.2f);

        // LoseHP 可能进入濒死，必须等完。
        other.LoseHP(1);
        yield return new WaitForSeconds(1f);
        yield return FlowGate.WaitForEffects();

        DirtyMarkState.ClearLayers(other);
    }
}
