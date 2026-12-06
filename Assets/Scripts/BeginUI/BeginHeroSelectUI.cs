using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Begin 场景的选将控制器。
/// 场景结构由 Begin.unity 提供，本脚本只负责：
///   - 往 EnemyList / PlayerList 里生成武将卡片；
///   - 绑定两个搜索框；
///   - 维护双方选择；
///   - 开始游戏。
/// </summary>
public sealed class BeginHeroSelectUI : MonoBehaviour
{
    [Header("场景引用")]
    [SerializeField] private Transform enemyList;
    [SerializeField] private Transform playerList;

    [SerializeField] private InputField enemySearch;
    [SerializeField] private InputField playerSearch;

    [SerializeField] private Button startButton;
    [SerializeField] private Text hintText;

    [Header("先手选择")]
    [SerializeField] private Button enemyFirstButton;

    private bool enemyFirst;
    private Color enemyFirstNormalColor;

    private static readonly string[] AllowedHeroIds =
    {
        "ZhouYu_Jie",
        "SunQuan_Jie",
        "ZhuGeLiang_Jie",
        "LiuBei",
        "XiaHouDun_Jie",
        "HuangGai",
        "DY2",
        "XuYuCheng",
        "ZhengYanLin",
        "GuanGe",
        "WangLuQi",
        "TongJiaLin"
    };

    private Font font;

    private readonly List<BeginHeroCardView> enemyCards =
        new List<BeginHeroCardView>();
    private readonly List<BeginHeroCardView> playerCards =
        new List<BeginHeroCardView>();

    private BeginHeroCardView enemySelected;
    private BeginHeroCardView playerSelected;

    private bool loading;

    private void Awake()
    {
        font = GetFont();

        if (startButton != null)
        {
            startButton.onClick.RemoveAllListeners();
            startButton.onClick.AddListener(StartBattle);
            startButton.interactable = false;
        }

        // 场景里的 enemyfirst 按钮不需要手动拖引用。
        if (enemyFirstButton == null)
        {
            GameObject go = GameObject.Find("enemyfirst");
            if (go != null)
                enemyFirstButton = go.GetComponent<Button>();
        }

        if (enemyFirstButton != null)
        {
            Image image = enemyFirstButton.image;
            if (image == null)
                image = enemyFirstButton.targetGraphic as Image;

            if (image != null)
                enemyFirstNormalColor = image.color;

            enemyFirstButton.onClick.RemoveAllListeners();
            enemyFirstButton.onClick.AddListener(ToggleEnemyFirst);
            RefreshEnemyFirstVisual();
        }

        if (enemySearch != null)
            enemySearch.onValueChanged.AddListener(
                text => FilterCards(enemyCards, text));

        if (playerSearch != null)
            playerSearch.onValueChanged.AddListener(
                text => FilterCards(playerCards, text));

        BuildCards(enemyList, enemyCards, true);
        BuildCards(playerList, playerCards, false);

        RefreshStartButton();
    }

    private Font GetFont()
    {
        if (startButton != null)
        {
            Text label = startButton.GetComponentInChildren<Text>(true);
            if (label != null && label.font != null)
                return label.font;
        }

        Font loaded = Resources.Load<Font>("BeginUI/fzbw");
        if (loaded != null) return loaded;

        return Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft YaHei", "SimHei", "Arial" }, 24);
    }

    private void BuildCards(
        Transform parent,
        List<BeginHeroCardView> cards,
        bool enemy)
    {
        if (parent == null)
        {
            Debug.LogError("[BeginUI] 未绑定 EnemyList / PlayerList。", this);
            return;
        }

        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);

        for (int i = 0; i < AllowedHeroIds.Length; i++)
        {
            string id = AllowedHeroIds[i];
            HeroDef def = HeroDatabase.Get(id);
            if (def == null) continue;

            GameObject prefab = Resources.Load<GameObject>(
                "WuJiang/" + id);

            GameObject cardGO = new GameObject(
                "Card_" + id,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button),
                typeof(BeginHeroCardView));

            cardGO.transform.SetParent(parent, false);

            // 卡片尺寸/位置全部交给列表的 GridLayoutGroup，
            // 脚本只负责添加选项和绑定数据。
            BeginHeroCardView card =
                cardGO.GetComponent<BeginHeroCardView>();

            card.Setup(
                def,
                prefab,
                font,
                selected => OnCardSelected(selected, enemy));

            cards.Add(card);
        }
    }

    private void OnCardSelected(BeginHeroCardView card, bool enemy)
    {
        List<BeginHeroCardView> cards = enemy ? enemyCards : playerCards;

        for (int i = 0; i < cards.Count; i++)
            cards[i].SetSelected(cards[i] == card);

        if (enemy)
            enemySelected = card;
        else
            playerSelected = card;

        RefreshStartButton();
    }

    private void FilterCards(
        List<BeginHeroCardView> cards,
        string text)
    {
        string query = (text ?? string.Empty).Trim();

        for (int i = 0; i < cards.Count; i++)
        {
            BeginHeroCardView card = cards[i];
            bool visible =
                string.IsNullOrEmpty(query) ||
                (card.Def != null &&
                 !string.IsNullOrEmpty(card.Def.EndName) &&
                 card.Def.EndName == query);

            card.gameObject.SetActive(visible);
        }
    }

    private void RefreshStartButton()
    {
        if (startButton == null) return;

        bool ready = enemySelected != null &&
                     playerSelected != null &&
                     !loading;

        startButton.interactable = ready;

        if (hintText != null)
        {
            hintText.text = ready
                ? "双方已选择，可以开始"
                : "请分别选择敌方和玩家武将";
        }
    }

    private void ToggleEnemyFirst()
    {
        enemyFirst = !enemyFirst;
        RefreshEnemyFirstVisual();
    }

    private void RefreshEnemyFirstVisual()
    {
        if (enemyFirstButton == null) return;

        Image image = enemyFirstButton.image;
        if (image == null)
            image = enemyFirstButton.targetGraphic as Image;

        if (image != null)
        {
            image.color = enemyFirst
                ? new Color(1f, 0.82f, 0.18f, 1f)
                : enemyFirstNormalColor;
        }

        Text label = enemyFirstButton.GetComponentInChildren<Text>(true);
        if (label != null)
            label.text = enemyFirst ? "敌人先手" : "玩家先手";
    }

    private void StartBattle()
    {
        if (loading) return;
        if (enemySelected == null || playerSelected == null) return;

        loading = true;

        if (startButton != null)
            startButton.interactable = false;

        BattleSelection.Set(
            playerSelected.Def,
            LoadPrefab(playerSelected.Def),
            enemySelected.Def,
            LoadPrefab(enemySelected.Def),
            enemyFirst);

        SceneManager.LoadScene("SampleScene");
    }

    private static GameObject LoadPrefab(HeroDef def)
    {
        if (def == null || string.IsNullOrEmpty(def.Id))
            return null;

        return Resources.Load<GameObject>("WuJiang/" + def.Id);
    }
}
