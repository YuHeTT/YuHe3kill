using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 看牌 UI。
///
/// 场景节点（复制五谷 UI）：
///
/// LookCardUI
/// ├─ CardList
/// ├─ title
/// ├─ Text
/// └─ ActionBar
///    ├─ Confirm
///    ├─ MoveLeft
///    └─ MoveRight
///
/// 只负责：
/// - 显示牌面
/// - 多选
/// - 左右调整顺序
/// - Confirm
///
/// “获得/弃置/置顶/置底/交换”由 LookCardsFlow 根据
/// LookCardsRequest.ConfirmAction 执行。
/// </summary>
[DisallowMultipleComponent]
public sealed class LookCardsUI : MonoBehaviour
{
    public static LookCardsUI Instance { get; private set; }

    private Transform cardList;
    private GameObject title;
    private Text text;
    private GameObject confirmButton;
    private GameObject moveLeftButton;
    private GameObject moveRightButton;
    private Text confirmText;
    private Text leftText;
    private Text rightText;

    private FlowLease handle;
    private bool opened;
    private bool running;

    public bool Confirmed { get; private set; }
    public bool RequireSelection { get; private set; }

    public readonly List<LookCardEntry> Entries =
        new List<LookCardEntry>();

    private void Awake()
    {
        Instance = this;
        BindNodes();
        if (!opened) gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static LookCardsUI Ensure()
    {
        if (Instance != null) return Instance;

        GameObject go = GameObject.Find("LookCardUI");
        if (go == null)
        {
            GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "LookCardUI")
                {
                    go = all[i];
                    break;
                }
            }
        }

        if (go == null) return null;

        WuGuUI old = go.GetComponent<WuGuUI>();
        if (old != null) old.enabled = false;

        LookCardsUI ui = go.GetComponent<LookCardsUI>();
        if (ui == null) ui = go.AddComponent<LookCardsUI>();
        return ui;
    }

    public void Show(
        string titleText,
        string prompt,
        bool requireSelection,
        List<LookCardEntry> entries)
    {
        opened = true;
        BindNodes();

        Confirmed = false;
        RequireSelection = requireSelection;
        running = true;

        gameObject.SetActive(true);

        if (title != null)
        {
            title.SetActive(true);
            Text label = title.GetComponent<Text>();
            if (label != null) label.text = titleText;
        }

        if (cardList != null)
            cardList.gameObject.SetActive(true);

        if (text != null)
        {
            text.gameObject.SetActive(true);
            text.text = prompt;
        }

        if (confirmButton != null)
            confirmButton.SetActive(true);

        if (moveLeftButton != null)
            moveLeftButton.SetActive(true);

        if (moveRightButton != null)
            moveRightButton.SetActive(true);

        ClearList();

        for (int i = 0; i < entries.Count; i++)
        {
            LookCardEntry entry = entries[i];
            if (entry == null || entry.View == null) continue;

            entry.View.SetActive(true);
            entry.View.transform.SetParent(cardList, false);

            CardButton button = entry.View.GetComponent<CardButton>();
            if (button != null)
            {
                // 先恢复手牌可点性，再切到列表用的 Border。
                button.EnableForHand();
                button.SetSelectionStyle(CardSelectionStyle.Border);
                button.SetSelected(false);
            }

            Entries.Add(entry);
            entry.View.transform.SetSiblingIndex(i);
        }

        if (handle == null)
        {
            handle = FlowGate.Begin(
                FlowKind.UI,
                this,
                HandInputMode.Disabled);
        }

        ResponseFlow.SyncUI();
    }

    public void Hide()
    {
        running = false;
        Confirmed = false;
        opened = false;

        if (gameObject != null) gameObject.SetActive(false);

        if (handle != null)
        {
            FlowGate.Release(handle);
            handle = null;
        }

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();
    }

    public List<LookCardEntry> SelectedInOrder()
    {
        List<LookCardEntry> result = new List<LookCardEntry>();
        for (int i = 0; i < Entries.Count; i++)
        {
            LookCardEntry entry = Entries[i];
            if (entry == null || entry.View == null) continue;

            CardButton button = entry.View.GetComponent<CardButton>();
            if (button != null && button.IsSelected)
                result.Add(entry);
        }

        return result;
    }

    private void OnConfirm()
    {
        if (!running) return;

        List<LookCardEntry> selected = SelectedInOrder();
        if (RequireSelection && selected.Count == 0)
        {
            if (text != null)
                text.text = "请先选择牌";
            return;
        }

        Confirmed = true;
        running = false;
    }

    private void MoveSelected(int direction)
    {
        LookCardEntry entry = null;
        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i]?.View == null) continue;
            CardButton b = Entries[i].View.GetComponent<CardButton>();
            if (b != null && b.IsSelected)
            {
                entry = Entries[i];
                break;
            }
        }

        if (entry == null) return;

        int index = Entries.IndexOf(entry);
        int target = Mathf.Clamp(
            index + direction,
            0,
            Entries.Count - 1);

        if (index == target) return;

        Entries.RemoveAt(index);
        Entries.Insert(target, entry);
        entry.View.transform.SetSiblingIndex(target);
    }

    private void BindNodes()
    {
        if (cardList == null)
            cardList = FindDeep(transform, "CardList");

        if (title == null)
            title = FindGameObject(transform, "title");

        if (text == null)
            text = FindText(transform, "Text");

        if (confirmButton == null)
            confirmButton = FindGameObject(transform, "Confirm");

        if (moveLeftButton == null)
            moveLeftButton = FindGameObject(transform, "MoveLeft");

        if (moveRightButton == null)
            moveRightButton = FindGameObject(transform, "MoveRight");

        if (confirmText == null && confirmButton != null)
            confirmText = confirmButton.GetComponentInChildren<Text>();

        if (leftText == null && moveLeftButton != null)
            leftText = moveLeftButton.GetComponentInChildren<Text>();

        if (rightText == null && moveRightButton != null)
            rightText = moveRightButton.GetComponentInChildren<Text>();

        if (confirmButton != null)
        {
            Button b = confirmButton.GetComponent<Button>();
            if (b != null)
            {
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(OnConfirm);
            }
        }

        if (moveLeftButton != null)
        {
            Button b = moveLeftButton.GetComponent<Button>();
            if (b != null)
            {
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(() => MoveSelected(-1));
            }
        }

        if (moveRightButton != null)
        {
            Button b = moveRightButton.GetComponent<Button>();
            if (b != null)
            {
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(() => MoveSelected(1));
            }
        }
    }

    private void ClearList()
    {
        Entries.Clear();
        if (cardList == null) return;

        for (int i = cardList.childCount - 1; i >= 0; i--)
            Destroy(cardList.GetChild(i).gameObject);
    }

    private static GameObject FindGameObject(Transform root, string name)
    {
        Transform t = FindDeep(root, name);
        return t != null ? t.gameObject : null;
    }

    private static Text FindText(Transform root, string name)
    {
        Transform t = FindDeep(root, name);
        return t != null ? t.GetComponent<Text>() : null;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }
}

/// <summary>
/// 看牌列表中的一项。
/// </summary>
public sealed class LookCardEntry
{
    public GameObject View;
    public GameObject Source;          // OtherHand 用
    public CardController.DeckCard Data; // DeckTop/DeckBottom 用
    public bool FromDeck;
}
