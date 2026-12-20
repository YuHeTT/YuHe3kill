// ============================================================
// CardRequest.cs
// 职责：定义“一次请求”的数据结构，以及“哪张牌能被接受”的规则。
// 它不包含 UI、场景、协程逻辑，只是纯数据 + 纯函数。
//
// 谁创建：ResponseFlow 的调用方（P5 调试触发器、P6 濒死、P7 杀→闪）
// 谁读取：CardRequestCenter、ResponseFlow、playercontroller.needoutcard
// ============================================================

using UnityEngine;
using System.Collections.Generic;





/// <summary>请求类型：现在在等谁、做什么。</summary>
public enum RequestKind
{
    None,        // 没有请求（占位，正常流程不会用到）
    PlayPhase,   // 自由出牌（P5 不用，留给以后统一日志）
    Discard,     // 弃牌阶段：选 N 张手牌
    AskShan,     // 需要打出/使用【闪】
    AskSha,      // 需要打出/使用【杀】
    AskTao,      // 濒死求【桃】
    AskWuXie     // 锦囊生效前，询问【无懈可击】
}

/// <summary>使用 / 打出。P5 只记录，不据此分支；P7/P11 会用它区分结算方式。</summary>
public enum CardUsage
{
    Use,   // 使用：需要合法目标，触发“使用牌时”，计入次数
    Play   // 打出：不需要目标，不触发“使用牌时”，不计次
}

/// <summary>一次响应的结果。请求关闭后，CardRequest.Result 就是这个对象。</summary>
public sealed class CardResponse
{
    /// <summary>是否真的打出了牌。false = 放弃 / 超时。</summary>
    public bool Played;

    /// <summary>谁打出的；放弃时是响应者本人。</summary>
    public General Player;

    /// <summary>打出的实体牌。技能转化（如“视为打出”）时可能为 null。</summary>
    public GameObject Card;

    /// <summary>响应使用已经构造好的上下文（例如丈八的多张原始牌）。</summary>
    public CardUseContext UseContext;

    /// <summary>请求关闭时提交的实际牌名；虚拟牌可为空。</summary>
    public string CardId;

    /// <summary>是否因为超时关闭。</summary>
    public bool TimedOut;

    /// <summary>构造一个“放弃”结果。</summary>
    public static CardResponse Pass(General player = null, bool timedOut = false)
    {
        return new CardResponse
        {
            Played = false,
            Player = player,
            TimedOut = timedOut
        };
    }

    /// <summary>构造一个“打出”结果。</summary>
    public static CardResponse Play(General player, GameObject card)
    {
        return new CardResponse
        {
            Played = true,
            Player = player,
            Card = card
        };
    }
}

/// <summary>
/// 一次请求。
/// 创建后由 CardRequestCenter 压栈；被 Submit/Pass/Clear 关闭。
/// </summary>
public sealed class CardRequest
{
    /// <summary>请求类型。</summary>
    public RequestKind Kind;

    /// <summary>使用还是打出。P5 只记录，不据此做分支。</summary>
    public CardUsage Usage = CardUsage.Use;

    /// <summary>谁发起的：杀的使用者、锦囊的使用者。用于日志。</summary>
    public General Source;

    /// <summary>谁需要响应。Submit/Pass 会检查是不是这个人。</summary>
    public General Target;

    public List<General> Targets = new List<General>();
    private readonly HashSet<General> passed = new HashSet<General>();

    public bool IsMultiTarget => Targets != null && Targets.Count > 0;

    public bool IsTarget(General who)
    {
        if (who == null) return false;
        if (IsMultiTarget) return Targets.Contains(who);
        return Target == null || Target == who;
    }

    public bool HasPassed(General who)
    {
        return who != null && passed.Contains(who);
    }

    public void MarkPassed(General who)
    {
        if (who != null) passed.Add(who);
    }

    public bool AllPassed()
    {
        if (!IsMultiTarget) return true;

        for (int i = 0; i < Targets.Count; i++)
        {
            General who = Targets[i];
            if (who == null || who.isdeath) continue;
            if (!passed.Contains(who)) return false;
        }

        return true;
    }


    /// <summary>效果作用于谁。濒死时是濒死者；【酒】只能给 Beneficiary 本人用。</summary>
    public General Beneficiary;

    /// <summary>引发这次请求的牌名，用于提示文案和日志。</summary>
    public string CauseCardId;

    /// <summary>最少需要几张。P5 不校验，P6/P13 用。</summary>
    public int MinCount = 1;

    /// <summary>最多允许几张。P5 不校验，P6/P13 用。</summary>
    public int MaxCount = 1;

    /// <summary>超时秒数。小于等于 0 时由 ResponseFlow 填默认值。</summary>
    public float Timeout = 15f;

    /// <summary>结果。null 表示还没关闭。</summary>
    public CardResponse Result { get; private set; }

    /// <summary>是否已经关闭。Result 有值就是关闭。</summary>
    public bool IsClosed => Result != null;

    /// <summary>创建请求时必须指定类型。</summary>
    public CardRequest(RequestKind kind)
    {
        Kind = kind;
    }

    /// <summary>
    /// 关闭请求。只能被 CardRequestCenter 调用（internal）。
    /// 重复关闭会被忽略，保证 Result 只写一次。
    /// </summary>
    internal void Close(CardResponse response)
    {
        if (IsClosed) return;
        Result = response ?? CardResponse.Pass(Target);
    }

    /// <summary>调试用：打印成 “AskShan(Sha) Enemy -> Player”。</summary>
    public override string ToString()
    {
        string source = Source != null ? Source.name : "-";
        string target = Target != null ? Target.name : "-";
        return $"{Kind}({CauseCardId ?? "-"}) {source} -> {target}";
    }
}

/// <summary>请求的接受规则。纯函数，不依赖场景。</summary>
public static class CardRequestRules
{
    /// <summary>这次请求是否接受这张牌。</summary>
    public static bool Accepts(CardRequest request, string cardId)
    {
        if (request == null || string.IsNullOrEmpty(cardId)) return false;

        switch (request.Kind)
        {
            // 弃牌阶段：任何手牌都可以弃
            case RequestKind.Discard:
                return true;

            // 需要闪：只接受【闪】
            case RequestKind.AskShan:
                return cardId == "Shan";

            // 需要杀：接受杀/火杀/雷杀
            case RequestKind.AskSha:
                return IsSha(cardId);

            // 濒死求桃：桃都接受；酒只有濒死者本人能用
            case RequestKind.AskTao:
                if (cardId == "Tao") return true;
                if (cardId == "Jiu")
                    return request.Beneficiary == null || request.Target == request.Beneficiary;
                return false;

            // 无懈窗口：只接受【无懈可击】
            case RequestKind.AskWuXie:
                return cardId == "WuXieKeJi";

            default:
                return false;
        }
    }

    /// <summary>杀/火杀/雷杀统一判断。P4 把它们都当普通杀处理。</summary>
    private static bool IsSha(string id)
    {
        return id == "Sha" || id == "HuoSha" || id == "LeiSha";
    }
}
