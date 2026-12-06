using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Begin 选将界面的单张武将卡片。
/// 卡片由 BeginHeroSelectUI 在运行时创建，不需要场景挂载。
/// </summary>
public sealed class BeginHeroCardView : MonoBehaviour
{
    public HeroDef Def { get; private set; }
    public GameObject Prefab { get; private set; }

    private Image background;
    private Outline selectedOutline;
    private Text nameText;
    private Text infoText;
    private Font font;
    private Action<BeginHeroCardView> onClick;

    public void Setup(
        HeroDef def,
        GameObject prefab,
        Font uiFont,
        Action<BeginHeroCardView> click)
    {
        Def = def;
        Prefab = prefab;
        font = uiFont;
        onClick = click;

        background = GetComponent<Image>();
        if (background == null)
            background = gameObject.AddComponent<Image>();

        // 卡片底色只作为无预制体时的兜底；有预制体时由子物体显示原图。
        background.color = new Color(0.09f, 0.09f, 0.09f, 0.95f);
        background.raycastTarget = true;

        Button button = GetComponent<Button>();
        if (button == null)
            button = gameObject.AddComponent<Button>();

        button.targetGraphic = background;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => onClick?.Invoke(this));

        selectedOutline = gameObject.AddComponent<Outline>();
        selectedOutline.effectColor = new Color(1f, 0.78f, 0.22f, 1f);
        selectedOutline.effectDistance = new Vector2(6f, -6f);
        selectedOutline.useGraphicAlpha = true;
        selectedOutline.enabled = false;

        if (prefab != null)
        {
            // 直接实例化武将预制体，保留它的原始 240x328 构图。
            GameObject visual = Instantiate(prefab, transform, false);
            visual.name = "Visual";
            visual.SetActive(true);

            RectTransform visualRect =
                visual.GetComponent<RectTransform>();

            if (visualRect != null)
                Stretch(visualRect);

            // 预制体只负责显示，不能截获卡片点击。
            Graphic[] graphics =
                visual.GetComponentsInChildren<Graphic>(true);

            for (int i = 0; i < graphics.Length; i++)
                graphics[i].raycastTarget = false;
        }

        nameText = CreateText(
            "Name",
            transform,
            def != null ? def.EndName : "?",
            28,
            new Color(1f, 0.92f, 0.72f, 1f));
        SetRect(
            nameText.rectTransform,
            new Vector2(0.05f, 0.02f),
            new Vector2(0.95f, 0.16f),
            Vector2.zero,
            Vector2.zero);

        infoText = CreateText(
            "Info",
            transform,
            BuildInfo(def),
            20,
            new Color(0.82f, 0.82f, 0.82f, 1f));
        SetRect(
            infoText.rectTransform,
            new Vector2(0.05f, 0.14f),
            new Vector2(0.95f, 0.27f),
            Vector2.zero,
            Vector2.zero);

        SetSelected(false);
    }

    public void SetSelected(bool selected)
    {
        if (selectedOutline != null)
            selectedOutline.enabled = selected;
    }

    private string BuildInfo(HeroDef def)
    {
        if (def == null) return string.Empty;

        string sex = def.IsMan ? "男" : "女";
        return sex + "  ·  " + GroupName(def.Group);
    }

    private static string GroupName(Group group)
    {
        switch (group)
        {
            case Group.Wei: return "魏";
            case Group.Shu: return "蜀";
            case Group.Wu: return "吴";
            case Group.Qun: return "群";
            case Group.Shen: return "神";
            default: return "无";
        }
    }

    private Text CreateText(
        string objectName,
        Transform parent,
        string content,
        int size,
        Color color)
    {
        GameObject go = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));

        go.transform.SetParent(parent, false);

        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;

        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(
        RectTransform rect,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
