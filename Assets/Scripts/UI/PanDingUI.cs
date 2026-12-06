using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// 判定阶段 UI。
/// 负责 PanDingBG（延时锦囊判定）和 PanDingBG_simple（八卦阵等简单判定）。
/// </summary>
public class PanDingUI : MonoBehaviour
{
    [Header("延时锦囊判定")]
    [SerializeField] private GameObject bg;          // PanDingBG
    [SerializeField] private Transform origin;       // PanDingBG/Origin
    [SerializeField] private GameObject title;       // PanDingBG/title
    [SerializeField] private Transform result;       // PanDingBG/Result
    [SerializeField] private GameObject resulttext;  // PanDingBG/resulttext

    [Header("简单判定")]
    [SerializeField] private GameObject simpleBG;        // PanDingBG_simple
    [SerializeField] private Transform simpleResult;     // PanDingBG_simple/Result
    [SerializeField] private GameObject simpleTitle;     // PanDingBG_simple/title
    [SerializeField] private GameObject simpleResulttext;// PanDingBG_simple/resulttext

    [Header("判定结果文字")]
    [SerializeField] private GameObject panDingText; // PanDingtext

    public static PanDingUI Instance { get; private set; }

    public Transform OriginRoot => origin;
    public Transform ResultRoot => result;

    /// <summary>最近一次简单判定的结果牌。</summary>
    public CardButton SimpleResult { get; private set; }

    private void Awake()
    {
        Instance = this;

        if (bg != null) bg.SetActive(false);
        if (simpleBG != null) simpleBG.SetActive(false);
        if (panDingText != null) panDingText.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 延时锦囊判定：显示 PanDingBG、title，清空 Origin/Result。
    /// </summary>
    public void ShowBG(string cardName)
    {
        if (bg != null) bg.SetActive(true);

        if (title != null)
        {
            title.SetActive(true);

            Text titleText = title.GetComponent<Text>();
            if (titleText != null)
                titleText.text = cardName;
        }

        ClearChildren(origin);
        ClearChildren(result);

        if (resulttext != null)
            resulttext.SetActive(true);

        if (panDingText != null)
            panDingText.SetActive(false);
    }

    /// <summary>隐藏 PanDingBG。</summary>
    public void HideBG()
    {
        if (bg != null) bg.SetActive(false);
    }

    /// <summary>显示“XX的XXXX生效/失效”。</summary>
    public void ShowText(string content)
    {
        if (panDingText == null) return;

        panDingText.SetActive(true);

        Text text = panDingText.GetComponent<Text>();
        if (text != null)
            text.text = content;
    }

    /// <summary>隐藏 PanDingtext。</summary>
    public void HideText()
    {
        if (panDingText != null)
            panDingText.SetActive(false);
    }

    /// <summary>
    /// 简单判定：用于八卦阵、以后的判定技能。
    ///
    /// 没有 Origin，只做四件事：
    /// 1. 显示 PanDingBG_simple；
    /// 2. 抽牌堆顶一张；
    /// 3. 放到 simpleResult（Result）；
    /// 4. 等待 1 秒后隐藏，并把 CardButton 放进 SimpleResult 属性。
    ///
    /// 外部用法：
    ///
    ///     yield return PanDingUI.Instance.SimpleJudge("八卦阵");
    ///     CardButton result = PanDingUI.Instance.SimpleResult;
    ///
    /// 不询问无懈，不处理判定区，不处理延时锦囊。
    /// </summary>
    public IEnumerator SimpleJudge(string titleText)
    {
        SimpleResult = null;

        if (simpleBG == null)
            yield break;

        if (panDingText != null)
            panDingText.SetActive(false);

        simpleBG.SetActive(true);

        if (simpleTitle != null)
        {
            simpleTitle.SetActive(true);

            Text label = simpleTitle.GetComponent<Text>();
            if (label != null)
                label.text = titleText;
        }

        if (simpleResulttext != null)
            simpleResulttext.SetActive(true);

        ClearChildren(simpleResult);

        if (CardController.Instance == null)
        {
            simpleBG.SetActive(false);
            yield break;
        }

        CardController.DeckCard data =
            CardController.Instance.DrawCard();

        if (string.IsNullOrEmpty(data.prefabName))
        {
            simpleBG.SetActive(false);
            yield break;
        }

        GameObject card = CardController.Instance.SpawnReveal(
            data, simpleResult);

        if (card == null)
        {
            simpleBG.SetActive(false);
            yield break;
        }

        SimpleResult = card.GetComponent<CardButton>();

        yield return new WaitForSeconds(1.8f);

        simpleBG.SetActive(false);

        if (card != null)
        {
            // 判定结果先进公共展示区；由外层 scope 统一 flush。
            if (Mainmanager.manager != null &&
                Mainmanager.manager.playerGeneral != null)
            {
                Mainmanager.manager.playerGeneral.ShowDiscardCard(card);
            }
            else
            {
                CardController.Instance.MoveToDiscard(card);
            }
        }
    }

    /// <summary>清空某个父节点下的所有子物体。</summary>
    private static void ClearChildren(Transform parent)
    {
        if (parent == null) return;

        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);
    }
}
