using UnityEngine;

/// <summary>
/// 一张手牌上的一个特殊效果标记。
///
/// 说明：
/// - 这里只描述“显示什么”，不包含技能规则；
/// - 真正给牌加标记、移除标记由技能脚本调用 SpecialHandCardService；
/// - 同一个 Id 视为同一种标记，重复 Add 会更新已有标记，不会叠加两条。
///
/// 示例：
/// 乐蔡文姬的“胡笳”
/// 乐貂蝉的“檀板”
/// </summary>
public sealed class SpecialHandCardTag
{
    /// <summary>标记唯一 ID，例如 HuJia / TanBan。</summary>
    public string Id;

    /// <summary>效果条中央显示的名字，例如“胡笳”。</summary>
    public string DisplayName;

    /// <summary>202x50 内可选的短说明；第一版不强制显示。</summary>
    public string ShortText;

    /// <summary>完整说明，预留给后续 tooltip，不参与第一版布局。</summary>
    public string Description;

    /// <summary>可选图标；为空时效果条只显示文字。</summary>
    public Sprite Icon;

    /// <summary>效果条背景色。</summary>
    public Color Color = new Color(0.45f, 0.45f, 0.45f, 0.92f);

    /// <summary>多个标记同时存在时，数值大的优先显示。</summary>
    public int Priority;

    /// <summary>来源技能 ID，仅用于调试和以后规则查询。</summary>
    public string SourceSkillId;

    /// <summary>
    /// 预留给手牌上限规则。
    /// 本阶段只记录，不修改手牌上限。
    /// </summary>
    public bool CountsForHandLimit = true;
}
