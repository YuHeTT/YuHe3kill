using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 特殊手牌标记的统一入口。
///
/// 技能脚本只调用这里：
///   SpecialHandCardService.Add(card, tag)
///   SpecialHandCardService.Remove(card, id)
///   SpecialHandCardService.Clear(card)
///
/// 本方案不使用事件系统：
/// - State 只保存数据；
/// - Service 修改 State 后直接调用 View.Refresh()；
/// - 因此不存在订阅/退订、事件顺序和重复回调的问题。
/// </summary>
public static class SpecialHandCardService
{
    /// <summary>
    /// 给一张手牌添加标记。
    /// 如果卡牌还没有 State/View，会自动补上。
    /// </summary>
    public static bool Add(GameObject card, SpecialHandCardTag tag)
    {
        if (card == null || tag == null ||
            string.IsNullOrEmpty(tag.Id))
        {
            return false;
        }

        SpecialHandCardState state = GetOrAddState(card);
        if (state == null) return false;

        bool changed = state.Add(tag);

        // 第一次 Add 时可能还没有 View；Ensure 会创建。
        SpecialHandCardView view = SpecialHandCardView.Ensure(card);
        if (view != null) view.Refresh();

        return changed;
    }

    /// <summary>移除一张牌上的指定标记。</summary>
    public static bool Remove(GameObject card, string id)
    {
        SpecialHandCardState state = GetState(card);
        if (state == null) return false;

        bool changed = state.Remove(id);

        SpecialHandCardView view = card.GetComponent<SpecialHandCardView>();
        if (view != null) view.Refresh();

        return changed;
    }

    /// <summary>清空一张牌上的全部特殊标记。</summary>
    public static void Clear(GameObject card)
    {
        SpecialHandCardState state = GetState(card);
        if (state == null) return;

        state.Clear();

        SpecialHandCardView view = card.GetComponent<SpecialHandCardView>();
        if (view != null) view.Refresh();
    }

    public static bool Has(GameObject card, string id)
    {
        SpecialHandCardState state = GetState(card);
        return state != null && state.Has(id);
    }

    public static IReadOnlyList<SpecialHandCardTag> Get(GameObject card)
    {
        SpecialHandCardState state = GetState(card);
        return state != null
            ? state.Tags
            : System.Array.Empty<SpecialHandCardTag>();
    }

    /// <summary>
    /// 统计某个角色手牌区内带指定标记的牌数。
    /// 只统计手牌，不统计装备区和判定区。
    /// </summary>
    public static int Count(General owner, string id)
    {
        if (owner == null || owner.cardlistcontrol == null)
            return 0;

        int count = 0;
        Transform hand = owner.cardlistcontrol.transform;

        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject card = hand.GetChild(i).gameObject;
            if (Has(card, id))
                count++;
        }

        return count;
    }

    /// <summary>取已有 State；不存在时不创建。</summary>
    public static SpecialHandCardState GetState(GameObject card)
    {
        if (card == null) return null;

        return card.GetComponent<SpecialHandCardState>();
    }

    /// <summary>取已有 State；不存在时添加。</summary>
    private static SpecialHandCardState GetOrAddState(GameObject card)
    {
        if (card == null) return null;

        SpecialHandCardState state =
            card.GetComponent<SpecialHandCardState>();

        if (state == null)
            state = card.AddComponent<SpecialHandCardState>();

        return state;
    }
}
