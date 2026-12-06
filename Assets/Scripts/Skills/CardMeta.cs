using UnityEngine;

/// <summary>
/// 一张牌的只读元数据，用于“打出牌/成为牌目标”等钩子。
/// 虚拟牌没有真实卡牌对象时 Card 为 null。
/// </summary>
public readonly struct CardMeta
{
    public readonly string Id;
    public readonly HuaSe Suit;
    public readonly int Point;
    public readonly General Source;
    public readonly GameObject Card;

    /// <summary>
    /// 本次使用是否不可被响应。
    /// 只对本次使用有效，下一次使用不会继承。
    /// </summary>
    public readonly bool Unrespondable;

    /// <summary>本次使用的伤害加成。</summary>
    public readonly int DamageBonus;

    public bool HasFace => Card != null;

    public CardMeta(
        string id,
        HuaSe suit,
        int point,
        General source,
        GameObject card,
        bool unrespondable = false,
        int damageBonus = 0)
    {
        Id = id;
        Suit = suit;
        Point = point;
        Source = source;
        Card = card;
        Unrespondable = unrespondable;
        DamageBonus = damageBonus;
    }

    public static CardMeta FromCard(
        GameObject card,
        string id,
        General source,
        bool unrespondable = false,
        int damageBonus = 0)
    {
        CardButton button = card != null
            ? card.GetComponent<CardButton>()
            : null;

        return new CardMeta(
            id,
            button != null ? button.huase : HuaSe.None,
            button != null ? button.dianshu : 0,
            source,
            card,
            unrespondable,
            damageBonus);
    }
}
