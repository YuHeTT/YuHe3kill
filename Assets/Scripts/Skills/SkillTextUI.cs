using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public enum SkillTextAnchor
{
    Player,
    Enemy,
    Center
}

public sealed class SkillTextUI : MonoBehaviour
{
    public static SkillTextUI Instance { get; private set; }

    [Header("Skilltext 的三个子物体")]
    [SerializeField] private Text playerText;
    [SerializeField] private Text enemyText;
    [SerializeField] private Text centerText;

    private readonly Coroutine[] hideRoutines = new Coroutine[3];

    private void Awake()
    {
        Instance = this;

        // 没拖引用时按子物体名字兜底。
        if (playerText == null)
            playerText = transform.Find("player")?.GetComponent<Text>();
        if (enemyText == null)
            enemyText = transform.Find("enemy")?.GetComponent<Text>();
        if (centerText == null)
            centerText = transform.Find("middle")?.GetComponent<Text>();

        // 三个子物体默认隐藏，避免场景里的示例文字露出来。
        HideAllInternal();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 技能调用入口。所有技能共用这三个通道。
    /// duration &lt;= 0 表示不自动隐藏。
    /// </summary>
    public static void ShowText(
        SkillTextAnchor anchor,
        string text,
        Color color,
        float duration = 2f)
    {
        if (Instance == null)
        {
            Debug.LogWarning("[SkillTextUI] 场景里没有 Skilltext 组件。");
            return;
        }

        Instance.ShowInternal(anchor, text, color, duration);
    }

    public static void HideAll()
    {
        if (Instance != null)
            Instance.HideAllInternal();
    }

    /// <summary>
    /// 玩家技能用 Player 通道，敌人技能用 Enemy 通道。
    /// 中间通道留给“不属于任何一方”的提示。
    /// </summary>
    public static SkillTextAnchor AnchorOf(General owner)
    {
        if (Mainmanager.manager == null || owner == null)
            return SkillTextAnchor.Center;

        return owner == Mainmanager.manager.playerGeneral
            ? SkillTextAnchor.Player
            : SkillTextAnchor.Enemy;
    }

    private void ShowInternal(
        SkillTextAnchor anchor,
        string text,
        Color color,
        float duration)
    {
        Text label = GetLabel(anchor);
        if (label == null) return;

        int index = (int)anchor;

        if (hideRoutines[index] != null)
        {
            StopCoroutine(hideRoutines[index]);
            hideRoutines[index] = null;
        }

        label.text = text;
        label.color = color;
        label.gameObject.SetActive(true);

        if (duration > 0f)
            hideRoutines[index] = StartCoroutine(
                HideAfter(anchor, duration));
    }

    private IEnumerator HideAfter(
        SkillTextAnchor anchor,
        float seconds)
    {
        yield return new WaitForSeconds(seconds);

        hideRoutines[(int)anchor] = null;
        HideInternal(anchor);
    }

    private void HideAllInternal()
    {
        for (int i = 0; i < hideRoutines.Length; i++)
        {
            if (hideRoutines[i] != null)
            {
                StopCoroutine(hideRoutines[i]);
                hideRoutines[i] = null;
            }
        }

        HideInternal(SkillTextAnchor.Player);
        HideInternal(SkillTextAnchor.Enemy);
        HideInternal(SkillTextAnchor.Center);
    }

    private void HideInternal(SkillTextAnchor anchor)
    {
        Text label = GetLabel(anchor);
        if (label != null)
            label.gameObject.SetActive(false);
    }

    private Text GetLabel(SkillTextAnchor anchor)
    {
        switch (anchor)
        {
            case SkillTextAnchor.Player: return playerText;
            case SkillTextAnchor.Enemy: return enemyText;
            case SkillTextAnchor.Center: return centerText;
            default: return null;
        }
    }
}
