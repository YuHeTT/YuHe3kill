using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 手牌交互总控。挂在 PlayerCardlist 上。
/// P3 只负责“确认出牌 / 确认弃牌”，规则与可点性留给后续阶段。
/// </summary>
[DisallowMultipleComponent]
public class HandCardPresenter : MonoBehaviour
{
    public static HandCardPresenter Instance { get; private set; }

    [Header("引用（留空自动从 Mainmanager 取）")]
    [SerializeField] private playercontroller controller;
    [SerializeField] private General playerGeneral;

    private bool isLocked;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (Mainmanager.manager == null)
        {
            Debug.LogError("[HandCardPresenter] Mainmanager 不存在，脚本停用。", this);
            enabled = false;
            return;
        }

        if (controller == null) controller = Mainmanager.manager.plcontrol;
        if (playerGeneral == null) playerGeneral = Mainmanager.manager.playerGeneral;

        if (controller == null || playerGeneral == null)
        {
            Debug.LogError("[HandCardPresenter] 缺少 playercontroller / General 引用，脚本停用。", this);
            enabled = false;
        }
        RefreshAll();

    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>出牌阶段点“确定”。</summary>
    public void OnConfirmPlay()
    {
        if (!CanConfirm(Period.ChuPai)) return;

        // 手牌封锁时，普通出牌确认也直接拒绝。
        if (playerGeneral.handCardsLocked) return;

        List<CardButton> selected = GetSelected();
        if (selected.Count != 1) return;

        isLocked = true;
        try
        {
            CardButton selectedCard = selected[0];
            if (selectedCard == null) return;

            CardUseContext context = CardUseContext.FromCard(
                playerGeneral,
                selectedCard.gameObject,
                selectedCard.CardId,
                CardUsage.Use,
                CardUseForm.Normal);

            playerGeneral.StartUseCard(context);
        }
        finally
        {
            isLocked = false;
        }
    }

    /// <summary>弃牌阶段点“确定”。</summary>
    public void OnConfirmDiscard()
    {
        if (!CanConfirm(Period.QiPai)) return;

        List<CardButton> selected = GetSelected();
        if (selected.Count == 0) return;

        isLocked = true;
        try
        {
            // 弃牌阶段的 scope 由 playercontroller.QiPaiEnter 开启，
            // 这里逐张进展示区，不在每次确认时自己开/关 scope。
            for (int i = 0; i < selected.Count; i++)
            {
                CardButton card = selected[i];
                if (card == null) continue;
                playerGeneral.ShowDiscardCard(card.gameObject);
            }
        }
        finally
        {
            isLocked = false;
        }
    }

    /// <summary>确认前的统一守卫。</summary>
    private bool CanConfirm(Period expected)
    {
        if (isLocked) return false;
        if (controller == null || playerGeneral == null) return false;
        if (GameController.Instance != null && GameController.Instance.IsGameOver) return false;

        return controller.currentPeriod == expected;
    }

    /// <summary>扫描当前手牌区里被选中的牌。返回的是快照，循环中可以放心移牌。</summary>
    public List<CardButton> GetSelected()
    {
        List<CardButton> result = new List<CardButton>();

        CardButton[] cards = GetComponentsInChildren<CardButton>(false);
        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] != null && cards[i].IsSelected) result.Add(cards[i]);
        }

        return result;
    }
    //供技能UI使用的同上面函数
    public List<GameObject> GetSelectedSnapshot()
    {
        List<GameObject> result = new List<GameObject>();
        CardButton[] cards = GetComponentsInChildren<CardButton>(false);

        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] != null && cards[i].IsSelected)
                result.Add(cards[i].gameObject);
        }

        return result;
    }


    /// <summary>
    /// 重新计算并应用所有手牌的可点性。
    /// 阶段切换、请求开关、手牌增删、对局结束时调用。
    /// </summary>
    public void RefreshAll()
    {
        if (!isActiveAndEnabled) return;
        if (controller == null || playerGeneral == null) return;

        CardRequest request = CardRequestCenter.Instance != null
            ? CardRequestCenter.Instance.Current
            : null;

        HandInputMode mode = FlowGate.HandMode;

        CardContext ctx = new CardContext
        {
            Period = controller.currentPeriod,
            IsMyTurn = controller.currentPeriod != Period.HuiHeWai,
            IsGameOver = GameController.Instance != null && GameController.Instance.IsGameOver,
            IsBusy = FlowGate.IsInputLocked || FlowGate.IsSettling,
            Request = request,
            PlayerGeneral = playerGeneral   // 只传玩家，不判断无懈
        };

        // 手牌封锁的例外：
        // - 技能选牌 AllSelect
        // - 弃牌阶段（没有响应请求）
        // 响应窗口不属于例外，所以 IsHandLocked 会优先于请求。
        bool isSkillSelect =
            mode == HandInputMode.AllSelect &&
            request == null;

        bool isDiscard =
            ctx.Period == Period.QiPai &&
            request == null;

        ctx.IsHandLocked =
            playerGeneral.handCardsLocked &&
            !isSkillSelect &&
            !isDiscard;

        CardButton[] cards = GetComponentsInChildren<CardButton>(false);
        for (int i = 0; i < cards.Length; i++)
        {
            CardButton card = cards[i];
            if (card == null) continue;

            bool canClick;

            // 响应请求优先于全局输入锁：
            // 濒死/被杀/无懈窗口即使仍处于 CardUse/Skill lease 内，
            // 也必须允许玩家选择请求接受的牌（桃/酒/闪/无懈）。
            if (request != null)
            {
                canClick = CardRules.CanClick(card.CardId, ctx);
            }
            else if (mode == HandInputMode.Disabled)
            {
                // 结算中，所有手牌不可点。
                canClick = false;
            }
            else if (mode == HandInputMode.AllSelect)
            {
                // 选牌模式：所有手牌可点。
                // 最多选几张由 BeginSkillSelect 决定。
                canClick = !ctx.IsGameOver;
            }
            else
            {
                canClick = CardRules.CanClick(card.CardId, ctx);
            }


            if (canClick &&
                request == null &&
                mode == HandInputMode.Normal)
            {
                if (ctx.Period == Period.ChuPai)
                    canClick = playerGeneral.CanUse(card.CardId);
                else if (ctx.Period == Period.QiPai)
                    canClick = playerGeneral.CanDiscard(card.CardId);
            }


            card.Apply(canClick);
        }
    }


    /// <summary>
    /// 手牌增删（摸牌落地、出牌、弃牌）时重新刷新。
    /// </summary>
    private void OnTransformChildrenChanged()
    {
        RefreshAll();
    }

}
