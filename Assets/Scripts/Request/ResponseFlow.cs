// ============================================================
// ResponseFlow.cs
// 职责：用协程等待一次请求关闭，处理超时和占位 AI。
// 不决定“该不该问”，也不移动牌——这些由调用方做。
// ============================================================

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class ResponseFlow : MonoBehaviour
{
    /// <summary>全局唯一实例。调用方通过它启动协程。</summary>
    public static ResponseFlow Instance { get; private set; }

    /// <summary>请求没有指定 Timeout 时使用的默认秒数。</summary>
    [SerializeField] private float defaultTimeout = 15f;

    /// <summary>AI 思考时间，避免它瞬间出牌看不清过程。</summary>
    [SerializeField] private float aiDelay = 1.5f;

    /// <summary>当前请求的总时长，供时间条计算比例。</summary>
    public float CurrentTimeout { get; private set; }

    /// <summary>当前请求的剩余秒数。</summary>
    public float CurrentRemaining { get; private set; }

    /// <summary>剩余比例 0..1，ResponseUI 的时间条直接用它。</summary>
    public float CurrentProgress01
    {
        get
        {
            if (CurrentTimeout <= 0f) return 0f;
            return Mathf.Clamp01(CurrentRemaining / CurrentTimeout);
        }
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 询问一次。协程返回时，request.Result 一定有值：
    /// 打出 / 放弃 / 超时。
    /// </summary>
    public IEnumerator Ask(CardRequest request)
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || request == null) yield break;

        // 调用方没填超时就用默认值
        if (request.Timeout <= 0f) request.Timeout = defaultTimeout;

        // 压栈：从这一刻起 Current 变成这个请求
        center.Push(request);

        // 给时间条一个初始值
        CurrentTimeout = request.Timeout;
        CurrentRemaining = request.Timeout;

        // 让手牌区允许选牌，并显示面板
        RefreshLimit();
        SyncUI();

        // remaining 是本请求自己的剩余时间。
        // 被内层请求压住（Current != request）时不扣。
        float remaining = request.Timeout;

        while (!request.IsClosed)
        {
            // AI：延时后自动决定
            if (IsAI(request.Target))
            {
                yield return new WaitForSeconds(aiDelay);
                if (!request.IsClosed) DecideForAI(request);
                continue;
            }

            // 玩家：只有自己是栈顶时才倒计时
            if (center.Current == request)
            {
                CurrentTimeout = request.Timeout;
                remaining -= Time.deltaTime;
                CurrentRemaining = Mathf.Max(0f, remaining);

                if (remaining <= 0f)
                {
                    center.Pass(request.Target, true);
                    break;
                }
            }

            // 本帧结束，下一帧继续
            yield return null;
        }

        // 请求关闭：恢复选牌上限，并隐藏/恢复面板
        RefreshLimit();
        SyncUI();
    }

    public IEnumerator AskAll(CardRequest request, List<General> targets)
    {
        if (request == null || targets == null || targets.Count == 0)
            yield break;

        request.Targets = new List<General>(targets);
        request.Target = null;

        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null) yield break;

        center.Push(request);
        CurrentTimeout = request.Timeout;
        CurrentRemaining = request.Timeout;
        RefreshLimit();
        SyncUI();

        for (int i = 0; i < request.Targets.Count; i++)
        {
            General who = request.Targets[i];
            if (who != null && IsAI(who))
                StartCoroutine(AIDecideAll(request, who));
        }

        float remaining = request.Timeout;

        while (!request.IsClosed)
        {
            if (center.Current == request)
            {
                CurrentTimeout = request.Timeout;
                remaining -= Time.deltaTime;
                CurrentRemaining = Mathf.Max(0f, remaining);

                if (remaining <= 0f) break;
            }

            yield return null;
        }

        if (!request.IsClosed)
        {
            List<General> copy = new List<General>(request.Targets);

            for (int i = 0; i < copy.Count; i++)
            {
                General who = copy[i];
                if (who == null || who.isdeath) continue;
                if (request.HasPassed(who)) continue;
                center.Pass(who, true);
            }

            if (!request.IsClosed)
                center.Close(request, CardResponse.Pass(null, true));
        }

        RefreshLimit();
        SyncUI();
    }

    private IEnumerator AIDecideAll(CardRequest request, General who)
    {
        yield return new WaitForSeconds(aiDelay);

        if (request.IsClosed || request.HasPassed(who))
            yield break;

        DecideForAI(request, who);
    }


    /// <summary>判断某个 General 是不是 AI。当前规则：不是玩家就是 AI。</summary>
    public static bool IsAI(General who)
    {
        return who != null
            && Mainmanager.manager != null
            && who != Mainmanager.manager.playerGeneral;
    }

    /// <summary>
    /// P5 占位 AI：有对应牌就打第一张，没有就过。
    /// P12 会替换成正式 AI。
    /// </summary>
    private static void DecideForAI(CardRequest request)
    {
        DecideForAI(request, request.Target);
    }

    private static bool IsAiIgnoredWuXieCause(string causeCardId)
    {
        return causeCardId == "LeBuSiShu" ||
               causeCardId == "BingLiangCunDuan";
    }

    private static void DecideForAI(CardRequest request, General who)
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || who == null) return;

        // 手牌封锁：AI 不能从手牌响应，直接放弃，避免空等。
        if (who.handCardsLocked)
        {
            center.Pass(who);
            return;
        }

        if (request.Kind == RequestKind.AskTao
            && who != request.Beneficiary)
        {
            center.Pass(who);
            return;
        }

        // 1v1：AI 不无懈自己的锦囊
        if (request.Kind == RequestKind.AskWuXie
            && who == request.Source)
        {
            center.Pass(who);
            return;
        }

        // 乐不思蜀/兵粮寸断：AI 不无懈。
        // 这两张延时锦囊的判定属于目标角色自己，
        // AI 不应为了响应对手而主动消耗无懈。
        if (request.Kind == RequestKind.AskWuXie &&
            IsAiIgnoredWuXieCause(request.CauseCardId))
        {
            center.Pass(who);
            return;
        }

        //AI不帮玩家无懈闪电
        if (request.Kind == RequestKind.AskWuXie && request.CauseCardId == "ShanDian"
                && request.Beneficiary != null && who != request.Beneficiary)
        {
            center.Pass(who);
            return;
        }


        GameObject card = FindFirstAccepted(who, request);
        if (card == null)
        {
            center.Pass(who);
            return;
        }

        if (center.Submit(who, card.name, card))
        {
            if (request.Usage == CardUsage.Use)
            {
                bool ignoreShaCount =
                    request.CauseCardId == "QingLongYanYueDao";
                bool enterCore = true;
                if (request.Kind == RequestKind.AskWuXie)
                {
                    enterCore = false;
                }
                else if (request.Kind == RequestKind.AskShan)
                {
                    // 被杀问闪：闪只抵消，没有自己的牌效，不进入 UseCardCore。
                    // 万箭问闪的 Usage 本来就是 Play，走 playcard，不受这里影响。
                    enterCore = false;
                }
                else if (request.Kind == RequestKind.AskTao && request.Beneficiary != null && request.Beneficiary.isDying)
                {
                    enterCore = false;
                }

                // 无懈是“使用”，仍走 usecard；
                // 但它是响应牌，不进入 UseCardCore。
                // 濒死时桃酒也是“使用”，逻辑在DyingFlow里处理，仍走 usecard.
                who.usecard(
                    card,
                    ignoreShaCount,
                    null,
                    enterCore);
            }
            else
            {
                who.playcard(card);
            }

        }

    }


    /// <summary>在某人手牌里找第一张被这次请求接受的牌。</summary>
    public static GameObject FindFirstAccepted(General who, CardRequest request)
    {
        if (who == null || who.cardlistcontrol == null) return null;

        Transform hand = who.cardlistcontrol.transform;
        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject card = hand.GetChild(i).gameObject;
            if (CardRequestRules.Accepts(request, card.name)) return card;
        }

        return null;
    }

    /// <summary>
    /// 请求变了，选牌上限也要变：
    /// - 有请求：上限 = 请求的 MaxCount；
    /// - 没请求：回到阶段上限。
    /// </summary>
    private static void RefreshLimit()
    {
        if (Mainmanager.manager != null && Mainmanager.manager.plcanchoosecnt != null)
            Mainmanager.manager.plcanchoosecnt.RefreshLimit();
    }

    /// <summary>
    /// 同步出牌 UI 和响应面板。
    /// 有请求、或正在濒死结算时，出牌 UI 保持隐藏。
    /// </summary>
    public static void SyncUI()
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        CardRequest current = center != null ? center.Current : null;

        bool hidePlayUI = FlowGate.IsPlayUIHidden;


        playercontroller controller = Mainmanager.manager != null ? Mainmanager.manager.plcontrol : null;
        if (controller != null) controller.SetPlayUIVisible(!hidePlayUI);

        // 请求开关会影响手牌可点性
        HandCardPresenter presenter = HandCardPresenter.Instance;
        if (presenter != null) presenter.RefreshAll();

        ResponseUI ui = ResponseUI.Instance;
        if (ui == null) return;

        General player = Mainmanager.manager != null
        ? Mainmanager.manager.playerGeneral
        : null;

        bool playerCanRespond = current != null
            && current.IsTarget(player)
            && !current.HasPassed(player);

        if (playerCanRespond)
            ui.Show(current);
        else
            ui.Hide();

    }

}
