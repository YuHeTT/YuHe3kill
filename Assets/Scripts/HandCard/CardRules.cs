// ============================================================
// CardRules.cs
// 职责：判断“这张手牌此刻能不能点”。
// 只依赖 CardContext（局面快照），不引用 UI/场景/协程。
//
// P8 只处理：对局结束 / 请求 / 阶段 / 响应牌。
// P9 再补：距离、杀次数、桃满血、装备槽。
// ============================================================

/// <summary>
/// 局面快照。每次刷新时由 HandCardPresenter 构造一次。
/// 这里只放规则需要的数据，不放 GameObject/Toggle。
/// </summary>
public sealed class CardContext
{
    /// <summary>当前阶段。</summary>
    public Period Period;

    /// <summary>是不是玩家的回合。</summary>
    public bool IsMyTurn;

    /// <summary>对局是否结束。</summary>
    public bool IsGameOver;

    /// <summary>是否正在濒死结算（两次求桃之间也算）。</summary>
    public bool IsBusy;

    /// <summary>当前请求；null 表示没有请求。</summary>
    public CardRequest Request;

    /// <summary>
    /// 当前交互是否应被手牌封锁。
    /// 由 HandCardPresenter 在 AllSelect/弃牌阶段排除后写入。
    /// </summary>
    public bool IsHandLocked;

    // 新增：当前玩家
    public General PlayerGeneral;
}

/// <summary>可点性规则。纯函数。</summary>
public static class CardRules
{
    /// <summary>这张牌此刻能不能点。</summary>
    public static bool CanClick(string cardId, CardContext ctx)
    {
        if (ctx == null) return false;
        if (ctx.IsGameOver) return false;

        // 手牌封锁优先于响应请求：
        // 响应窗口是手牌封锁最主要的限制对象。
        if (ctx.IsHandLocked) return false;

        // 1) 有请求：先看请求
        if (ctx.Request != null)
        {
            // 没有玩家上下文，无法判断“是不是问我”
            if (ctx.PlayerGeneral == null) return false;

            // 不是这次请求的目标 → 灰
            if (!ctx.Request.IsTarget(ctx.PlayerGeneral)) return false;

            // 本轮已经放弃 → 灰
            if (ctx.Request.HasPassed(ctx.PlayerGeneral)) return false;

            // 是目标、还没放弃：只亮 Accepts 接受的牌
            return CardRequestRules.Accepts(ctx.Request, cardId);
        }


        // 2) 濒死结算中（没有请求的间隙）
        if (ctx.IsBusy) return false;

        // 3) 不是自己的回合
        if (!ctx.IsMyTurn) return false;

        // 4) 弃牌阶段：所有手牌都可以弃
        if (ctx.Period == Period.QiPai) return true;

        // 5) 出牌阶段之外
        if (ctx.Period != Period.ChuPai) return false;

        // 6) 出牌阶段：响应牌不能主动使用
        if (IsResponseOnly(cardId)) return false;

        // P9 会在这里补：距离、杀次数、桃满血、装备槽
        return true;
    }

    /// <summary>
    /// 只能在响应时使用的牌。
    /// 这是“时机”判断，不是“条件”判断：
    /// 闪/无懈没有出牌阶段的主动使用语义。
    /// </summary>
    private static bool IsResponseOnly(string cardId)
    {
        return cardId == "Shan" || cardId == "WuXieKeJi";
    }
}
