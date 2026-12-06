using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 卡牌悬停说明：指针移入时在光标处显示该牌的规则文本，移出时隐藏。
/// <para>
/// 关于 <see cref="IPointerEnterHandler"/> / <see cref="IPointerExitHandler"/>：
/// 这是 uGUI 的指针事件接口（Unity 4.6 引入，2022.3 LTS 仍是官方推荐做法），
/// 由 EventSystem 在射线命中本物体时直接调用，不经过反射。
/// 生效前提：本物体上有 Graphic 且 Raycast Target 勾选、父级有 Canvas、场景内有 EventSystem。
/// </para>
/// </summary>
[DisallowMultipleComponent]
public sealed class CardUIDisPlay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const string TooltipObjectName = "CardTextBG";

    [Header("提示框：留空则自动查找场景中的 CardTextBG")]
    [SerializeField] private RectTransform tooltipRoot;
    [SerializeField] private Image tooltipBackground;
    [SerializeField] private Text tooltipText;

    [Header("外观")]
    [SerializeField] private Color backgroundColor = Color.white;
    [SerializeField] private Color textColor = Color.black;
    [SerializeField] private Vector2 cursorOffset = new Vector2(18f, -18f);

    private bool isShowing;

    // 提示框全局只有一个，引用缓存在静态字段里，避免每张手牌各查一次场景
    private static RectTransform s_root;
    private static Image s_background;
    private static Text s_text;

    private void Awake()
    {
        if (tooltipRoot == null || tooltipBackground == null || tooltipText == null)
        {
            if (s_root == null) ResolveTooltipFromScene();
            if (tooltipRoot == null) tooltipRoot = s_root;
            if (tooltipBackground == null) tooltipBackground = s_background;
            if (tooltipText == null) tooltipText = s_text;
        }

        // 提示框跟着光标走。它自己若还接收射线，就会把指针从卡牌上抢过来，
        // 触发 OnPointerExit → 隐藏 → 指针落回卡牌 → 再进入，形成闪烁。
        if (tooltipBackground != null) tooltipBackground.raycastTarget = false;
        if (tooltipText != null) tooltipText.raycastTarget = false;

        SetVisible(false);
    }

    private void OnDisable()
    {
        // 卡牌在悬停状态下被销毁或回收时，别把提示框留在屏幕上
        if (isShowing) SetVisible(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // 不缓存 gameObject.name：Instantiate 之后 CardController 会立刻改名，
        // 而 Awake 早于改名执行；出牌、被抽走时名字也会变，必须用当前名字查表。
        if (!CardRuleText.TryGet(gameObject.name, out string rule))
        {
            SetVisible(false);
            return;
        }

        if (tooltipText != null) tooltipText.text = rule;
        PlaceTooltip(eventData.position, eventData.enterEventCamera);
        SetVisible(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetVisible(false);
    }

    /// <summary>把屏幕坐标换成提示框父节点的局部坐标，Overlay 与 Camera 两种 Canvas 都成立。</summary>
    private void PlaceTooltip(Vector2 screenPosition, Camera eventCamera)
    {
        if (tooltipRoot == null) return;

        Vector2 target = screenPosition + cursorOffset;
        var parent = tooltipRoot.parent as RectTransform;

        if (parent != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, target, eventCamera, out Vector2 local))
        {
            // local 是相对父节点轴心的坐标，写 localPosition 才与它对齐；
            // 写 anchoredPosition 会再叠加一次锚点偏移，非居中锚点时会偏出去。
            tooltipRoot.localPosition = local;
            return;
        }

        // 拿不到父节点时退化为屏幕坐标，与旧写法的表现一致
        tooltipRoot.position = target;
    }

    private void SetVisible(bool visible)
    {
        isShowing = visible;
        if (tooltipBackground != null) tooltipBackground.color = WithAlpha(backgroundColor, visible);
        if (tooltipText != null) tooltipText.color = WithAlpha(textColor, visible);
    }

    private static Color WithAlpha(Color color, bool visible)
    {
        color.a = visible ? color.a : 0f;
        return color;
    }

    private static void ResolveTooltipFromScene()
    {
        GameObject go = GameObject.Find(TooltipObjectName);
        if (go == null) return;

        s_root = go.transform as RectTransform;
        s_background = go.GetComponent<Image>();
        if (go.transform.childCount > 0) s_text = go.transform.GetChild(0).GetComponent<Text>();
    }
}

/// <summary>
/// 卡牌 ID → 规则文本。静态只读字典，全工程只构造一次。
/// 卡牌 ID 与 GameObject.name、音频文件名保持一致，改文案只需改这里。
/// </summary>
internal static class CardRuleText
{
    private static readonly Dictionary<string, string> Rules =
        new Dictionary<string, string>(System.StringComparer.Ordinal)
        {
            { "Jiu", "出牌阶段或一名角色濒死时可以打出，回复一点体力。" },
            { "Sha", "你的出牌阶段，对除你外，你攻击范围内的一名角色使用，效果是对该角色造成1点伤害。" },
            { "Shan", "当你受到【杀】的攻击时，你可以使用一张【闪】来抵消【杀】的效果。" },
            { "Tao", "回复1点体力" },
            { "WuXieKeJi", "在一张锦囊牌生效前，抵消此牌对一名角色产生的效果，也可以抵消另一张【无懈可击】。" },
            { "JieDaoShaRen", "出牌阶段，对装备区里有武器牌的其他角色A使用 ，且其攻击范围内有可以使用【杀】的目标B。A需对B使用一张【杀】，否则你获取A装备区里的武器牌。" },
            { "WanJianQiFa", "出牌阶段，除自身角色外其他角色需打出一张【闪】，否则受到1点伤害。" },
            { "NanManRuQin", "出牌阶段，除自身角色外其他角色需打出一张【杀】，否则受到1点伤害。" },
            { "WuZhongShengYou", "出牌阶段，使用后，自己可以摸两张牌。" },
            { "ShunShouQianYang", "出牌阶段，对距离为1且区域里有牌的一名其他角色使用。可以获得其区域里的一张牌。" },
            { "GuoHeChaiQiao", "出牌阶段，对区域里有牌的一名其他角色使用。可以弃置其区域里的一张牌。" },
            { "JueDou", "出牌阶段，对一名其他角色使用。由其开始，其与你轮流打出一张。" },
            { "CiXiongShuangJian", "攻击范围：2。\n武器特效：你使用【杀】时，指定了一名异性角色后，在【杀】结算前，你可以令对方选择一项：自己弃一张手牌或者让你从牌堆摸一张牌。" },
            { "BaiYinShiZi", "防具效果：每次你受到伤害时，最多承受1点伤害（防止多余的伤害）；当你失去装备区里的白银狮子时，你回复1点体力。" },
            { "BaGuaZhen", "防具效果：每当你需要使用（或打出）一张【闪】时，你可以进行一次判定：若结果为红色，则视为你使用（或打出）了一张【闪】；若为黑色，则你仍可从手牌里使用（或打出）" },
            { "GuanShiFu", "攻击范围：3。\n武器特效：目标角色使用【闪】抵消你使用【杀】的效果时，你可以弃两张牌，则【杀】依然造成伤害。" },
            { "JiaMa", "装备效果：其他角色计算与你的距离时，始终+1。" },
            { "JianMa", "装备效果：其他角色计算与你的距离时，始终-1。" },
            { "QiLinGong", "攻击范围：5。\n武器特效：你使用【杀】对目标角色造成伤害时，你可以将其装备区里的一匹马弃置。" },
            { "QingGangJian", "攻击范围：2。\n武器特效：锁定技，每当你使用【杀】时，无视目标角色的防具。" },
            { "QingLongYanYueDao", "攻击范围：3。\n武器技能：当你使用的【杀】被抵消时，你可以立即对相同的目标再使用一张【杀】。" },
            { "ZhangBaSheMao", "攻击范围：3。\n武器特效：当你需要使用（或打出）一张【杀】时，你可以将两张手牌当一张【杀】使用（或打出）。" },
            { "ZhuGeLianNu", "攻击范围：1。\n武器特效：出牌阶段，你可以使用任意张【杀】。" },
            { "ZhuQueYuShan", "攻击范围：4。\n武器特效：你可以将你的任一普通杀当作具火焰伤害的杀来使用。" },
        };

    public static bool TryGet(string cardId, out string rule)
    {
        return Rules.TryGetValue(cardId, out rule);
    }
}
