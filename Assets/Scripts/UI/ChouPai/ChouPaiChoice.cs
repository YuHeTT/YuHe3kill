using UnityEngine;

/// <summary>
/// 选牌结果所在的区域。
/// </summary>
public enum ChouPaiArea
{
    /// <summary>目标手牌区。</summary>
    Hand,

    /// <summary>目标装备区。</summary>
    Equip,

    /// <summary>目标判定区。</summary>
    Judgment
}

/// <summary>
/// 一张被选中的牌的纯数据。
///
/// 注意：
/// - SourceCard 是目标真正持有的牌；
/// - UI 列表里的是克隆，不是这张 SourceCard；
/// - 结算时必须使用 SourceCard，不能使用 UI 克隆。
/// </summary>
public class ChouPaiPick
{
    /// <summary>牌来自哪个区域。</summary>
    public ChouPaiArea Area;

    /// <summary>
    /// 目标真正持有的牌。
    /// 手牌：目标手牌对象；
    /// 装备：EquipmentCard.handCard；
    /// 判定：判定槽里的 handCard。
    /// </summary>
    public GameObject SourceCard;

    /// <summary>
    /// 装备区的展示件。
    /// 手牌/判定区一般为 null。
    /// </summary>
    public GameObject SourceDisplay;
}

/// <summary>
/// 挂在 ChouPaiUI 创建的 UI 克隆上的数据组件。
/// </summary>
public class ChouPaiChoice : MonoBehaviour
{
    /// <summary>这个克隆对应的实际牌数据。</summary>
    public ChouPaiPick Pick;
}
