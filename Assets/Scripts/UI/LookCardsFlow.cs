using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum LookZone
{
    DeckTop,
    DeckBottom,
    OtherHand
}

public enum LookConfirmAction
{
    GainSelected,
    DiscardSelected,
    ReturnTop,
    ReturnBottom,
    SplitTopBottom,
    ExchangeSelected,
    ReorderOnly
}

public sealed class LookCardsRequest
{
    public General Source;
    public General Target;
    public LookZone Zone;
    public int Count = 1;
    public string Reason;

    public LookConfirmAction ConfirmAction;
    public bool SelectedToTop = true;
    public bool AllowMultiple = true;
    public bool RequireSelection;
}

public sealed class LookCardsResult
{
    public bool Canceled;
    public List<GameObject> Gained = new List<GameObject>();
    public List<GameObject> Discarded = new List<GameObject>();
    public List<GameObject> ReturnedTop = new List<GameObject>();
    public List<GameObject> ReturnedBottom = new List<GameObject>();

    /// <summary>SplitTopBottom 时实际放顶/放底的张数。</summary>
    public int ToTopCount;
    public int ToBottomCount;
}

/// <summary>
/// 看牌流程。
///
/// 只支持“一次确认动作”：
/// - 牌堆顶/底：Reorder / ReturnTop / ReturnBottom / SplitTopBottom
/// - 其他角色手牌：GainSelected / DiscardSelected / ReorderOnly
///
/// “多次动作”由调用方连续调用多次 LookCardsFlow。
/// </summary>
public static class LookCardsFlow
{
    public static IEnumerator Ask(
        LookCardsRequest request,
        LookCardsResult result)
    {
        if (result == null) yield break;
        result.Canceled = false;

        if (!CanStart(request))
        {
            result.Canceled = true;
            yield break;
        }

        LookCardsUI ui = LookCardsUI.Ensure();
        if (ui == null)
        {
            result.Canceled = true;
            yield break;
        }

        List<LookCardEntry> entries =
            BuildEntries(request);

        if (entries.Count == 0)
        {
            result.Canceled = true;
            yield break;
        }

        ui.Show(
            string.IsNullOrEmpty(request.Reason)
                ? "看牌"
                : request.Reason,
            PromptOf(request),
            request.RequireSelection,
            entries);

        while (!ui.Confirmed)
            yield return null;

        List<LookCardEntry> selected = ui.SelectedInOrder();
        List<LookCardEntry> ordered = new List<LookCardEntry>(ui.Entries);

        yield return Apply(request, result, ordered, selected);

        ui.Hide();
        ResponseFlow.SyncUI();
    }

    private static bool CanStart(LookCardsRequest request)
    {
        if (request == null || request.Source == null)
            return false;
        if (request.Source.isdeath) return false;

        if (request.Zone == LookZone.OtherHand)
        {
            if (request.Target == null || request.Target.isdeath)
                return false;
            if (request.Target.cardlistcontrol == null)
                return false;
        }
        else if (CardController.Instance == null)
        {
            return false;
        }

        return true;
    }

    private static string PromptOf(LookCardsRequest request)
    {
        switch (request.ConfirmAction)
        {
            case LookConfirmAction.GainSelected:
                return "选择要获得的牌，然后确认";
            case LookConfirmAction.DiscardSelected:
                return "选择要弃置的牌，然后确认";
            case LookConfirmAction.SplitTopBottom:
                return "选中牌放牌堆顶，未选中放牌堆底";
            case LookConfirmAction.ReturnTop:
                return "确认后按当前顺序放回牌堆顶";
            case LookConfirmAction.ReturnBottom:
                return "确认后按当前顺序放回牌堆底";
            case LookConfirmAction.ExchangeSelected:
                return "选择目标手牌，确认后再选择自己的手牌";
            default:
                return "调整顺序后确认";
        }
    }

    private static List<LookCardEntry> BuildEntries(
        LookCardsRequest request)
    {
        List<LookCardEntry> entries = new List<LookCardEntry>();
        LookCardsUI ui = LookCardsUI.Ensure();
        if (ui == null) return entries;

        if (request.Zone == LookZone.DeckTop ||
            request.Zone == LookZone.DeckBottom)
        {
            List<CardController.DeckCard> data =
                request.Zone == LookZone.DeckTop
                    ? CardController.Instance.TakeTopForLook(request.Count)
                    : CardController.Instance.TakeBottomForLook(request.Count);

            for (int i = 0; i < data.Count; i++)
            {
                GameObject view = CardController.Instance.SpawnLookCard(
                    data[i],
                    ui.transform);

                if (view == null) continue;

                entries.Add(new LookCardEntry
                {
                    View = view,
                    FromDeck = true,
                    Data = data[i]
                });
            }
        }
        else
        {
            Transform hand = request.Target.cardlistcontrol.transform;
            for (int i = 0; i < hand.childCount && i < request.Count; i++)
            {
                GameObject source = hand.GetChild(i).gameObject;
                GameObject view = Object.Instantiate(source, ui.transform, false);

                CardButton sourceButton = source.GetComponent<CardButton>();
                CardButton viewButton = view.GetComponent<CardButton>();
                if (sourceButton != null && viewButton != null)
                {
                    viewButton.huase = sourceButton.huase;
                    viewButton.dianshu = sourceButton.dianshu;
                }

                CardFace sourceFace = source.GetComponent<CardFace>();
                CardFace viewFace = view.GetComponent<CardFace>();
                if (viewFace == null)
                    viewFace = view.AddComponent<CardFace>();

                if (sourceFace != null && sourceFace.FrontSprite != null)
                    viewFace.ShowFront(sourceFace.FrontSprite);

                entries.Add(new LookCardEntry
                {
                    View = view,
                    Source = source,
                    FromDeck = false
                });
            }
        }

        return entries;
    }

    private static IEnumerator Apply(
        LookCardsRequest request,
        LookCardsResult result,
        List<LookCardEntry> ordered,
        List<LookCardEntry> selected)
    {
        HashSet<LookCardEntry> selectedSet =
            new HashSet<LookCardEntry>(selected);

        if (request.ConfirmAction == LookConfirmAction.SplitTopBottom)
        {
            List<CardController.DeckCard> top =
                new List<CardController.DeckCard>();
            List<CardController.DeckCard> bottom =
                new List<CardController.DeckCard>();

            for (int i = 0; i < ordered.Count; i++)
            {
                LookCardEntry e = ordered[i];
                if (e == null || !e.FromDeck) continue;

                bool isSelected = selectedSet.Contains(e);
                bool toTop = request.SelectedToTop
                    ? isSelected
                    : !isSelected;

                if (toTop) top.Add(e.Data);
                else bottom.Add(e.Data);
            }

            result.ToTopCount = top.Count;
            result.ToBottomCount = bottom.Count;
            result.ReturnedTop = new List<GameObject>();
            result.ReturnedBottom = new List<GameObject>();

            CardController.Instance.ReturnTopForLook(top);
            CardController.Instance.ReturnBottomForLook(bottom);
            DestroyViews(ordered);
            yield break;
        }

        if (request.ConfirmAction == LookConfirmAction.ReturnTop ||
            request.ConfirmAction == LookConfirmAction.ReturnBottom ||
            request.ConfirmAction == LookConfirmAction.ReorderOnly)
        {
            List<CardController.DeckCard> data =
                new List<CardController.DeckCard>();
            for (int i = 0; i < ordered.Count; i++)
            {
                if (ordered[i] != null && ordered[i].FromDeck)
                    data.Add(ordered[i].Data);
            }

            if (request.ConfirmAction == LookConfirmAction.ReturnBottom)
                CardController.Instance.ReturnBottomForLook(data);
            else
                CardController.Instance.ReturnTopForLook(data);

            DestroyViews(ordered);
            yield break;
        }

        if (request.ConfirmAction == LookConfirmAction.GainSelected)
        {
            List<CardController.DeckCard> unselectedDeck =
                new List<CardController.DeckCard>();

            for (int i = 0; i < ordered.Count; i++)
            {
                LookCardEntry e = ordered[i];
                if (e == null) continue;

                if (selectedSet.Contains(e))
                {
                    if (e.FromDeck)
                    {
                        e.View.transform.SetParent(null, false);
                        request.Source.ReceiveCard(e.View);
                        result.Gained.Add(e.View);
                    }
                    else if (e.Source != null)
                    {
                        e.Source.transform.SetParent(null, false);
                        request.Source.ReceiveCard(e.Source);
                        result.Gained.Add(e.Source);
                        Object.Destroy(e.View);
                    }
                }
                else if (e.FromDeck)
                {
                    unselectedDeck.Add(e.Data);
                    Object.Destroy(e.View);
                }
                else if (e.View != null)
                {
                    Object.Destroy(e.View);
                }
            }

            CardController.Instance.ReturnTopForLook(unselectedDeck);
            yield break;
        }

        if (request.ConfirmAction == LookConfirmAction.DiscardSelected)
        {
            List<CardController.DeckCard> unselectedDeck =
                new List<CardController.DeckCard>();

            for (int i = 0; i < ordered.Count; i++)
            {
                LookCardEntry e = ordered[i];
                if (e == null) continue;

                if (selectedSet.Contains(e))
                {
                    if (e.FromDeck)
                    {
                        CardController.Instance.MoveToDiscard(e.View);
                        result.Discarded.Add(e.View);
                    }
                    else if (e.Source != null)
                    {
                        e.Source.transform.SetParent(null, false);
                        request.Source.ShowDiscardCard(e.Source);
                        result.Discarded.Add(e.Source);
                        Object.Destroy(e.View);
                    }
                }
                else if (e.FromDeck)
                {
                    unselectedDeck.Add(e.Data);
                    Object.Destroy(e.View);
                }
                else if (e.View != null)
                {
                    Object.Destroy(e.View);
                }
            }

            CardController.Instance.ReturnTopForLook(unselectedDeck);
            yield break;
        }

        // 第一版尚未实现交换；安全放回牌堆/保留手牌。
        if (request.ConfirmAction == LookConfirmAction.ExchangeSelected)
        {
            for (int i = 0; i < ordered.Count; i++)
            {
                if (ordered[i]?.View != null)
                    Object.Destroy(ordered[i].View);
            }
            yield break;
        }
    }

    private static void DestroyViews(List<LookCardEntry> entries)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i]?.View != null)
                Object.Destroy(entries[i].View);
        }
    }
}
