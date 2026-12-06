using System;

/// <summary>
/// 一次选牌请求的纯数据描述。
///
/// 设计目的：
/// - 不再用 ChouPaiMode 区分“过河”“麒麟弓”“寒冰剑”；
/// - 调用方只描述“哪些区域可选、选几张、装备是否过滤”；
/// - ChouPaiUI 只负责展示和选择，不决定弃置/获得。
///
/// 区域：
/// - AllowHand     手牌区
/// - AllowEquip    装备区
/// - AllowJudgment 判定区
///
/// 数量：
/// - MinCount 最少选几张；
/// - MaxCount 最多选几张；
/// - 两者都为 1：必须选 1 张；
/// - MinCount = 0，MaxCount = 2：可以 0/1/2 张。
///
/// 装备过滤：
/// - AllowedEquipTypes = null：全部装备；
/// - AllowedEquipTypes = { JiaMa, JianMa }：只允许坐骑；
/// - 空数组：不允许装备。
///
/// 注意：
/// - 本结构不包含“弃置/获得”动作；
/// - 选牌结果由调用方决定送给谁、进弃牌堆还是进手牌。
/// </summary>
[Serializable]
public struct ChouPaiRequest
{
    /// <summary>标题，例如“过河拆桥”“麒麟弓：弃置一张坐骑牌”。</summary>
    public string Title;

    /// <summary>是否允许从目标手牌区选牌。</summary>
    public bool AllowHand;

    /// <summary>是否允许从目标装备区选牌。</summary>
    public bool AllowEquip;

    /// <summary>是否允许从目标判定区选牌。</summary>
    public bool AllowJudgment;

    /// <summary>最少选几张。0 表示可以一张都不选。</summary>
    public int MinCount;

    /// <summary>最多选几张。必须大于 0，且不得小于 MinCount。</summary>
    public int MaxCount;

    /// <summary>
    /// 装备类型过滤：
    /// null = 全部装备；
    /// 非 null = 只允许数组中的 EquipType。
    /// </summary>
    public EquipType[] AllowedEquipTypes;
}
