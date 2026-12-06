using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 选中显示方式。
///
/// Lift：
///     手牌区原有上移/下移。
/// Border：
///     看牌/选牌列表使用 CardBorder 预制体，不移动布局。
/// </summary>
public enum CardSelectionStyle
{
    Lift,
    Border
}

/// <summary>
/// 单张手牌的表现层：只负责抬起/落下、选中状态、可点性。
/// </summary>
[DisallowMultipleComponent]
public class CardButton : MonoBehaviour
{
    public HuaSe huase;
    public int dianshu;
    [SerializeField] private Toggle toggle;
    [SerializeField] private float liftDistance = 75f;

    [Header("选中边框")]
    [Tooltip("Resources/CardBorder.prefab")]
    [SerializeField] private string borderResourcePath = "CardBorder";

    private GameObject selectionBorder;
    private CardSelectionStyle selectionStyle =
        CardSelectionStyle.Lift;

    public bool IsSelected { get; private set; }
    public CardSelectionStyle SelectionStyle => selectionStyle;

    /// <summary>牌 ID，等于 GameObject.name。</summary>
    public string CardId => gameObject.name;

    private void Awake()
    {
        if (toggle == null) toggle = GetComponent<Toggle>();
        EnsureBorder();
        //卡牌悬停介绍，但灵敏度太低暂时禁用
        //if (GetComponent<CardUIDisPlay>() == null) gameObject.AddComponent<CardUIDisPlay>();
    }

    /// <summary>
    /// 设置选中显示方式。
    ///
    /// 切换前必须先清掉旧的 Lift 位移，
    /// 否则从手牌区切换到列表时，牌会保留抬升位置。
    /// </summary>
    public void SetSelectionStyle(CardSelectionStyle style)
    {
        if (selectionStyle == style) return;

        if (IsSelected) SetSelected(false);

        selectionStyle = style;

        if (selectionBorder != null)
            selectionBorder.SetActive(false);
    }

    /// <summary>P8：应用可点性。</summary>
    public void Apply(bool canClick)
    {
        SetInteractable(canClick);
    }

    /// <summary>
    /// 唯一的“能不能点”状态：
    /// - 写 Toggle.interactable；
    /// - 不可点时取消选中；
    /// - 不可点时把 Toggle.isOn 复位，避免状态残留。
    /// </summary>
    public void SetInteractable(bool value)
    {
        if (toggle != null)
        {
            toggle.interactable = value;

            if (!value && toggle.isOn)
                toggle.SetIsOnWithoutNotify(false);
        }

        if (!value && IsSelected)
            SetSelected(false);
    }

    /// <summary>保留给 prefab 上 Toggle.onValueChanged 的绑定。</summary>
    public void Sel_toggle(bool selected)
    {
        // 兜底：万一有代码绕过 UI 直接调用
        if (toggle != null && !toggle.interactable)
        {
            if (toggle.isOn) toggle.SetIsOnWithoutNotify(false);
            return;
        }

        SetSelected(selected);
    }

    /// <summary>
    /// 设置选中状态。
    ///
    /// Lift：保留原有上移/下移。
    /// Border：不移动，只显示/隐藏 CardBorder 子物体。
    /// </summary>
    public void SetSelected(bool selected)
    {
        if (IsSelected == selected) return;

        IsSelected = selected;

        if (toggle != null && toggle.isOn != selected)
            toggle.SetIsOnWithoutNotify(selected);

        if (selectionStyle == CardSelectionStyle.Lift)
        {
            transform.Translate(
                0f,
                selected ? liftDistance : -liftDistance,
                0f);
        }
        else if (selectionBorder != null)
        {
            if (selected)
                selectionBorder.transform.SetAsLastSibling();

            selectionBorder.SetActive(selected);
        }
    }

    /// <summary>
    /// 展示区用：保持牌面颜色正常，但不再响应点击。
    /// 注意不要用 interactable = false，那会触发 Disabled Color 变灰。
    /// </summary>
    public void DisableForDisplay()
    {
        if (IsSelected) SetSelected(false);

        if (toggle != null)
        {
            toggle.SetIsOnWithoutNotify(false);

            // 保持 Normal Color
            toggle.interactable = true;

            // 组件不再处理点击
            toggle.enabled = false;
        }

        // 双保险：不接收射线
        Image image = GetComponent<Image>();
        if (image != null) image.raycastTarget = false;

        // 离开手牌后隐藏特殊效果条；数据仍保留，回到手牌再显示。
        SpecialHandCardView specialView =
            GetComponent<SpecialHandCardView>();
        if (specialView != null)
            specialView.SetHandVisible(false);
    }

    //把原本不能点击的牌，变成可以用的手牌
    public void EnableForHand()
    {
        if (toggle != null)
        {
            toggle.enabled = true;
            toggle.interactable = true;
            toggle.SetIsOnWithoutNotify(false);
        }

        Image image = GetComponent<Image>();
        if (image != null) image.raycastTarget = true;

        // 回到手牌时恢复手牌默认的 Lift 表现。
        // 如果调用方是看牌/选牌列表，它可以随后再 SetSelectionStyle(Border)。
        SetSelectionStyle(CardSelectionStyle.Lift);

        // 回到手牌时恢复特殊效果条。
        SpecialHandCardView specialView =
            GetComponent<SpecialHandCardView>();
        if (specialView != null)
            specialView.SetHandVisible(true);
    }

    /// <summary>
    /// 创建纯视觉的边框子物体。
    ///
    /// 使用 Resources/CardBorder.prefab，不再使用 Outline：
    /// Outline 复制的是整张牌面，牌本身的黑色边框乘颜色后仍然是黑色，
    /// 只会在四角露出颜色。
    /// </summary>
    private void EnsureBorder()
    {
        if (selectionBorder != null) return;

        // 克隆手牌/装备牌时，源牌可能已经带着 SelectionBorder。
        // 先复用已有子物体，避免克隆后再生成第二层边框。
        Transform existing = transform.Find("SelectionBorder");
        if (existing != null)
        {
            selectionBorder = existing.gameObject;
            selectionBorder.SetActive(false);
            return;
        }

        GameObject prefab =
            Resources.Load<GameObject>(borderResourcePath);

        if (prefab == null)
        {
            Debug.LogWarning(
                "[CardButton] 找不到 Resources/" +
                borderResourcePath +
                ".prefab，边框选中不可见。",
                this);
            return;
        }

        selectionBorder = Instantiate(prefab, transform, false);
        selectionBorder.name = "SelectionBorder";

        RectTransform rect =
            selectionBorder.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        // 边框只做视觉，不接收点击。
        Image image = selectionBorder.GetComponent<Image>();
        if (image != null)
        {
            image.raycastTarget = false;

            // CardBorder 的源 Sprite 是 8x8、2px 边框。
            // Sliced Image 默认约 4px 可见边框；
            // 0.5 再把边框放大到约 8px。
            image.pixelsPerUnitMultiplier = 0.5f;
        }

        selectionBorder.SetActive(false);
    }
}
