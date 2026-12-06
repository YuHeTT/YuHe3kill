using UnityEngine;

/// <summary>
/// 单张牌使用标记的统一入口。
///
/// 技能脚本：
///     CardUseFlagService.MarkUnrespondable(card);
///     Owner.usecard(card);
///
/// usecard：
///     bool unrespondable =
///         CardUseFlagService.ConsumeUnrespondable(card);
///     CardMeta meta = CardMeta.FromCard(...);
///
/// 标记用完即清除，不会影响下一次使用。
/// </summary>
public static class CardUseFlagService
{
    /// <summary>把这张牌的下一次使用标记为不可响应。</summary>
    public static void MarkUnrespondable(GameObject card)
    {
        CardUseFlagState state = GetOrAdd(card);
        if (state != null) state.Unrespondable = true;
    }

    /// <summary>标记本次使用不计入次数。</summary>
    public static void MarkSkipUseCount(GameObject card)
    {
        CardUseFlagState state = GetOrAdd(card);
        if (state != null) state.SkipUseCount = true;
    }

    /// <summary>标记本次使用的伤害加成。</summary>
    public static void MarkDamageBonus(GameObject card, int bonus)
    {
        CardUseFlagState state = GetOrAdd(card);
        if (state != null) state.DamageBonus += bonus;
    }

    private static CardUseFlagState GetOrAdd(GameObject card)
    {
        if (card == null) return null;

        CardUseFlagState state =
            card.GetComponent<CardUseFlagState>();

        if (state == null)
            state = card.AddComponent<CardUseFlagState>();

        return state;
    }

    /// <summary>
    /// 读取并消费标记。
    /// 返回 true 表示这一次使用不可被响应。
    /// </summary>
    public static bool ConsumeUnrespondable(GameObject card)
    {
        if (card == null) return false;

        CardUseFlagState state =
            card.GetComponent<CardUseFlagState>();

        return state != null &&
               state.ConsumeUnrespondable();
    }

    /// <summary>读取并清除“不计入次数”。</summary>
    public static bool ConsumeSkipUseCount(GameObject card)
    {
        if (card == null) return false;

        CardUseFlagState state =
            card.GetComponent<CardUseFlagState>();

        return state != null &&
               state.ConsumeSkipUseCount();
    }

    /// <summary>读取并清除伤害加成。</summary>
    public static int ConsumeDamageBonus(GameObject card)
    {
        if (card == null) return 0;

        CardUseFlagState state =
            card.GetComponent<CardUseFlagState>();

        return state != null
            ? state.ConsumeDamageBonus()
            : 0;
    }

    /// <summary>清除标记，用于技能取消或 usecard 校验失败。</summary>
    public static void Clear(GameObject card)
    {
        if (card == null) return;

        CardUseFlagState state =
            card.GetComponent<CardUseFlagState>();

        if (state != null)
        {
            state.Unrespondable = false;
            state.SkipUseCount = false;
            state.DamageBonus = 0;
        }
    }
}
