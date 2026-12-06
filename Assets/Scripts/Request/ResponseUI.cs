// ============================================================
// ResponseUI.cs
// 职责：响应窗口的输入适配器。
// 只做四件事：
//   1. 显示/隐藏面板；
//   2. 根据请求类型写提示文字；
//   3. 确认：把“选中的合法牌”提交给 CardRequestCenter，并移出手牌；
//   4. 取消：调用 CardRequestCenter.Pass。
//
// 它不执行牌效：闪是否抵消、桃是否回血，由调用方读 Result 后决定。
//
// 挂载：场景里的 ResponseUI 根节点
// ============================================================

using UnityEngine;
using UnityEngine.UI;

public class ResponseUI : MonoBehaviour
{
    /// <summary>全局唯一实例，ResponseFlow 通过它显示/隐藏面板。</summary>
    public static ResponseUI Instance { get; private set; }

    [Header("面板")]
    [Tooltip("要显示/隐藏的根节点；留空则用本物体")]
    [SerializeField] private GameObject panel;

    [Tooltip("提示文字：请打出一张【闪】")]
    [SerializeField] private Text promptText;

    [Header("按钮")]
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;

    [Header("时间条")]
    [Tooltip("场景里的 Timer，是一个 Slider（Min 0 / Max 1）")]
    [SerializeField] private Slider timeBar;

    private void Awake()
    {
        Instance = this;

        // 没拖 panel 就用本物体
        if (panel == null) panel = gameObject;

        // 时间条只读，禁止玩家拖动
        if (timeBar != null)
        {
            timeBar.minValue = 0f;
            timeBar.maxValue = 1f;
            timeBar.interactable = false;
        }
    }

    private void Start()
    {
        // 场景加载后先隐藏。
        // 注意：根节点在场景里必须是激活的，否则 Awake 不会执行。
        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (timeBar == null) return;

        ResponseFlow flow = ResponseFlow.Instance;
        if (flow == null) return;

        // 0 = 时间到，1 = 刚开始
        timeBar.value = flow.CurrentProgress01;
    }

    /// <summary>请求打开时由 ResponseFlow 调用。</summary>
    public void Show(CardRequest request)
    {
        if (panel != null && !panel.activeSelf) panel.SetActive(true);
        if (promptText != null) promptText.text = BuildPrompt(request);
    }

    /// <summary>请求关闭时由 ResponseFlow 调用。</summary>
    public void Hide()
    {
        if (panel != null && panel.activeSelf) panel.SetActive(false);
    }

    /// <summary>“确认”按钮。</summary>
    public void OnConfirm()
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || center.Current == null) return;

        // 只允许玩家自己的请求
        General player = Mainmanager.manager.playerGeneral;
        CardRequest current = center.Current;
        if (!current.IsTarget(player)) return;
        if (current.HasPassed(player)) return;

        GameObject card = FindSelectedAccepted(center.Current);
        if (card == null)
        {
            // 没有选中合法牌：不关闭请求，让玩家继续选
            Debug.Log("[响应] 请先选择一张合法的牌");
            return;
        }

        // Submit 只记录结果；移牌在这里做
        if (center.Submit(player, card.name, card))
        {
            if (current.Usage == CardUsage.Use)
            {
                bool ignoreShaCount = current.CauseCardId == "QingLongYanYueDao";
                bool enterCore = true;
                if(current.Kind == RequestKind.AskWuXie)
                {
                    enterCore = false;
                }
                else if (current.Kind == RequestKind.AskShan)
                {
                    // 被杀问闪：闪只抵消，没有自己的牌效，不进入 UseCardCore。
                    // 万箭问闪的 Usage 本来就是 Play，走 playcard，不受这里影响。
                    enterCore = false;
                }
                else if (current.Kind == RequestKind.AskTao && current.Beneficiary != null && current.Beneficiary.isDying)
                {
                    enterCore = false;
                }

                // 无懈是“使用”，仍走 usecard；
                // 但它是响应牌，不进入 UseCardCore。
                // 濒死时桃酒也是“使用”，逻辑在DyingFlow里处理，仍走 usecard.
                player.usecard(
                    card.gameObject,
                    ignoreShaCount,
                    null,
                    enterCore);
            }
            else
            {
                player.playcard(card);
            }

        }

    }

    /// <summary>“取消”按钮。</summary>
    public void OnCancel()
    {
        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null || center.Current == null) return;

        General player = Mainmanager.manager.playerGeneral;
        CardRequest current = center.Current;
        if (!current.IsTarget(player)) return;
        if (current.HasPassed(player)) return;

        if (center.Pass(player))
            ResponseFlow.SyncUI();

    }

    /// <summary>
    /// 在手牌区里找：被选中、且被当前请求接受的牌。
    /// 找不到返回 null。
    /// </summary>
    private GameObject FindSelectedAccepted(CardRequest request)
    {
        GameObject hand = Mainmanager.manager.playercardlist;
        if (hand == null) return null;

        CardButton[] cards = hand.GetComponentsInChildren<CardButton>(false);
        for (int i = 0; i < cards.Length; i++)
        {
            CardButton button = cards[i];
            if (button == null || !button.IsSelected) continue;
            if (!CardRequestRules.Accepts(request, button.gameObject.name)) continue;

            return button.gameObject;
        }

        return null;
    }

    /// <summary>根据请求类型生成提示文字。</summary>
    private string BuildPrompt(CardRequest request)
    {
        switch (request.Kind)
        {
            case RequestKind.AskShan:
                return "请打出一张【闪】";

            case RequestKind.AskSha:
                if (request.CauseCardId == "QingLongYanYueDao")
                    return "是否再使用一张【杀】？";
                if (request.CauseCardId == "JieDaoShaRen")
                    return "使用一张【杀】，或取消并交出武器";
                return "请打出一张【杀】";



            case RequestKind.AskTao:
                // 自己救自己：桃或酒都可以
                if (request.Target == request.Beneficiary)
                    return "请使用【桃】或【酒】";

                // 别人救濒死者：只能桃
                if (request.Beneficiary != null)
                    return $"请使用【桃】救 {request.Beneficiary.name}";

                return "请使用【桃】";


            case RequestKind.AskWuXie:
                return "是否使用【无懈可击】？";

            case RequestKind.Discard:
                return $"请选择 {request.MaxCount} 张牌";

            default:
                return "请响应";
        }
    }
}
