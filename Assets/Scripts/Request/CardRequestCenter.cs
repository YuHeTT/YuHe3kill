// ============================================================
// CardRequestCenter.cs
// 职责：维护“当前在等谁、出什么牌”的请求栈。
// 只负责栈和提交/放弃，不移动牌、不结算、不等待。
//
// 挂载：场景里的 mainmanager（或任意常驻物体）
// 谁调用：ResponseFlow（Push）、调试触发器 / P6 / P7（Submit/Pass）、
//         GameController（Clear）
// ============================================================

using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class CardRequestCenter : MonoBehaviour
{
    /// <summary>全局唯一实例。其他脚本通过它访问请求栈。</summary>
    public static CardRequestCenter Instance { get; private set; }

    /// <summary>
    /// 请求栈。最后一个元素是当前请求。
    /// 用 List 而不是 Queue：需要从中间按引用移除（嵌套时）
    /// 以及随时读栈顶。
    /// </summary>
    private readonly List<CardRequest> stack = new List<CardRequest>();

    private readonly Dictionary<CardRequest, FlowLease> requestLeases =
        new Dictionary<CardRequest, FlowLease>();

    /// <summary>当前请求；空栈时为 null。</summary>
    public CardRequest Current => stack.Count > 0 ? stack[stack.Count - 1] : null;

    /// <summary>栈深度，调试用。</summary>
    public int Depth => stack.Count;

    /// <summary>记录单例。</summary>
    private void Awake()
    {
        Instance = this;
    }

    /// <summary>对象销毁时清空单例，避免指向已销毁对象。</summary>
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>压入一个请求，成为新的 Current。</summary>
    public void Push(CardRequest request)
    {
        if (request == null || request.IsClosed) return;

        stack.Add(request);

        // 请求不锁手牌（手牌仍按请求规则显示），
        // 但要隐藏出牌 UI 并参与结算等待。
        requestLeases[request] = FlowGate.Begin(
            FlowKind.Request,
            this,
            HandInputMode.Normal,
            blocksInput: false,
            blocksSettlement: true,
            hidesPlayUI: true,
            label: "Request:" + request.Kind);
    }

    /// <summary>
    /// 关闭请求并从栈中移除。
    /// 按引用移除，而不是 RemoveAt(栈顶)：
    /// 嵌套时如果内层先关，外层不会被误弹。
    /// </summary>
    public void Close(CardRequest request, CardResponse response)
    {
        if (request == null || request.IsClosed) return;

        request.Close(response);
        stack.Remove(request);

        if (requestLeases.TryGetValue(request, out FlowLease lease))
        {
            requestLeases.Remove(request);
            FlowGate.Release(lease);
        }
    }

    /// <summary>
    /// 提交一张牌。
    /// 只记录结果，不移动牌、不结算——移牌由调用方做。
    /// 返回 false 表示“这次提交无效”，请求保持打开。
    /// </summary>
    public bool Submit(
        General player,
        string cardId,
        GameObject card,
        CardUseContext context = null)
    {
        CardRequest current = Current;
        if (current == null) return false;


        if (!current.IsTarget(player)) return false;


        // 这张牌不被这次请求接受
        if (!CardRequestRules.Accepts(current, cardId)) return false;

        CardResponse response = CardResponse.Play(player, card);
        response.CardId = cardId;
        response.UseContext = context;
        Close(current, response);
        return true;
    }

    /// <summary>放弃当前请求。timedOut 只影响 Result.TimedOut。</summary>
    public bool Pass(General player, bool timedOut = false)
    {
        CardRequest current = Current;
        if (current == null) return false;
        if (!current.IsTarget(player)) return false;

        if (current.IsMultiTarget)
        {
            current.MarkPassed(player);

            if (current.AllPassed())
                Close(current, CardResponse.Pass(player, timedOut));

            return true;
        }

        Close(current, CardResponse.Pass(player, timedOut));
        return true;

    }

    /// <summary>
    /// 关闭所有请求。
    /// 对局结束、重开时调用，避免残留请求让协程一直等。
    /// </summary>
    public void Clear()
    {
        while (stack.Count > 0)
        {
            CardRequest request = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            request.Close(CardResponse.Pass(null));

            if (requestLeases.TryGetValue(request, out FlowLease lease))
            {
                requestLeases.Remove(request);
                FlowGate.Release(lease);
            }
        }
    }
}
