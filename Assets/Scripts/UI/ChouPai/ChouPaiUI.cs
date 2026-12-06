using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 通用选牌 UI。
///
/// 设计目标：
///
/// 1. 不再用 ChouPaiMode 区分过河、麒麟弓、寒冰剑；
/// 2. 调用方只传一个 ChouPaiRequest：
///    - 哪些区域可选；
///    - 最少/最多选几张；
///    - 装备是否只允许某些类型；
/// 3. UI 只负责“选牌”，不决定弃置还是获得；
/// 4. 选牌数量在 Update 内实时限制；
/// 5. 判定区/装备区/手牌区都恢复为可点击状态。
///
/// 调用示例：
///
///     ChouPaiUI.Instance.Show(target, new ChouPaiRequest
///     {
///         Title = "过河拆桥",
///         AllowHand = true,
///         AllowEquip = true,
///         AllowJudgment = true,
///         MinCount = 1,
///         MaxCount = 1
///     });
///
///     yield return new WaitUntil(
///         () => ChouPaiUI.Instance.Confirmed);
///
///     List<ChouPaiPick> picks = ChouPaiUI.Instance.Choices;
///     ChouPaiUI.Instance.Hide();
///
/// 注意：
/// - Show/Hide 自己维护 FlowGate handle；
/// - 调用方不要手动改 busy；
/// - 弃置/获得由调用方处理，UI 不碰 SourceCard 的归属。
/// </summary>
public class ChouPaiUI : MonoBehaviour
{
    public static ChouPaiUI Instance { get; private set; }

    [Header("面板")]
    [SerializeField] private GameObject panel;          // ChouPaiBG
    [SerializeField] private GameObject title;          // title

    [Header("区域标题")]
    [SerializeField] private GameObject handTitle;      // HandCardtitle
    [SerializeField] private GameObject equipTitle;     // EquipCardtitle
    [SerializeField] private GameObject pandingTitle;   // PanDingCardtitle

    [Header("区域列表")]
    [SerializeField] private Transform handList;        // HandCardList
    [SerializeField] private Transform equipList;       // EquipCardList
    [SerializeField] private Transform pandingList;     // PanDingCardList

    [Header("按钮与文字")]
    [SerializeField] private GameObject confirmButton;  // Confirm
    [SerializeField] private GameObject timer;          // Timer
    [SerializeField] private GameObject text;           // Text

    /// <summary>是否已经确认选牌。</summary>
    public bool Confirmed { get; private set; }

    /// <summary>选牌结果。Hide 不会清空，Show 会清空。</summary>
    public List<ChouPaiPick> Choices { get; private set; } =
        new List<ChouPaiPick>();

    private ChouPaiRequest request;
    private bool showing;
    private FlowLease busyHandle;

    /// <summary>实际生效的最少选择数，已经按可选数量裁剪。</summary>
    private int minCount;

    /// <summary>实际生效的最多选择数，已经按可选数量裁剪。</summary>
    private int maxCount;

    private void Awake()
    {
        Instance = this;
        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 打开选牌面板。
    ///
    /// 参数校验失败时直接返回，不进入 showing 状态。
    /// 调用方应先确认目标确实有可选牌。
    /// </summary>
    public void Show(General target, ChouPaiRequest req)
    {
        if (req.MaxCount <= 0 ||
            req.MinCount < 0 ||
            req.MinCount > req.MaxCount)
        {
            Debug.LogWarning(
                "[ChouPaiUI] MinCount/MaxCount 配置无效");
            return;
        }

        if (!req.AllowHand &&
            !req.AllowEquip &&
            !req.AllowJudgment)
        {
            Debug.LogWarning("[ChouPaiUI] 没有允许的区域");
            return;
        }

        request = req;
        showing = true;

        // 防御：如果上一个面板没有正常 Hide，先释放旧 handle。
        if (busyHandle != null)
        {
            FlowGate.Release(busyHandle);
            busyHandle = null;
        }

        // 抽牌/选牌 UI 使用克隆列表，不直接选手牌。
        busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.Disabled);

        Confirmed = false;
        Choices.Clear();

        if (panel != null) panel.SetActive(true);
        if (title != null) title.SetActive(true);

        SetAreaVisible(
            req.AllowHand,
            req.AllowEquip,
            req.AllowJudgment);

        if (title != null)
        {
            Text label = title.GetComponent<Text>();
            if (label != null)
                label.text = req.Title;
        }

        if (confirmButton != null)
            confirmButton.SetActive(true);

        if (timer != null)
            timer.SetActive(true);

        if (text != null)
            text.SetActive(true);

        BuildChoices(target);

        int available = CountAvailable();
        minCount = Mathf.Clamp(req.MinCount, 0, available);
        maxCount = Mathf.Min(req.MaxCount, available);

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
            ResponseFlow.SyncUI();
    }

    /// <summary>
    /// 关闭面板。
    ///
    /// 注意：
    /// - 不清空 Choices，调用方可以在 Hide 之前或之后读取结果；
    /// - 会清空 UI 克隆；
    /// - 会释放 FlowGate handle。
    /// </summary>
    public void Hide()
    {
        showing = false;
        Confirmed = false;

        FlowGate.Release(busyHandle);
        busyHandle = null;

        if (panel != null) panel.SetActive(false);
        if (confirmButton != null) confirmButton.SetActive(false);
        if (timer != null) timer.SetActive(false);
        if (text != null) text.SetActive(false);

        ClearList(handList);
        ClearList(equipList);
        ClearList(pandingList);

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
            ResponseFlow.SyncUI();
    }

    /// <summary>
    /// 每帧限制选中数量。
    /// 这里不依赖 BeginSkillSelect，因为克隆列表不在 PlayerCardlist 下。
    /// </summary>
    private void Update()
    {
        if (!showing)
            return;

        if (maxCount <= 0)
            return;

        if (CountSelected() > maxCount)
            DeselectExtras(maxCount);
    }

    /// <summary>确认选牌。</summary>
    public void OnConfirm()
    {
        if (!showing)
            return;

        Choices.Clear();

        CollectSelected(handList);
        CollectSelected(equipList);

        if (request.AllowJudgment)
            CollectSelected(pandingList);

        if (Choices.Count < minCount)
        {
            SetText("请选择足够的牌");
            return;
        }

        if (Choices.Count > maxCount)
            return;

        Confirmed = true;
    }

    /// <summary>按请求显示/隐藏三个区域。</summary>
    private void SetAreaVisible(
        bool hand,
        bool equip,
        bool judgment)
    {
        if (handTitle != null) handTitle.SetActive(hand);
        if (equipTitle != null) equipTitle.SetActive(equip);
        if (pandingTitle != null) pandingTitle.SetActive(judgment);

        if (handList != null) handList.gameObject.SetActive(hand);
        if (equipList != null) equipList.gameObject.SetActive(equip);
        if (pandingList != null) pandingList.gameObject.SetActive(judgment);
    }

    /// <summary>清空旧克隆，按区域构建可选牌。</summary>
    private void BuildChoices(General target)
    {
        ClearList(handList);
        ClearList(equipList);
        ClearList(pandingList);

        if (request.AllowHand)
            BuildHand(target);

        if (request.AllowEquip)
            BuildEquip(target);

        if (request.AllowJudgment)
            BuildPanding(target);

        LayoutRebuilder.ForceRebuildLayoutImmediate(
            (RectTransform)handList);
        LayoutRebuilder.ForceRebuildLayoutImmediate(
            (RectTransform)equipList);
        LayoutRebuilder.ForceRebuildLayoutImmediate(
            (RectTransform)pandingList);
    }

    /// <summary>构建目标手牌区。</summary>
    private void BuildHand(General target)
    {
        if (target == null || target.cardlistcontrol == null)
            return;

        Transform hand = target.cardlistcontrol.transform;

        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject source = hand.GetChild(i).gameObject;
            GameObject clone = Instantiate(source, handList, false);

            clone.name = source.name;
            clone.SetActive(true);

            CopyImage(source, clone);

            CardButton button = clone.GetComponent<CardButton>();
            if (button != null)
            {
                // 手牌可以选，必须恢复 Toggle 和 raycastTarget。
                button.EnableForHand();
                button.SetSelectionStyle(CardSelectionStyle.Border);
                button.SetSelected(false);
            }

            AddChoice(clone, new ChouPaiPick
            {
                Area = ChouPaiArea.Hand,
                SourceCard = source,
                SourceDisplay = null
            });
        }
    }

    /// <summary>构建目标装备区，并按 AllowedEquipTypes 过滤。</summary>
    private void BuildEquip(General target)
    {
        if (target == null || target.equiplist == null)
            return;

        for (int i = 0; i < target.equiplist.Count; i++)
        {
            Transform slot = target.equiplist[i].transform;
            if (slot.childCount == 0)
                continue;

            GameObject display = slot.GetChild(0).gameObject;

            if (!AllowEquipType(display.name))
                continue;

            EquipmentCard link = display.GetComponent<EquipmentCard>();
            if (link == null || link.handCard == null)
                continue;

            GameObject source = link.handCard;
            GameObject clone = Instantiate(source, equipList, false);

            clone.name = source.name;
            clone.SetActive(true);

            CopyImage(source, clone);

            CardButton button = clone.GetComponent<CardButton>();
            if (button != null)
            {
                button.EnableForHand();
                button.SetSelectionStyle(CardSelectionStyle.Border);
                button.SetSelected(false);
            }

            AddChoice(clone, new ChouPaiPick
            {
                Area = ChouPaiArea.Equip,
                SourceCard = source,
                SourceDisplay = display
            });
        }
    }

    /// <summary>构建目标判定区。</summary>
    private void BuildPanding(General target)
    {
        if (PanDingFlow.Instance == null)
            return;

        Transform targetList =
            PanDingFlow.Instance.GetPandingList(target);

        if (targetList == null)
            return;

        for (int i = 0; i < targetList.childCount; i++)
        {
            Transform slot = targetList.GetChild(i);
            EquipmentCard link = slot.GetComponent<EquipmentCard>();

            if (link == null || link.handCard == null)
                continue;

            GameObject source = link.handCard;
            GameObject clone = Instantiate(source, pandingList, false);

            clone.name = slot.name;
            clone.SetActive(true);

            CopyImage(source, clone);

            CardButton button = clone.GetComponent<CardButton>();
            if (button != null)
            {
                // 判定区过去只 SetInteractable，Toggle.enabled 还是 false。
                // 这里必须 EnableForHand，否则看得见但点不了。
                button.EnableForHand();
                button.SetSelectionStyle(CardSelectionStyle.Border);
                button.SetSelected(false);
            }

            AddChoice(clone, new ChouPaiPick
            {
                Area = ChouPaiArea.Judgment,
                SourceCard = source,
                SourceDisplay = slot.gameObject
            });
        }
    }

    /// <summary>
    /// 装备类型过滤。
    /// null 表示全部装备；空数组表示不允许装备。
    /// </summary>
    private bool AllowEquipType(string displayName)
    {
        if (request.AllowedEquipTypes == null)
            return true;

        if (request.AllowedEquipTypes.Length == 0)
            return false;

        if (equipmanager.instance == null ||
            !equipmanager.instance.IsEquip(displayName))
            return false;

        EquipType type =
            equipmanager.instance.GetEquipType(displayName);

        for (int i = 0; i < request.AllowedEquipTypes.Length; i++)
        {
            if (request.AllowedEquipTypes[i] == type)
                return true;
        }

        return false;
    }

    /// <summary>给克隆挂上选择数据。</summary>
    private static void AddChoice(
        GameObject clone,
        ChouPaiPick pick)
    {
        ChouPaiChoice choice = clone.AddComponent<ChouPaiChoice>();
        choice.Pick = pick;
    }

    /// <summary>清空列表里的 UI 克隆。</summary>
    private static void ClearList(Transform list)
    {
        if (list == null)
            return;

        for (int i = list.childCount - 1; i >= 0; i--)
            Destroy(list.GetChild(i).gameObject);
    }

    /// <summary>统计三个列表的可用牌数量。</summary>
    private int CountAvailable()
    {
        return CountChildren(handList) +
               CountChildren(equipList) +
               CountChildren(pandingList);
    }

    private static int CountChildren(Transform list)
    {
        return list != null ? list.childCount : 0;
    }

    /// <summary>统计当前选中的数量。</summary>
    private int CountSelected()
    {
        return CountSelected(handList) +
               CountSelected(equipList) +
               CountSelected(pandingList);
    }

    private static int CountSelected(Transform list)
    {
        if (list == null)
            return 0;

        int count = 0;

        for (int i = 0; i < list.childCount; i++)
        {
            CardButton button =
                list.GetChild(i).GetComponent<CardButton>();

            if (button != null && button.IsSelected)
                count++;
        }

        return count;
    }

    /// <summary>
    /// 超过 MaxCount 时，从列表末尾开始取消选中。
    /// </summary>
    private void DeselectExtras(int max)
    {
        int kept = 0;

        DeselectExtras(handList, ref kept, max);
        DeselectExtras(equipList, ref kept, max);
        DeselectExtras(pandingList, ref kept, max);
    }

    private static void DeselectExtras(
        Transform list,
        ref int kept,
        int max)
    {
        if (list == null)
            return;

        for (int i = 0; i < list.childCount; i++)
        {
            CardButton button =
                list.GetChild(i).GetComponent<CardButton>();

            if (button == null || !button.IsSelected)
                continue;

            if (kept < max)
            {
                kept++;
                continue;
            }

            button.SetSelected(false);
        }
    }

    /// <summary>收集指定列表里选中的牌。</summary>
    private void CollectSelected(Transform list)
    {
        if (list == null)
            return;

        for (int i = 0; i < list.childCount; i++)
        {
            CardButton button =
                list.GetChild(i).GetComponent<CardButton>();

            if (button == null || !button.IsSelected)
                continue;

            ChouPaiChoice choice =
                list.GetChild(i).GetComponent<ChouPaiChoice>();

            if (choice != null && choice.Pick != null)
                Choices.Add(choice.Pick);
        }
    }

    private static void CopyImage(
        GameObject source,
        GameObject clone)
    {
        Image src = source.GetComponent<Image>();
        Image dst = clone.GetComponent<Image>();

        if (src != null && dst != null)
            dst.sprite = src.sprite;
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
}

