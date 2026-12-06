using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一张手牌上的特殊效果条表现层。
///
/// 设计目标：
/// - 不订阅任何事件；
/// - Service 修改 State 后直接调用 Refresh()；
/// - CardButton 进入/离开手牌时直接调用 SetHandVisible()；
/// - 所有 Graphic 都不接收点击，避免挡住手牌 Toggle。
///
/// 结构（运行时自动生成，不需要逐个改卡牌 prefab）：
///
/// Card（202 x 276）
/// └─ SpecialEffectBar（202 x 50，居中）
///    ├─ Background  Image
///    ├─ Icon        Image（可选）
///    └─ Label       Text
///
/// 注意：
/// 这个类只负责“怎么显示”，不判断胡笳/檀板等技能规则。
/// </summary>
[DisallowMultipleComponent]
public sealed class SpecialHandCardView : MonoBehaviour
{
    private const string BarName = "SpecialEffectBar";

    [SerializeField] private GameObject effectBar;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private Text label;

    private SpecialHandCardState state;
    private bool handVisible = true;
    private static Sprite fallbackSprite;

    /// <summary>Unity 创建组件时先搭好 UI 骨架。</summary>
    private void Awake()
    {
        BuildBar();
    }

    /// <summary>
    /// 给卡牌补齐 State 和 View。
    /// CardController.SpawnCard 会调用它；
    /// SpecialHandCardService.Add 也会调用它。
    /// </summary>
    public static SpecialHandCardView Ensure(
        GameObject card,
        bool handVisible = true)
    {
        if (card == null) return null;

        SpecialHandCardState state =
            card.GetComponent<SpecialHandCardState>();

        if (state == null)
            state = card.AddComponent<SpecialHandCardState>();

        SpecialHandCardView view =
            card.GetComponent<SpecialHandCardView>();

        if (view == null)
            view = card.AddComponent<SpecialHandCardView>();

        view.Bind(state);
        view.SetHandVisible(handVisible);
        view.Refresh();

        return view;
    }

    /// <summary>绑定这张牌的数据容器。</summary>
    public void Bind(SpecialHandCardState value)
    {
        state = value;
    }

    /// <summary>
    /// 控制效果条是否属于“手牌显示状态”。
    /// 卡牌进入展示区/装备区时由 CardButton 调用 false。
    /// </summary>
    public void SetHandVisible(bool visible)
    {
        handVisible = visible;
        Refresh();
    }

    /// <summary>
    /// 根据当前 State 刷新效果条。
    /// 没有标记、或不在手牌显示状态时隐藏。
    /// </summary>
    public void Refresh()
    {
        if (effectBar == null) BuildBar();

        if (effectBar == null) return;

        SpecialHandCardTag top = state != null
            ? state.GetTop()
            : null;

        bool show = handVisible && top != null;
        effectBar.SetActive(show);

        if (!show) return;

        // 文字：最高优先级标记 + 其余标记数量。
        // 例如：胡笳 +1
        string text = top.DisplayName;

        if (state.Tags.Count > 1)
            text += " +" + (state.Tags.Count - 1);

        if (label != null)
        {
            label.text = text;

            // 无图标时文字从左侧 8px 开始；
            // 有图标时预留 48px，避免压住图标。
            RectTransform labelRect = label.rectTransform;
            labelRect.offsetMin = new Vector2(
                top.Icon != null ? 48f : 8f,
                3f);
            labelRect.offsetMax = new Vector2(-8f, -3f);
        }

        if (background != null)
            background.color = top.Color;

        if (icon != null)
        {
            icon.sprite = top.Icon;
            icon.enabled = top.Icon != null;
        }
    }

    /// <summary>
    /// 创建 202x50 的效果条。
    /// 如果卡牌 prefab 里已经有 SpecialEffectBar，会复用它。
    /// </summary>
    private void BuildBar()
    {
        Transform old = transform.Find(BarName);

        if (old != null)
        {
            effectBar = old.gameObject;
            background = old.GetComponent<Image>();
            icon = old.Find("Icon")?.GetComponent<Image>();
            label = old.Find("Label")?.GetComponent<Text>();
        }
        else
        {
            GameObject bar = new GameObject(
                BarName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));

            bar.transform.SetParent(transform, false);
            // 最后添加，盖在卡面/花色 UI 上面
            bar.transform.SetAsLastSibling();

            RectTransform rect = bar.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(170f, 50f);

            Image bg = bar.GetComponent<Image>();
            bg.raycastTarget = false;
            bg.sprite = LoadBarSprite();
            bg.color = new Color(0.45f, 0.45f, 0.45f, 0.92f);

            effectBar = bar;
            background = bg;

            icon = CreateIcon(bar.transform);
            label = CreateLabel(bar.transform);
        }

        if (background != null)
            background.raycastTarget = false;

        if (icon != null)
            icon.raycastTarget = false;

        if (label != null)
            label.raycastTarget = false;

        if (effectBar != null)
            effectBar.SetActive(false);
    }

    private static Image CreateIcon(Transform parent)
    {
        GameObject go = new GameObject(
            "Icon",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));

        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(10f, 0f);
        rect.sizeDelta = new Vector2(34f, 34f);

        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    private static Text CreateLabel(Transform parent)
    {
        GameObject go = new GameObject(
            "Label",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));

        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(8f, 3f);
        rect.offsetMax = new Vector2(-8f, -3f);

        Text text = go.GetComponent<Text>();
        text.font = LoadFont();
        text.fontSize = 20;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 12;
        text.resizeTextMaxSize = 22;

        return text;
    }

    private static Sprite LoadBarSprite()
    {
        // 有专用效果条素材就使用；没有则使用运行时生成的纯色 Sprite，
        // 保证背景 Image 仍然可见。
        Sprite sprite =
            Resources.Load<Sprite>("SpecialHandCard/effectbar");

        if (sprite != null) return sprite;

        if (fallbackSprite != null) return fallbackSprite;

        Texture2D texture = Texture2D.whiteTexture;
        fallbackSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            100f);

        return fallbackSprite;
    }

    private static Font LoadFont()
    {
        Font font = Resources.Load<Font>("BeginUI/fzbw");

        if (font == null)
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        if (font == null)
        {
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Arial" },
                20);
        }

        return font;
    }
}
