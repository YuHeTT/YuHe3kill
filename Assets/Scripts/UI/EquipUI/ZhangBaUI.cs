using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 丈八蛇矛 UI。
///
/// 两种模式：
///
/// 1. 主动使用（responseMode = false）：
///    选两张手牌 → 确定 → General.UseZhangBa
///
/// 2. 响应 AskSha（responseMode = true）：
///    选两张手牌 → 确定 → 两张牌进展示区
///    → CardRequestCenter.Submit(player, "Sha", null)
///    → 只提交虚拟杀，不进入 UseCardCore / ResolveSha
///
/// 响应模式由 WeaponSkillUI 在点击丈八按钮时决定。
/// </summary>
public class ZhangBaUI : MonoBehaviour
{
    public static ZhangBaUI Instance { get; private set; }

    [Header("按钮与文字")]
    [SerializeField] private GameObject confirmButton;
    [SerializeField] private GameObject cancelButton;
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    /// <summary>当前是否是响应 AskSha 模式。</summary>
    private bool responseMode;

    private FlowLease busyHandle;

    /// <summary>
    /// 丈八 UI 是否真正处于打开状态。
    ///
    /// WeaponSkillUI.Update 会在没有丈八时每帧调用 Hide，
    /// 如果 Hide 不幂等，就会每帧 EndSkillSelect，把手牌上限清成 0。
    /// </summary>
    public bool IsShowing { get; private set; }

    private void Awake()
    {
        Instance = this;

        if (confirmButton != null)
        {
            Button button = confirmButton.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(OnConfirm);
        }

        if (cancelButton != null)
        {
            Button button = cancelButton.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(OnCancel);
        }
    }

    /// <summary>旧调用兼容：默认主动使用。</summary>
    public void Show()
    {
        Show(false);
    }

    /// <summary>
    /// 打开丈八 UI。
    /// responseMode = true 表示当前是 AskSha 响应。
    /// </summary>
    public void Show(bool response)
    {
        // 已经是打开状态时不要重复注册/重复 BeginSkillSelect。
        if (IsShowing)
            return;

        responseMode = response;
        IsShowing = true;

        // 丈八需要选两张手牌：AllSelect 让手牌全亮，
        // 数量由 BeginSkillSelect(2) 控制。
        busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.AllSelect);

        gameObject.SetActive(true);

        if (confirmButton != null) confirmButton.SetActive(true);
        if (cancelButton != null) cancelButton.SetActive(true);
        if (timer != null) timer.SetActive(true);

        if (text != null)
        {
            text.SetActive(true);

            Text label = text.GetComponent<Text>();
            if (label != null)
            {
                label.text = response
                    ? "选择两张手牌，视为打出一张【杀】"
                    : "选择两张手牌当【杀】";
            }
        }

        // 允许玩家在手牌区选择两张。
        Mainmanager.manager.plcontrol.BeginSkillSelect(2);
    }

    /// <summary>
    /// 关闭 UI，并结束手牌选择状态。
    ///
    /// 必须幂等：
    /// WeaponSkillUI.Update 在没有丈八时会每帧调用 Hide，
    /// 如果这里每次都 EndSkillSelect，会把其他 UI 的选牌上限清成 0。
    /// </summary>
    public void Hide()
    {
        // 已经关闭：只确保面板不可见，不再碰全局选牌状态。
        if (!IsShowing)
        {
            if (gameObject != null && gameObject.activeSelf)
                gameObject.SetActive(false);

            return;
        }

        IsShowing = false;

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
        {
            Mainmanager.manager.plcontrol.EndSkillSelect();
        }

        gameObject.SetActive(false);

        FlowGate.Release(busyHandle);
        busyHandle = null;
    }

    /// <summary>
    /// 确认两张手牌。
    /// 主动模式调用 General.UseZhangBa；
    /// 响应模式只提交虚拟杀。
    /// </summary>
    public void OnConfirm()
    {
        List<GameObject> cards = GetSelectedHandCards();

        if (cards.Count != 2)
        {
            Debug.Log("[丈八] 请选择两张手牌");
            return;
        }

        General player = Mainmanager.manager.playerGeneral;

        if (responseMode)
        {
            ConfirmResponse(player, cards);
            return;
        }

        Hide();
        player.UseZhangBa(cards[0], cards[1]);
    }

    /// <summary>
    /// 响应 AskSha：
    ///
    /// 两张手牌作为成本进入展示区；
    /// 然后向当前 AskSha 请求提交一张“虚拟杀”。
    ///
    /// 注意：
    /// - 不调用 UseZhangBa；
    /// - 不调用 usecard；
    /// - 不进入 ResolveSha；
    /// - 决斗/南蛮只检查 Result.Played。
    /// </summary>
    private void ConfirmResponse(
        General player,
        List<GameObject> cards)
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        CardRequest request = center != null ? center.Current : null;

        if (request == null ||
            request.Kind != RequestKind.AskSha ||
            !request.IsTarget(player) ||
            request.HasPassed(player))
        {
            return;
        }

        // P29：AskSha 的 Resolve 已经等待本协程，外层 scope 一定还在，
        // 不再需要 ownScope 兜底。

        // 两张实际手牌作为本次转化用牌的原始牌数据。
        CardUseContext context = CardUseContext.FromCards(
            player,
            cards,
            "Sha",
            CardUseForm.Transformed,
            CardUsage.Use);
        context.Form = CardUseForm.Response;

        General opponent = player.GetOpponent();
        if (opponent != null)
            context.Targets.Add(opponent);

        // 只提交响应结果；两张原始牌由 ResponseFlow 等待的 UseCardAsync 展示。
        if (center.Submit(player, "Sha", null, context))
        {
            Hide();

            if (ResponseUI.Instance != null)
                ResponseUI.Instance.Hide();
        }
    }

    /// <summary>
    /// 取消。
    /// 响应模式要恢复 AskSha 的 ResponseUI；
    /// 主动模式直接关闭。
    /// </summary>
    public void OnCancel()
    {
        bool wasResponse = responseMode;

        Hide();

        if (wasResponse &&
            ResponseUI.Instance != null &&
            CardRequestCenter.Instance != null)
        {
            CardRequest current = CardRequestCenter.Instance.Current;
            if (current != null)
                ResponseUI.Instance.Show(current);
        }
    }

    /// <summary>读取玩家手牌区当前选中的两张牌。</summary>
    private List<GameObject> GetSelectedHandCards()
    {
        List<GameObject> result = new List<GameObject>();

        Transform hand =
            Mainmanager.manager.playerGeneral.cardlistcontrol.transform;

        for (int i = 0; i < hand.childCount; i++)
        {
            CardButton button =
                hand.GetChild(i).GetComponent<CardButton>();

            if (button != null && button.IsSelected)
                result.Add(button.gameObject);
        }

        return result;
    }
}
