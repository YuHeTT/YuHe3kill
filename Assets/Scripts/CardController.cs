using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 牌堆、发牌、弃牌堆与卡牌花色/点数显示。
/// 牌堆不再只存 prefab，而是存“prefab 名 + 花色 + 点数”，
/// 这样同名的杀、闪可以各自拥有不同的花色和点数。
/// </summary>
[DisallowMultipleComponent]
public class CardController : MonoBehaviour
{
    [Header("左上角牌堆数量")]
    [SerializeField] private Text deckCountText;   // 拖 Cardcnt/cnt

    [Header("全部卡牌预制体（名字必须与卡牌名一致）")]
    [SerializeField] private List<GameObject> allcard = new List<GameObject>();

    [Header("判定区展示 prefab")]
    [SerializeField] private List<GameObject> pandingPrefabs = new List<GameObject>();

    [Header("手牌区（留空自动查找 PlayerCardlist / Cardlist）")]
    [SerializeField] private Transform playerHand;
    [SerializeField] private Transform enemyHand;

    [Header("敌人牌背（留空自动从 Cardlist 现有的 Back 取）")]
    [SerializeField] private Sprite cardBack;

    [Header("卡牌左上角花色/点数")]
    [Tooltip("按 HeiTao / HongTao / MeiHua / FangKuai 顺序放 4 张花色切图")]
    [SerializeField] private Sprite[] suitSprites = new Sprite[4];

    [Tooltip("点数文字字体；留空自动使用 Arial")]
    [SerializeField] private Font pointFont;

    private const float MoveDuration = 0.3f;
    private const float CardInterval = 0.1f;
    private const string SuitRootName = "SuitUI";

    /// <summary>牌堆中的一张牌：prefab 名 + 花色 + 点数。</summary>
    [System.Serializable]
    public struct DeckCard
    {
        public string prefabName;
        public HuaSe huaSe;
        public int dianShu;
    }

    private readonly List<DeckCard> deck = new List<DeckCard>();
    private readonly List<GameObject> discardPile = new List<GameObject>();
    private Transform hiddenRoot;
    private Transform discardRoot;

    /// <summary>场景里的 CardController，方便外部直接调用发牌。</summary>
    public static CardController Instance { get; private set; }

    /// <summary>当前牌堆剩余张数。</summary>
    public int DeckCount => deck.Count;

    /// <summary>牌背 Sprite，供拼点/看牌 UI 使用。</summary>
    public Sprite CardBack => cardBack;

    /// <summary>当前还能摸到的总牌数：牌堆 + 弃牌堆。</summary>
    public int TotalAvailable => deck.Count + discardPile.Count;

    /// <summary>初始化牌堆、手牌区、弃牌堆与牌背。</summary>
    private void Awake()
    {
        Instance = this;

        hiddenRoot = new GameObject("HiddenCards").transform;
        hiddenRoot.SetParent(transform, false);

        discardRoot = new GameObject("DiscardPile").transform;
        discardRoot.SetParent(transform, false);

        if (playerHand == null) playerHand = FindTransform("PlayerCardlist");
        if (enemyHand == null) enemyHand = FindTransform("Cardlist");

        if (playerHand == null)
            Debug.LogError("[CardController] 找不到玩家手牌区 PlayerCardlist。", this);

        if (enemyHand == null)
            Debug.LogError("[CardController] 找不到敌人手牌区 Cardlist。", this);

        if (cardBack == null) cardBack = FindBackSprite();
        if (cardBack == null)
            Debug.LogWarning("[CardController] 未找到敌人牌背，敌人牌会显示正面。", this);

        ClearHand(playerHand);
        ClearHand(enemyHand);
        BuildDeck();
    }

    /// <summary>销毁时清空单例。</summary>
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>给玩家发 cnt 张牌。</summary>
    public void SendPlayerCard(int cnt)
    {
        StartCoroutine(SendCards(playerHand, cnt, true));
    }

    /// <summary>给敌人发 cnt 张牌。</summary>
    public void SendEnemyCard(int cnt)
    {
        StartCoroutine(SendCards(enemyHand, cnt, false));
    }

    /// <summary>发牌协程：从牌堆取数据，实例化后飞向手牌区。</summary>
    private IEnumerator SendCards(Transform hand, int cnt, bool faceUp)
    {
        if (hand == null || cnt <= 0) yield break;

        // 牌要挂在 Canvas 下才会显示；不能挂在 CardController（不在 Canvas 下）。
        Transform flyLayer = hand.GetComponentInParent<Canvas>()?.transform
            ?? hand.parent
            ?? transform;

        for (int i = 0; i < cnt; i++)
        {
            // 对局已经结束：不要再继续发牌，避免结算界面后还在飞牌/加手牌。
            if (GameController.Instance != null &&
                GameController.Instance.IsGameOver)
                yield break;

            DeckCard data = DrawCard();
            if (string.IsNullOrEmpty(data.prefabName))
            {
                Debug.LogWarning("[CardController] 牌堆已空，停止发牌。", this);
                yield break;
            }

            GameObject card = SpawnCard(data, flyLayer, faceUp);
            if (card == null)
            {
                Debug.LogWarning("[CardController] 找不到卡牌 prefab，停止发牌。", this);
                yield break;
            }

            card.transform.position = transform.position;
            card.transform.localScale = Vector3.one;

            card.transform
                .DOMove(hand.position, MoveDuration)
                .SetEase(Ease.OutQuad)
                .SetLink(card)
                .OnComplete(() =>
                {
                    if (card != null) card.transform.SetParent(hand, true);
                });

            yield return new WaitForSeconds(CardInterval);
        }
    }

    /// <summary>
    /// 设置卡牌正面/背面。
    /// 背面时隐藏左上角花色/点数，正面时显示。
    /// </summary>
    private void SetFace(GameObject card, bool faceUp)
    {
        Image image = card.GetComponent<Image>();
        CardFace face = card.GetComponent<CardFace>();
        if (face == null) face = card.AddComponent<CardFace>();

        face.SetFace(faceUp, cardBack);

        if (image != null) image.raycastTarget = faceUp;

        Toggle toggle = card.GetComponent<Toggle>();
        if (toggle != null)
        {
            toggle.isOn = false;
            toggle.interactable = faceUp;
            toggle.enabled = faceUp;
        }

        CardButton button = card.GetComponent<CardButton>();
        if (button != null) button.enabled = faceUp;

        SetSuitVisible(card, faceUp);
    }

    /// <summary>
    /// 从牌堆顶取一张牌的数据。
    /// 牌堆空时先尝试把弃牌堆洗回；仍为空则返回 default。
    /// </summary>
    public DeckCard DrawCard()
    {
        if (deck.Count == 0)
            ReshuffleDiscard();

        if (deck.Count == 0)
        {
            UpdateDeckCount();
            return default;
        }

        int last = deck.Count - 1;
        DeckCard data = deck[last];
        deck.RemoveAt(last);

        UpdateDeckCount();
        return data;
    }

    /// <summary>刷新左上角牌堆数量文本。</summary>
    private void UpdateDeckCount()
    {
        if (deckCountText != null)
            deckCountText.text = deck.Count.ToString();
    }

    /// <summary>按标准 + 军争 160 张表构建牌堆；缺少 prefab 的牌跳过。</summary>
    private void BuildDeck()
    {
        deck.Clear();

        List<DeckCard> standard = BuildStandardDeck();
        int missing = 0;

        for (int i = 0; i < standard.Count; i++)
        {
            DeckCard data = standard[i];
            if (FindCard(data.prefabName) == null)
            {
                missing++;
                continue;
            }

            deck.Add(data);
        }

        Shuffle(deck);
        UpdateDeckCount();

        Debug.Log($"[CardController] 牌堆构建完成：{deck.Count} 张" +
                  (missing > 0 ? $"，缺少 prefab 的 {missing} 张未加入。" : "。"), this);
    }

    /// <summary>
    /// 标准包 + 军争篇 160 张的完整花色/点数表。
    /// 花色顺序：黑桃、红桃、梅花、方块。
    /// </summary>
    private static List<DeckCard> BuildStandardDeck()
    {
        List<DeckCard> list = new List<DeckCard>();

        // ---------- 基本牌 ----------
        AddCards(list, "Sha", HuaSe.HongTao, 10, 10, 11);
        AddCards(list, "Sha", HuaSe.FangKuai, 6, 7, 8, 9, 10, 13);
        AddCards(list, "Sha", HuaSe.HeiTao, 7, 8, 8, 9, 9, 10, 10);
        AddCards(list, "Sha", HuaSe.MeiHua,
            2, 3, 4, 5, 6, 7, 8, 8, 9, 9, 10, 10, 11, 11);

        AddCards(list, "Shan", HuaSe.FangKuai,
            2, 2, 3, 4, 5, 6, 6, 7, 8, 8, 9, 10, 10, 11, 11, 11);
        AddCards(list, "Shan", HuaSe.HongTao,
            2, 2, 8, 9, 10, 11, 12, 13);

        AddCards(list, "Tao", HuaSe.HongTao, 3, 4, 5, 6, 7, 8, 9, 12);
        AddCards(list, "Tao", HuaSe.FangKuai, 2, 2, 3, 12);

        AddCards(list, "Jiu", HuaSe.MeiHua, 3, 9);
        AddCards(list, "Jiu", HuaSe.HeiTao, 3, 9);
        AddCards(list, "Jiu", HuaSe.FangKuai, 9);

        AddCards(list, "LeiSha", HuaSe.HeiTao, 4, 5, 6, 7, 8);
        AddCards(list, "LeiSha", HuaSe.MeiHua, 5, 6, 7, 8);

        AddCards(list, "HuoSha", HuaSe.FangKuai, 4, 5);
        AddCards(list, "HuoSha", HuaSe.HongTao, 4, 7, 10);

        // ---------- 锦囊 ----------
        AddCards(list, "GuoHeChaiQiao", HuaSe.HeiTao, 3, 4, 12);
        AddCards(list, "GuoHeChaiQiao", HuaSe.MeiHua, 3, 4);
        AddCards(list, "GuoHeChaiQiao", HuaSe.HongTao, 12);

        AddCards(list, "ShunShouQianYang", HuaSe.FangKuai, 3, 4);
        AddCards(list, "ShunShouQianYang", HuaSe.HeiTao, 3, 4, 12);

        AddCards(list, "WuZhongShengYou", HuaSe.HongTao, 7, 8, 9, 12);

        AddCards(list, "WuXieKeJi", HuaSe.HeiTao, 11, 13);
        AddCards(list, "WuXieKeJi", HuaSe.MeiHua, 12, 13);
        AddCards(list, "WuXieKeJi", HuaSe.FangKuai, 12);
        AddCards(list, "WuXieKeJi", HuaSe.HongTao, 1, 13);

        AddCards(list, "NanManRuQin", HuaSe.HeiTao, 7, 13);
        AddCards(list, "NanManRuQin", HuaSe.MeiHua, 7);
        AddCards(list, "WanJianQiFa", HuaSe.HongTao, 1);

        AddCards(list, "JueDou", HuaSe.HeiTao, 1);
        AddCards(list, "JueDou", HuaSe.FangKuai, 1);
        AddCards(list, "JueDou", HuaSe.MeiHua, 1);

        AddCards(list, "LeBuSiShu", HuaSe.HongTao, 6);
        AddCards(list, "LeBuSiShu", HuaSe.HeiTao, 6);
        AddCards(list, "LeBuSiShu", HuaSe.MeiHua, 6);

        AddCards(list, "BingLiangCunDuan", HuaSe.MeiHua, 4);
        AddCards(list, "BingLiangCunDuan", HuaSe.HeiTao, 10);

        AddCards(list, "JieDaoShaRen", HuaSe.MeiHua, 12, 13);
        AddCards(list, "WuGuFengDeng", HuaSe.HongTao, 3, 4);
        AddCards(list, "TaoYuanJieYi", HuaSe.HongTao, 1);

        AddCards(list, "ShanDian", HuaSe.HeiTao, 1);
        AddCards(list, "ShanDian", HuaSe.HongTao, 12);

        AddCards(list, "HuoGong", HuaSe.HongTao, 2, 3, 12);
        AddCards(list, "TieSuoLianHuan", HuaSe.HeiTao, 11, 12);
        AddCards(list, "TieSuoLianHuan", HuaSe.MeiHua, 10, 11, 12, 13);

        // ---------- 装备 ----------
        AddCards(list, "ZhuGeLianNu", HuaSe.FangKuai, 1);
        AddCards(list, "ZhuGeLianNu", HuaSe.MeiHua, 1);
        AddCards(list, "BaGuaZhen", HuaSe.HeiTao, 2);
        AddCards(list, "BaGuaZhen", HuaSe.MeiHua, 2);
        AddCards(list, "TengJia", HuaSe.MeiHua, 2);
        AddCards(list, "TengJia", HuaSe.HeiTao, 2);

        AddCards(list, "CiXiongShuangJian", HuaSe.HeiTao, 2);
        AddCards(list, "QingGangJian", HuaSe.HeiTao, 6);
        AddCards(list, "GuanShiFu", HuaSe.FangKuai, 5);
        AddCards(list, "QingLongYanYueDao", HuaSe.HeiTao, 5);
        AddCards(list, "ZhangBaSheMao", HuaSe.HeiTao, 12);
        AddCards(list, "HanBingJian", HuaSe.HeiTao, 2);
        AddCards(list, "RenWangDun", HuaSe.MeiHua, 2);
        AddCards(list, "GuDingDao", HuaSe.HeiTao, 1);
        AddCards(list, "ZhuQueYuShan", HuaSe.FangKuai, 1);
        AddCards(list, "BaiYinShiZi", HuaSe.MeiHua, 1);
        AddCards(list, "FangTianHuaJi", HuaSe.FangKuai, 12);
        AddCards(list, "QiLinGong", HuaSe.HongTao, 5);

        // 当前工程用 JiaMa / JianMa 作为坐骑通用 prefab。
        AddCards(list, "JiaMa", HuaSe.HongTao, 13);   // 爪黄飞电
        AddCards(list, "JiaMa", HuaSe.HeiTao, 5);     // 绝影
        AddCards(list, "JiaMa", HuaSe.MeiHua, 5);     // 的卢
        AddCards(list, "JiaMa", HuaSe.FangKuai, 13);  // 骅骝

        AddCards(list, "JianMa", HuaSe.HongTao, 5);   // 赤兔
        AddCards(list, "JianMa", HuaSe.HeiTao, 13);   // 大宛
        AddCards(list, "JianMa", HuaSe.FangKuai, 13); // 紫骍

        return list;
    }

    /// <summary>把一组点数按同一花色加入牌堆表。</summary>
    private static void AddCards(
        List<DeckCard> list,
        string prefabName,
        HuaSe suit,
        params int[] points)
    {
        for (int i = 0; i < points.Length; i++)
        {
            list.Add(new DeckCard
            {
                prefabName = prefabName,
                huaSe = suit,
                dianShu = points[i]
            });
        }
    }

    /// <summary>按名字查找 Allcard 里的 prefab。</summary>
    public GameObject FindCard(string cardName)
    {
        for (int i = 0; i < allcard.Count; i++)
        {
            if (allcard[i] != null && allcard[i].name == cardName)
                return allcard[i];
        }

        return null;
    }

    /// <summary>按名字查找场景里的 Transform。</summary>
    private static Transform FindTransform(string objectName)
    {
        GameObject go = GameObject.Find(objectName);
        return go != null ? go.transform : null;
    }

    /// <summary>从敌人手牌区里取一张 Back 牌的 Sprite 作为牌背。</summary>
    private Sprite FindBackSprite()
    {
        if (enemyHand == null) return null;

        for (int i = 0; i < enemyHand.childCount; i++)
        {
            Transform child = enemyHand.GetChild(i);
            if (!child.name.StartsWith("Back")) continue;

            Image image = child.GetComponent<Image>();
            if (image != null) return image.sprite;
        }

        return null;
    }

    /// <summary>清空一个手牌区，销毁其中的卡牌实例。</summary>
    private static void ClearHand(Transform hand)
    {
        if (hand == null) return;

        for (int i = hand.childCount - 1; i >= 0; i--)
        {
            GameObject card = hand.GetChild(i).gameObject;
            card.SetActive(false);
            Destroy(card);
        }
    }

    /// <summary>Fisher-Yates 洗牌，支持任意列表。</summary>
    private static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    /// <summary>
    /// 展示牌堆顶 count 张牌。
    /// 用于五谷丰登、判定等需要亮出牌面的场景。
    /// </summary>
    public List<GameObject> RevealTopCards(int count, Transform parent)
    {
        List<GameObject> result = new List<GameObject>();

        for (int i = 0; i < count; i++)
        {
            DeckCard data = DrawCard();
            if (string.IsNullOrEmpty(data.prefabName)) break;

            GameObject card = SpawnCard(data, parent, true);
            if (card == null) break;

            result.Add(card);
        }

        return result;
    }

    /// <summary>给 P22 判定使用：抽一张牌并以正面生成。</summary>
    public GameObject SpawnReveal(DeckCard data, Transform parent)
    {
        return SpawnCard(data, parent, true);
    }

    /// <summary>
    /// 看牌用：从牌堆顶取出 count 张，不洗牌、不触发弃牌堆重洗。
    /// 返回顺序：第一个元素是原牌堆顶。
    /// </summary>
    public List<DeckCard> TakeTopForLook(int count)
    {
        List<DeckCard> result = new List<DeckCard>();
        for (int i = 0; i < count && deck.Count > 0; i++)
        {
            int last = deck.Count - 1;
            result.Add(deck[last]);
            deck.RemoveAt(last);
        }

        UpdateDeckCount();
        return result;
    }

    /// <summary>
    /// 看牌用：从牌堆底取出 count 张。
    /// 返回顺序：第一个元素是最靠近牌堆底的牌。
    /// </summary>
    public List<DeckCard> TakeBottomForLook(int count)
    {
        List<DeckCard> result = new List<DeckCard>();
        for (int i = 0; i < count && deck.Count > 0; i++)
        {
            result.Add(deck[0]);
            deck.RemoveAt(0);
        }

        UpdateDeckCount();
        return result;
    }

    /// <summary>
    /// 放回牌堆顶。cards[0] 成为下一次摸到的牌。
    /// </summary>
    public void ReturnTopForLook(List<DeckCard> cards)
    {
        if (cards == null) return;

        // deck 末尾是牌堆顶，所以倒序 Add。
        for (int i = cards.Count - 1; i >= 0; i--)
            deck.Add(cards[i]);

        UpdateDeckCount();
    }

    /// <summary>
    /// 放回牌堆底。cards[0] 成为最靠近牌堆底的第一张。
    /// </summary>
    public void ReturnBottomForLook(List<DeckCard> cards)
    {
        if (cards == null) return;

        for (int i = cards.Count - 1; i >= 0; i--)
            deck.Insert(0, cards[i]);

        UpdateDeckCount();
    }

    /// <summary>看牌 UI 用的正面卡牌实例。</summary>
    public GameObject SpawnLookCard(DeckCard data, Transform parent)
    {
        return SpawnCard(data, parent, true);
    }


    //查找判定区展示牌预制体
    public GameObject FindPanDingPrefab(string cardName)
    {
        for (int i = 0; i < pandingPrefabs.Count; i++)
        {
            if (pandingPrefabs[i] != null &&
                pandingPrefabs[i].name == cardName)
                return pandingPrefabs[i];
        }

        return null;
    }

    /// <summary>把卡牌实例放进弃牌堆，并隐藏。</summary>
    public void MoveToDiscard(GameObject card)
    {
        if (card == null) return;

        card.SetActive(false);
        card.transform.SetParent(discardRoot, false);
        discardPile.Add(card);
    }

    /// <summary>
    /// 牌堆为空时，把弃牌堆实例洗回牌堆。
    /// 花色/点数从 CardButton 读回，不能只按 prefab 名恢复。
    /// </summary>
    private void ReshuffleDiscard()
    {
        if (discardPile.Count == 0) return;

        int moved = 0;

        for (int i = 0; i < discardPile.Count; i++)
        {
            GameObject discard = discardPile[i];
            if (discard == null) continue;

            GameObject prefab = FindCard(discard.name);
            if (prefab == null)
            {
                Destroy(discard);
                continue;
            }

            CardButton button = discard.GetComponent<CardButton>();
            deck.Add(new DeckCard
            {
                prefabName = discard.name,
                huaSe = button != null ? button.huase : HuaSe.HeiTao,
                dianShu = button != null ? button.dianshu : 1
            });

            moved++;
            Destroy(discard);
        }

        discardPile.Clear();
        Shuffle(deck);
        UpdateDeckCount();

        Debug.Log($"[CardController] 弃牌堆洗回牌堆：{moved} 张，当前牌堆 {deck.Count} 张。", this);
    }

    /// <summary>
    /// 隐藏装备槽里的卡牌，同时恢复正面。
    /// 装备槽显示件再次拿出时应该看到正面花色/点数。
    /// </summary>
    public void HideEquippedCard(GameObject card)
    {
        if (card == null) return;

        CardButton button = card.GetComponent<CardButton>();
        if (button != null)
        {
            button.SetSelected(false);
            button.DisableForDisplay();
        }

        CardFace face = card.GetComponent<CardFace>();
        if (face != null) face.ShowFront();

        SetSuitVisible(card, true);
        card.SetActive(false);
        card.transform.SetParent(hiddenRoot, false);
    }

    /// <summary>把卡牌放进手牌区，并按正面/背面刷新表现。</summary>
    public void MoveToHand(GameObject card, bool faceUp)
    {
        if (card == null) return;

        card.SetActive(true);
        card.transform.SetParent(faceUp ? playerHand : enemyHand, false);
        SetFace(card, faceUp);

        CardButton button = card.GetComponent<CardButton>();
        if (button != null)
        {
            if (faceUp) button.EnableForHand();
            else button.DisableForDisplay();
        }
    }

    /// <summary>
    /// 实例化一张牌，并写入 CardButton 的花色/点数和左上角 UI。
    /// </summary>
    private GameObject SpawnCard(DeckCard data, Transform parent, bool faceUp)
    {
        if (string.IsNullOrEmpty(data.prefabName)) return null;

        GameObject prefab = FindCard(data.prefabName);
        if (prefab == null) return null;

        GameObject card = Instantiate(prefab, parent, false);
        card.name = prefab.name;
        card.transform.localScale = Vector3.one;

        CardButton button = card.GetComponent<CardButton>();
        if (button != null)
        {
            button.huase = data.huaSe;
            button.dianshu = data.dianShu;
        }

        CreateSuitUI(card, data);
        SetFace(card, faceUp);

        // 每张牌生成时统一补特殊手牌表现组件。
        // 不需要逐个修改所有卡牌 prefab。
        SpecialHandCardView.Ensure(card, faceUp);

        return card;
    }

    /// <summary>
    /// 在卡牌左上角创建（或复用）花色 Image 和点数 Text。
    /// 只在 CardController 内完成，不依赖额外脚本。
    /// </summary>
    private void CreateSuitUI(GameObject card, DeckCard data)
    {
        Transform old = card.transform.Find(SuitRootName);
        GameObject root;

        if (old != null)
        {
            root = old.gameObject;
        }
        else
        {
            root = new GameObject(SuitRootName, typeof(RectTransform));
            root.transform.SetParent(card.transform, false);

            RectTransform rootRect = root.GetComponent<RectTransform>();

            // 锚点/轴心都在卡牌左上角：
            // anchoredPosition.x 正数向右，负数向左；
            // anchoredPosition.y 正数向上，负数向下。
            // 原 (6,-6) 向右下各偏 6；现在再右 20、下 20。
            rootRect.anchorMin = new Vector2(0f, 1f);
            rootRect.anchorMax = new Vector2(0f, 1f);
            rootRect.pivot = new Vector2(0f, 1f);
            rootRect.anchoredPosition = new Vector2(20f, -18f);
            rootRect.sizeDelta = new Vector2(34f, 54f);

            GameObject suitObject = new GameObject("Suit", typeof(RectTransform), typeof(Image));
            suitObject.transform.SetParent(root.transform, false);

            RectTransform suitRect = suitObject.GetComponent<RectTransform>();
            suitRect.anchorMin = new Vector2(0f, 1f);
            suitRect.anchorMax = new Vector2(0f, 1f);
            suitRect.pivot = new Vector2(0f, 1f);
            suitRect.anchoredPosition = Vector2.zero;
            suitRect.sizeDelta = new Vector2(24f, 24f);

            Image suitImage = suitObject.GetComponent<Image>();
            suitImage.raycastTarget = false;
            suitImage.preserveAspect = true;

            GameObject pointObject = new GameObject("Point", typeof(RectTransform), typeof(Text));
            pointObject.transform.SetParent(root.transform, false);

            RectTransform pointRect = pointObject.GetComponent<RectTransform>();
            pointRect.anchorMin = new Vector2(0f, 1f);
            pointRect.anchorMax = new Vector2(0f, 1f);
            pointRect.pivot = new Vector2(0f, 1f);
            pointRect.anchoredPosition = new Vector2(0f, -24f);
            pointRect.sizeDelta = new Vector2(22f, 24f);

            Text pointText = pointObject.GetComponent<Text>();
            pointText.raycastTarget = false;
            pointText.alignment = TextAnchor.MiddleCenter;
            pointText.fontSize = 20;
            pointText.fontStyle = FontStyle.Bold;
            pointText.color = Color.black;
            pointText.horizontalOverflow = HorizontalWrapMode.Overflow;
            pointText.verticalOverflow = VerticalWrapMode.Overflow;

            Font font = pointFont;
            if (font == null && deckCountText != null)
                font = deckCountText.font;
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            pointText.font = font;
        }

        Image suit = root.transform.Find("Suit")?.GetComponent<Image>();
        Text point = root.transform.Find("Point")?.GetComponent<Text>();

        if (suit != null &&
            suitSprites != null &&
            (int)data.huaSe >= 0 &&
            (int)data.huaSe < suitSprites.Length)
        {
            suit.sprite = suitSprites[(int)data.huaSe];
        }

        if (point != null)
            point.text = PointToString(data.dianShu);

        CardSuitVisibility visibility = card.GetComponent<CardSuitVisibility>();
        if (visibility == null)
            visibility = card.AddComponent<CardSuitVisibility>();

        visibility.Init(card.GetComponent<Image>(), root, cardBack);
    }

    /// <summary>立即显示/隐藏卡牌左上角花色和点数。</summary>
    private static void SetSuitVisible(GameObject card, bool visible)
    {
        Transform suit = card.transform.Find(SuitRootName);
        if (suit != null)
            suit.gameObject.SetActive(visible);
    }

    /// <summary>把 1..13 转成 A、2..10、J、Q、K。</summary>
    private static string PointToString(int point)
    {
        if (point == 1) return "A";
        if (point == 11) return "J";
        if (point == 12) return "Q";
        if (point == 13) return "K";
        return point.ToString();
    }
}

/// <summary>
/// 根据卡牌当前 Image.sprite 自动控制左上角花色/点数显隐。
/// 用于 CardFace.ShowFront() 等绕过 CardController.SetFace 的路径，
/// 避免牌背状态残留花色和点数。
/// </summary>
[DisallowMultipleComponent]
public class CardSuitVisibility : MonoBehaviour
{
    [SerializeField] private Image cardImage;
    [SerializeField] private GameObject suitRoot;
    [SerializeField] private Sprite backSprite;

    /// <summary>缓存卡牌 Image、花色根节点和牌背 Sprite。</summary>
    public void Init(Image image, GameObject root, Sprite back)
    {
        cardImage = image;
        suitRoot = root;
        backSprite = back;
    }

    /// <summary>场景实例被克隆时，重新解析本卡牌的 Image 和 SuitUI。</summary>
    private void Awake()
    {
        // 克隆时序列化引用可能仍指向源卡牌，必须重新绑定到本卡牌。
        cardImage = GetComponent<Image>();

        Transform root = transform.Find("SuitUI");
        if (root != null) suitRoot = root.gameObject;
    }

    /// <summary>每帧末根据当前牌面同步花色/点数显隐。</summary>
    private void LateUpdate()
    {
        if (cardImage == null || suitRoot == null) return;

        bool show = backSprite == null || cardImage.sprite != backSprite;
        if (suitRoot.activeSelf != show)
            suitRoot.SetActive(show);
    }
}
