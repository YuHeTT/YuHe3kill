using System.Collections.Generic;
using UnityEngine;

/// <summary>本次用牌的形式。</summary>
public enum CardUseForm
{
    Normal,
    Virtual,
    Transformed,
    Response,
    Reforge
}

/// <summary>一次用牌最终的结果。</summary>
public enum CardUseOutcome
{
    None,
    Resolved,
    Canceled,
    Dodged,
    Failed
}

/// <summary>多张牌转化后的颜色规则。</summary>
public enum CardColor
{
    None,
    Red,
    Black
}

/// <summary>一张原始实体牌的只读数据。</summary>
public sealed class CardInstanceData
{
    public GameObject Card;
    public string CardId;
    public HuaSe Suit;
    public int Point;

    /// <summary>把花色转换成红/黑/无颜色。</summary>
    public CardColor Color
    {
        get
        {
            if (Suit == HuaSe.HongTao || Suit == HuaSe.FangKuai)
                return CardColor.Red;

            if (Suit == HuaSe.HeiTao || Suit == HuaSe.MeiHua)
                return CardColor.Black;

            return CardColor.None;
        }
    }
}

/// <summary>
/// 一次“使用牌”的完整上下文。
/// 包含原始牌、实际牌 ID、目标、钩子可修改的本次标记和最终结果。
/// </summary>
public sealed class CardUseContext
{
    public General Source;
    public string Id;
    public CardUseForm Form = CardUseForm.Normal;
    public CardUsage Usage = CardUsage.Use;

    public General Beneficiary;
    public List<General> Targets = new List<General>();
    public List<CardInstanceData> OriginalCards = new List<CardInstanceData>();

    public GameObject PhysicalCard;
    public GameObject TagSource;

    public bool Unrespondable;
    public bool SkipUseCount;
    public int DamageBonus;

    public bool IsDyingResponse;
    public bool IsNested;
    public bool IgnoreShaCount;
    public string CauseCardId;

    public DisplayFlow.ScopeHandle ScopeHandle;
    public CardUseOutcome Outcome = CardUseOutcome.None;

    public bool IsVirtual =>
        Form == CardUseForm.Virtual || Form == CardUseForm.Transformed;

    public bool IsResponse => Form == CardUseForm.Response;

    public bool IsNoTarget => Targets == null || Targets.Count == 0;

    /// <summary>单张牌保留原花色；多张牌没有确定花色。</summary>
    public HuaSe Suit
    {
        get
        {
            if (OriginalCards.Count == 1)
                return OriginalCards[0].Suit;

            return HuaSe.None;
        }
    }

    /// <summary>单张牌保留原点数；多张牌点数未定义，为 0。</summary>
    public int Point
    {
        get
        {
            if (OriginalCards.Count == 1)
                return OriginalCards[0].Point;

            return 0;
        }
    }

    /// <summary>全部原始牌全红/全黑才返回颜色，否则无色。</summary>
    public CardColor Color
    {
        get
        {
            if (OriginalCards.Count == 0)
                return CardColor.None;

            bool red = false;
            bool black = false;

            for (int i = 0; i < OriginalCards.Count; i++)
            {
                CardColor c = OriginalCards[i].Color;
                if (c == CardColor.Red) red = true;
                if (c == CardColor.Black) black = true;
            }

            if (red && !black) return CardColor.Red;
            if (black && !red) return CardColor.Black;
            return CardColor.None;
        }
    }

    /// <summary>构造当前阶段的只读 CardMeta 快照。</summary>
    public CardMeta Meta => CardMeta.FromContext(this);

    /// <summary>从一张普通实体牌创建上下文。</summary>
    public static CardUseContext FromCard(
        General source,
        GameObject card,
        string id = null,
        CardUsage usage = CardUsage.Use,
        CardUseForm form = CardUseForm.Normal)
    {
        CardUseContext context = new CardUseContext
        {
            Source = source,
            Id = id ?? (card != null ? card.name : null),
            Usage = usage,
            Form = form,
            PhysicalCard = card,
            TagSource = card
        };

        if (card != null)
        {
            CardButton button = card.GetComponent<CardButton>();
            context.OriginalCards.Add(new CardInstanceData
            {
                Card = card,
                CardId = card.name,
                Suit = button != null ? button.huase : HuaSe.None,
                Point = button != null ? button.dianshu : 0
            });
        }

        return context;
    }

    /// <summary>从多张实体牌创建一个转化用牌上下文。</summary>
    public static CardUseContext FromCards(
        General source,
        IList<GameObject> cards,
        string id,
        CardUseForm form = CardUseForm.Transformed,
        CardUsage usage = CardUsage.Use)
    {
        CardUseContext context = new CardUseContext
        {
            Source = source,
            Id = id,
            Usage = usage,
            Form = form
        };

        if (cards != null && cards.Count > 0)
            context.PhysicalCard = cards[0];

        if (CardController.Instance != null)
            context.TagSource = CardController.Instance.FindCard(id);

        if (cards != null)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                GameObject card = cards[i];
                if (card == null) continue;

                CardButton button = card.GetComponent<CardButton>();
                context.OriginalCards.Add(new CardInstanceData
                {
                    Card = card,
                    CardId = card.name,
                    Suit = button != null ? button.huase : HuaSe.None,
                    Point = button != null ? button.dianshu : 0
                });
            }
        }

        return context;
    }

    /// <summary>从没有实体牌的虚拟牌创建上下文。</summary>
    public static CardUseContext FromVirtual(
        General source,
        string id,
        CardUsage usage = CardUsage.Use)
    {
        CardUseContext context = new CardUseContext
        {
            Source = source,
            Id = id,
            Usage = usage,
            Form = CardUseForm.Virtual
        };

        if (CardController.Instance != null)
            context.TagSource = CardController.Instance.FindCard(id);

        return context;
    }

    /// <summary>从响应请求创建响应使用上下文。</summary>
    public static CardUseContext FromResponse(
        CardRequest request,
        General who,
        GameObject card)
    {
        CardUseContext context = FromCard(
            who,
            card,
            card != null ? card.name : null,
            request.Usage,
            CardUseForm.Response);

        context.CauseCardId = request.CauseCardId;
        context.Beneficiary = request.Beneficiary;
        context.IgnoreShaCount =
            request.CauseCardId == "QingLongYanYueDao";
        context.IsDyingResponse =
            request.Kind == RequestKind.AskTao &&
            request.Beneficiary != null &&
            request.Beneficiary.isDying;

        if (request.Kind == RequestKind.AskTao &&
            request.Beneficiary != null)
        {
            context.Targets.Add(request.Beneficiary);
        }
        else if (request.Kind == RequestKind.AskSha)
        {
            General opponent = who.GetOpponent();
            if (opponent != null)
                context.Targets.Add(opponent);
        }

        return context;
    }
}
