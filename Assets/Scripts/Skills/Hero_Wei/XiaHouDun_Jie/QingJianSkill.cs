using UnityEngine;

/// <summary>
/// 界夏侯惇：清俭。
///
/// 当前缺少“获得牌”钩子，先保留技能占位；
/// P9 计划补 OnGainCard / OnGainCards 后再实现。
/// </summary>
public sealed class QingJianSkill : SkillBase
{
    public override string Id => "QingJian";
    public override string DisplayName => "清俭";

    public override bool IsLocked => true;

    public override bool IsActive => false;
}
