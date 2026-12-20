using System.Collections.Generic;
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

    public readonly CardColor Color;
    public readonly CardUseForm Form;
    public readonly GameObject TagSource;
    public readonly IReadOnlyList<CardInstanceData> OriginalCards;
    public readonly CardUseContext Context;

    public bool HasFace => Card != null;

    public bool IsVirtual =>
        Form == CardUseForm.Virtual ||
        Form == CardUseForm.Transformed;

    public CardMeta(
        string id,
        HuaSe suit,
        int point,
        General source,
        GameObject card,
        bool unrespondable = false,
        int damageBonus = 0,
        IReadOnlyList<CardInstanceData> originalCards = null,
        CardColor color = CardColor.None,
        CardUseForm form = CardUseForm.Normal,
        GameObject tagSource = null,
        CardUseContext context = null)
    {
        Id = id;
        Suit = suit;
        Point = point;
        Source = source;
        Card = card;
        Unrespondable = unrespondable;
        DamageBonus = damageBonus;
        OriginalCards = originalCards ?? new CardInstanceData[0];
        Color = color;
        Form = form;
        TagSource = tagSource ?? card;
        Context = context;
    }

    /// <summary>从完整用牌上下文生成只读钩子快照。</summary>
    public static CardMeta FromContext(CardUseContext context)
    {
        return new CardMeta(
            context.Id,
            context.Suit,
            context.Point,
            context.Source,
            context.PhysicalCard,
            context.Unrespondable,
            context.DamageBonus,
            context.OriginalCards,
            context.Color,
            context.Form,
            context.TagSource,
            context);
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
