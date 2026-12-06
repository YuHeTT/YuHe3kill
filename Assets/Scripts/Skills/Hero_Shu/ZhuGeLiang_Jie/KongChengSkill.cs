using System.Collections;
using UnityEngine;

/// <summary>
/// 界诸葛亮：空城。
///
/// 当前只作为占位技能存在，不实现拦截效果。
///
/// 设计：
/// - 锁定技；
/// - 若界诸葛亮没有手牌，不能成为【杀】或【决斗】的目标。
///
/// 真正的拦截点按 P18 方案放在：
/// - General.CanUse("Sha"/"JueDou")
/// - ResolveSha / ResolveJueDou 的防御性判断
///
/// 这样不会把“空城”扩大成对所有牌生效。
/// </summary>
public sealed class KongChengSkill : SkillBase
{
    public override string Id => "KongCheng";
    public override string DisplayName => "空城";

    public override bool IsLocked => true;
    public override bool IsActive => false;

    // 占位技能：暂时不参与任何钩子。
}
