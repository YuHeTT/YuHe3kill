using System.Collections;
using UnityEngine;

/// <summary>
/// 一次拼点的请求。
/// </summary>
public sealed class PindianRequest
{
    public General Source;
    public General Target;
    public string Reason;
    public float RevealDelay = 1.2f;
}

/// <summary>
/// 一次拼点的结果。
///
/// 平局：
///     SourceWon = false
///     TargetWon = false
///     Tie = true
/// </summary>
public sealed class PindianResult
{
    public bool Canceled;

    public GameObject SourceCard;
    public GameObject TargetCard;

    public int SourcePoint;
    public int TargetPoint;

    public bool SourceWon;
    public bool TargetWon;
    public bool Tie;
}

/// <summary>
/// 拼点流程。
///
/// 规则：
/// - 双方各出一张手牌；
/// - 目标牌在亮牌前保持背面；
/// - 同时亮牌；
/// - K 最大，A 最小；
/// - 点数相同，发起者没有赢；
/// - 两张拼点牌进入弃牌堆。
///
/// 用法：
///
///     PindianResult result = new PindianResult();
///     yield return PindianFlow.Ask(
///         new PindianRequest
///         {
///             Source = Owner,
///             Target = target,
///             Reason = "技能名"
///         },
///         result);
/// </summary>
public static class PindianFlow
{
    public static IEnumerator Ask(
        PindianRequest request,
        PindianResult result)
    {
        if (result == null) yield break;
        result.Canceled = false;

        if (!CanStart(request))
        {
            result.Canceled = true;
            yield break;
        }

        PindianUI ui = PindianUI.Ensure();
        if (ui == null)
        {
            result.Canceled = true;
            yield break;
        }

        ui.Begin(request.Source, request.Target);
        ui.ClearSelection();

        // 1. 发起者选牌
        yield return SelectForPindian(
            request.Source,
            "请选择一张手牌进行拼点",
            ui);

        if (ui.SelectedCard == null)
        {
            ui.Hide();
            result.Canceled = true;
            yield break;
        }

        result.SourceCard = ui.SelectedCard;
        ui.SetCard(
            true,
            result.SourceCard,
            request.Source == Player());

        // 2. 目标选牌
        ui.ClearSelection();
        yield return SelectForPindian(
            request.Target,
            "请选择一张手牌进行拼点",
            ui);

        if (ui.SelectedCard == null)
        {
            ui.Hide();
            result.Canceled = true;
            yield break;
        }

        result.TargetCard = ui.SelectedCard;
        ui.SetCard(false, result.TargetCard, false);

        // 3. 双方都选完，同时亮牌
        result.SourcePoint = GetPoint(result.SourceCard);
        result.TargetPoint = GetPoint(result.TargetCard);

        result.SourceWon = result.SourcePoint > result.TargetPoint;
        result.TargetWon = result.TargetPoint > result.SourcePoint;
        result.Tie = result.SourcePoint == result.TargetPoint;

        ui.Reveal();

        string resultText;
        if (result.Tie)
            resultText = "平局，发起者没有赢";
        else if (result.SourceWon)
            resultText = "发起者赢";
        else
            resultText = "目标赢";

        ui.ShowResult(
            result.SourcePoint,
            result.TargetPoint,
            resultText);

        yield return new WaitForSeconds(
            Mathf.Max(0.2f, request.RevealDelay));

        // 4. 收尾并弃置拼点牌
        // 拼点牌必须先进入展示区，等 scope 结束后再进弃牌堆，
        // 不能直接 ShowDiscardCard 而没有 DisplayFlow scope。
        DisplayFlow.ScopeHandle scopeHandle =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(request.Source)
                : null;

        ui.Hide();

        if (result.SourceCard != null)
            request.Source.ShowDiscardCard(result.SourceCard);

        if (result.TargetCard != null)
            request.Target.ShowDiscardCard(result.TargetCard);

        if (scopeHandle != null)
            DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);

        yield return FlowGate.WaitForEffects();
    }

    private static bool CanStart(PindianRequest request)
    {
        if (request == null) return false;
        if (request.Source == null || request.Target == null) return false;
        if (request.Source == request.Target) return false;
        if (request.Source.isdeath || request.Target.isdeath) return false;
        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            return false;

        return HandCount(request.Source) > 0 &&
               HandCount(request.Target) > 0;
    }

    private static IEnumerator SelectForPindian(
        General who,
        string prompt,
        PindianUI ui)
    {
        if (who == null) yield break;

        // 玩家：在自己的手牌区选择；PindianUI 只负责确认。
        if (who == Player())
        {
            ui.BeginPlayerSelect(who, prompt);

            while (!ui.Confirmed)
                yield return null;

            yield break;
        }

        // AI：选择点数最大的手牌；实际牌仍留在目标手牌区，UI 只放克隆。
        GameObject card = FirstHandCard(who);
        if (card != null)
            ui.SetAISelection(card);
    }

    private static General Player()
    {
        return Mainmanager.manager != null
            ? Mainmanager.manager.playerGeneral
            : null;
    }

    private static int HandCount(General who)
    {
        if (who == null || who.cardlistcontrol == null) return 0;

        return who.cardlistcontrol.transform.childCount;
    }

    private static GameObject FirstHandCard(General who)
    {
        if (who == null || who.cardlistcontrol == null) return null;

        Transform hand = who.cardlistcontrol.transform;
        if (hand.childCount == 0) return null;

        // AI 拼点：选择点数最大的手牌。
        GameObject best = null;
        int bestPoint = int.MinValue;

        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject card = hand.GetChild(i).gameObject;
            CardButton button = card.GetComponent<CardButton>();
            int point = button != null ? button.dianshu : 0;

            if (point > bestPoint)
            {
                best = card;
                bestPoint = point;
            }
        }

        return best;
    }

    private static int GetPoint(GameObject card)
    {
        if (card == null) return 0;

        CardButton button = card.GetComponent<CardButton>();
        return button != null ? button.dianshu : 0;
    }
}
