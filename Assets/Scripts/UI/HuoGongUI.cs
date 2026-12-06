using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 火攻 UI。
///
/// 场景结构：
///
/// HuoGongUI
///   ├─ HuoGongBG
///   │    ├─ Display   203×277，单张展示槽，不可点击
///   │    └─ Discard   203×277，单张弃置槽，不可点击
///   └─ HuoGongSet
///        ├─ Confirm
///        ├─ Cancel
///        ├─ DisplayConfirm
///        └─ Text
///
/// 重要规则：
///
/// 1. Display / Discard 都是单张槽，不是列表；
/// 2. 槽里的牌只展示，必须不可点击；
/// 3. 真正选牌发生在玩家手牌区；
/// 4. DisplayedCard / DiscardCard 返回实际手牌，不是 UI 克隆；
/// 5. 整个流程用 BeginSkillSelect 标记结算中：
///    - 隐藏出牌 UI；
///    - 让 FlowGate.WaitUntilSettled 等待。
///
/// 不使用回调/事件，结果放在属性里：
///
///     ui.ShowDisplay(target);
///     yield return new WaitUntil(() => ui.DisplayConfirmed);
///
///     ui.ShowSelect(user, suit);
///     yield return new WaitUntil(() => ui.Confirmed || ui.Canceled);
///
///     ui.Hide();
/// </summary>
public class HuoGongUI : MonoBehaviour
{
    public enum HuoGongPhase
    {
        Hidden,
        Display,
        Select
    }

    [Header("根节点")]
    [SerializeField] private GameObject bg;          // HuoGongBG
    [SerializeField] private GameObject setRoot;     // HuoGongSet

    [Header("单张槽位")]
    [SerializeField] private Transform displayList;  // HuoGongBG/Display
    [SerializeField] private Transform handList;     // HuoGongBG/Discard

    [Header("按钮与文字")]
    [SerializeField] private GameObject displayConfirm; // DisplayConfirm
    [SerializeField] private GameObject confirmButton;  // Confirm
    [SerializeField] private GameObject cancelButton;   // Cancel
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    public static HuoGongUI Instance { get; private set; }

    public HuoGongPhase Phase { get; private set; }

    /// <summary>被火攻者展示的实际手牌。</summary>
    public GameObject DisplayedCard { get; private set; }

    /// <summary>火攻者选择弃置的实际手牌。</summary>
    public GameObject DiscardCard { get; private set; }

    /// <summary>展示阶段是否已经确定一张牌。</summary>
    public bool DisplayConfirmed { get; private set; }

    /// <summary>弃牌阶段是否已经确认弃牌。</summary>
    public bool Confirmed { get; private set; }

    /// <summary>弃牌阶段是否取消。</summary>
    public bool Canceled { get; private set; }

    /// <summary>当前被火攻者。展示阶段读取他的手牌。</summary>
    private General currentTarget;

    /// <summary>当前火攻者。弃牌阶段读取他的手牌。</summary>
    private General currentUser;

    /// <summary>当前要求的花色。只有弃牌阶段使用。</summary>
    private HuaSe requiredSuit;

    /// <summary>是否已经进入火攻结算，防止重复 BeginSkillSelect。</summary>
    public bool busy = false;

    private FlowLease busyHandle;

    private void Awake()
    {
        Instance = this;
        busy = false;
        if (displayConfirm != null)
        {
            Button button = displayConfirm.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(OnDisplayConfirm);
        }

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

        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 第一阶段：被火攻者展示一张手牌。
    ///
    /// 这里不克隆全部手牌。
    /// Display / Discard 都是单张槽，只会在确定选牌后放一张。
    /// </summary>
    public void ShowDisplay(General target)
    {
        BeginBusy();

        currentTarget = target;
        currentUser = null;
        requiredSuit = HuaSe.None;

        Phase = HuoGongPhase.Display;
        DisplayedCard = null;
        DiscardCard = null;
        DisplayConfirmed = false;
        Confirmed = false;
        Canceled = false;

        gameObject.SetActive(true);
        if (bg != null) bg.SetActive(true);
        if (setRoot != null) setRoot.SetActive(true);

        // Display 槽打开，Discard 槽也打开。
        if (displayList != null)
            displayList.gameObject.SetActive(true);

        if (handList != null)
            handList.gameObject.SetActive(true);

        ClearList(displayList);
        ClearList(handList);

        SetText("请展示一张手牌");

        // 玩家被火攻时，玩家从自己的手牌区选一张。
        // 敌人被火攻时，ResolveHuoGong 会直接调用 AutoSelectFirstDisplay。
        if (displayConfirm != null)
            displayConfirm.SetActive(true);

        if (confirmButton != null)
            confirmButton.SetActive(false);

        if (cancelButton != null)
            cancelButton.SetActive(false);

        if (timer != null)
            timer.SetActive(true);
    }

    /// <summary>
    /// 第二阶段：火攻者选择一张同花色手牌。
    ///
    /// 不在这里创建玩家手牌克隆。
    /// 玩家直接在手牌区点击，Confirm 读取实际选中的牌。
    /// </summary>
    public void ShowSelect(General user, HuaSe suit)
    {
        if (!DisplayConfirmed)
            return;

        currentUser = user;
        requiredSuit = suit;

        Phase = HuoGongPhase.Select;
        DiscardCard = null;
        Confirmed = false;
        Canceled = false;

        SetText("请弃置一张同花色手牌，或取消");

        if (displayConfirm != null)
            displayConfirm.SetActive(false);

        if (confirmButton != null)
            confirmButton.SetActive(true);

        if (cancelButton != null)
            cancelButton.SetActive(true);

        // Discard 槽在 Confirm 之前保持空、不可点击。
        ClearList(handList);

        if (handList != null)
            handList.gameObject.SetActive(true);

        // Display 槽保留展示牌。
        if (displayList != null)
            displayList.gameObject.SetActive(true);
    }

    /// <summary>
    /// 隐藏火攻 UI，并结束结算中状态。
    /// </summary>
    public void Hide()
    {
        Phase = HuoGongPhase.Hidden;

        DisplayedCard = null;
        DiscardCard = null;
        DisplayConfirmed = false;
        Confirmed = false;
        Canceled = false;

        currentTarget = null;
        currentUser = null;
        requiredSuit = HuaSe.None;

        if (gameObject != null)
            gameObject.SetActive(false);

        if (bg != null) bg.SetActive(false);
        if (setRoot != null) setRoot.SetActive(false);

        ClearList(displayList);
        ClearList(handList);

        EndBusy();
    }

    /// <summary>
    /// 玩家被火攻：确认自己手牌区选中的一张。
    /// 必须是实际手牌，不能是展示槽里的克隆。
    /// </summary>
    private void OnDisplayConfirm()
    {
        if (currentTarget == null ||
            currentTarget.cardlistcontrol == null)
            return;

        GameObject selected = FindSelected(
            currentTarget.cardlistcontrol.transform);

        if (selected == null)
        {
            SetText("请选择一张手牌");
            return;
        }

        DisplayedCard = selected;

        // 只把这一张放到展示槽。
        ShowSlotCard(displayList, selected);

        if (displayList != null)
            displayList.gameObject.SetActive(true);

        DisplayConfirmed = true;

        if (displayConfirm != null)
            displayConfirm.SetActive(false);
    }

    /// <summary>
    /// 玩家作为火攻者：确认手牌区选中的同花色牌。
    /// </summary>
    private void OnConfirm()
    {
        if (currentUser == null ||
            currentUser.cardlistcontrol == null)
            return;

        GameObject selected = FindSelected(
            currentUser.cardlistcontrol.transform);

        if (selected == null)
        {
            SetText("请选择一张同花色手牌");
            return;
        }

        CardButton button = selected.GetComponent<CardButton>();

        if (button == null || button.huase != requiredSuit)
        {
            SetText("请选择同花色手牌");
            return;
        }

        DiscardCard = selected;

        // 只把这一张放到弃置槽。
        ShowSlotCard(handList, selected);

        if (handList != null)
            handList.gameObject.SetActive(true);

        Confirmed = true;
    }

    /// <summary>玩家取消。</summary>
    private void OnCancel()
    {
        Canceled = true;
    }

    /// <summary>
    /// 目标 AI 自动展示第一张手牌。
    /// 从实际手牌读取，不读取展示槽克隆。
    /// </summary>
    public void AutoSelectFirstDisplay()
    {
        if (currentTarget == null ||
            currentTarget.cardlistcontrol == null)
            return;

        Transform hand = currentTarget.cardlistcontrol.transform;
        if (hand.childCount == 0)
            return;

        GameObject source = hand.GetChild(0).gameObject;

        DisplayedCard = source;
        ShowSlotCard(displayList, source);

        if (displayList != null)
            displayList.gameObject.SetActive(true);

        DisplayConfirmed = true;

        if (displayConfirm != null)
            displayConfirm.SetActive(false);
    }

    /// <summary>
    /// 火攻者 AI 自动弃置第一张同花色手牌。
    /// 从实际手牌读取，不读取 UI 克隆。
    /// </summary>
    public bool AutoSelectFirstDiscard()
    {
        if (currentUser == null ||
            currentUser.cardlistcontrol == null)
            return false;

        Transform hand = currentUser.cardlistcontrol.transform;

        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject source = hand.GetChild(i).gameObject;
            CardButton button = source.GetComponent<CardButton>();

            if (button == null || button.huase != requiredSuit)
                continue;

            DiscardCard = source;
            ShowSlotCard(handList, source);

            if (handList != null)
                handList.gameObject.SetActive(true);

            Confirmed = true;
            return true;
        }

        return false;
    }

    /// <summary>AI 没有同花色牌时调用。</summary>
    public void Cancel()
    {
        Canceled = true;
    }

    /// <summary>
    /// 把一张实际手牌克隆到单张槽。
    ///
    /// 关键：
    /// - 锚点/轴心归中，避免保留手牌坐标；
    /// - 调用 DisableForDisplay()，让槽内牌不可点击；
    /// - 不修改源手牌。
    /// </summary>
    private void ShowSlotCard(Transform slot, GameObject source)
    {
        if (slot == null || source == null)
            return;

        ClearList(slot);

        GameObject clone = Instantiate(source, slot, false);
        clone.name = source.name;
        clone.SetActive(true);

        RectTransform rect = clone.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
        }

        CardFace sourceFace = source.GetComponent<CardFace>();
        CardFace cloneFace = clone.GetComponent<CardFace>();

        if (sourceFace != null && cloneFace != null)
            cloneFace.ShowFront(sourceFace.FrontSprite);

        CardButton button = clone.GetComponent<CardButton>();
        if (button != null)
            button.DisableForDisplay();

    }

    /// <summary>
    /// 在实际手牌区查找当前选中的牌。
    /// </summary>
    private static GameObject FindSelected(Transform hand)
    {
        if (hand == null)
            return null;

        for (int i = 0; i < hand.childCount; i++)
        {
            CardButton button = hand.GetChild(i).GetComponent<CardButton>();

            if (button != null && button.IsSelected)
                return button.gameObject;
        }

        return null;
    }

    /// <summary>
    /// 进入火攻结算：
    /// BeginSkillSelect(1) 会隐藏出牌 UI，
    /// 并让 FlowGate.WaitUntilSettled 等待。
    /// </summary>
    private void BeginBusy()
    {
        if (busy)
        {
            Debug.Log("火攻提前返回");
            return;
        }

        busy = true;

        // 全局 busy：让敌人等待、隐藏出牌 UI。
        // AllSelect：火攻所有手牌可点，数量由 BeginSkillSelect(1) 控制。
        busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.AllSelect);

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
        {
            Mainmanager.manager.plcontrol.BeginSkillSelect(1);
        }
    }

    /// <summary>结束火攻结算，恢复手牌和出牌 UI。</summary>
    private void EndBusy()
    {
        if (!busy)
        {
            return;
        }

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
        {
            Mainmanager.manager.plcontrol.EndSkillSelect();
        }

        FlowGate.Release(busyHandle);
        busyHandle = null;

        busy = false;
    }

    private void SetText(string content)
    {
        if (text == null)
            return;

        text.SetActive(true);

        Text label = text.GetComponent<Text>();
        if (label != null)
            label.text = content;
    }

    /// <summary>清空单张槽里的克隆。</summary>
    private static void ClearList(Transform list)
    {
        if (list == null)
            return;

        for (int i = list.childCount - 1; i >= 0; i--)
            Destroy(list.GetChild(i).gameObject);
    }
}
