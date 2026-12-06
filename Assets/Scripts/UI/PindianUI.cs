using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 拼点 UI。
///
/// 场景节点：
///
/// PinDianUI
/// ├─ PinDianBG
/// │  ├─ Source
/// │  ├─ Target
/// │  ├─ title
/// │  ├─ SourceName
/// │  └─ TargetName
/// └─ PinDianSet
///    ├─ Confirm
///    └─ Text
///
/// 注意：
/// PinDianUI 是复制火攻面板得到的，根节点可能仍带 HuoGongUI。
/// Ensure() 会禁用 HuoGongUI，避免两个脚本抢面板。
/// </summary>
[DisallowMultipleComponent]
public sealed class PindianUI : MonoBehaviour
{
    public static PindianUI Instance { get; private set; }

    private GameObject bg;
    private GameObject setRoot;
    private Transform sourceSlot;
    private Transform targetSlot;
    private Text titleText;
    private Text sourceNameText;
    private Text targetNameText;
    private GameObject confirmButton;
    private Text text;

    private GameObject sourceView;
    private GameObject targetView;
    private bool opened;

    private General currentSelector;
    private FlowLease handle;

    public bool Confirmed { get; private set; }
    public GameObject SelectedCard { get; private set; }

    /// <summary>清空上一次选择，避免目标 AI 误读发起者的牌。</summary>
    public void ClearSelection()
    {
        Confirmed = false;
        SelectedCard = null;
        currentSelector = null;
    }

    /// <summary>AI 选牌时直接写入实际牌并视为已确认。</summary>
    public void SetAISelection(GameObject card)
    {
        SelectedCard = card;
        Confirmed = true;
        currentSelector = null;
    }

    private void Awake()
    {
        Instance = this;
        BindNodes();

        // 如果 Ensure() 在 inactive 对象上 AddComponent，
        // Awake 可能延迟到 Begin() 的 SetActive(true) 才执行。
        // opened 防止 Awake 在 Begin 之后又把面板关掉。
        if (!opened)
            gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>找到场景里的 PinDianUI；没有 PindianUI 脚本时补上。</summary>
    public static PindianUI Ensure()
    {
        if (Instance != null) return Instance;

        GameObject go = GameObject.Find("PinDianUI");
        if (go == null)
        {
            GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "PinDianUI")
                {
                    go = all[i];
                    break;
                }
            }
        }

        if (go == null) return null;

        HuoGongUI old = go.GetComponent<HuoGongUI>();
        if (old != null) old.enabled = false;

        PindianUI ui = go.GetComponent<PindianUI>();
        if (ui == null) ui = go.AddComponent<PindianUI>();

        return ui;
    }

    public void Begin(General source, General target)
    {
        opened = true;
        BindNodes();
        gameObject.SetActive(true);
        if (bg != null) bg.SetActive(true);
        if (setRoot != null) setRoot.SetActive(true);

        if (sourceNameText != null)
            sourceNameText.text = source != null ? source.endname : "";

        if (targetNameText != null)
            targetNameText.text = target != null ? target.endname : "";

        if (titleText != null)
            titleText.text = "技能拼点";

        ClearSlot(sourceSlot);
        ClearSlot(targetSlot);
        sourceView = null;
        targetView = null;

        Confirmed = false;
        SelectedCard = null;
        currentSelector = null;

        if (confirmButton != null) confirmButton.SetActive(false);
        SetText("准备拼点");

        if (handle == null)
        {
            handle = FlowGate.Begin(
                FlowKind.UI,
                this,
                HandInputMode.AllSelect);
        }
    }

    /// <summary>
    /// 让玩家选择一张手牌。
    /// 选牌实际发生在玩家手牌区，PindianUI 只负责确认。
    /// </summary>
    public void BeginPlayerSelect(
        General selector,
        string prompt)
    {
        currentSelector = selector;

        Confirmed = false;
        SelectedCard = null;

        if (confirmButton != null) confirmButton.SetActive(true);
        SetText(prompt);

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
        {
            Mainmanager.manager.plcontrol.BeginSkillSelect(1);
        }

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();
    }

    /// <summary>玩家确认选牌。</summary>
    public void OnConfirm()
    {
        if (currentSelector == null) return;

        List<GameObject> selected =
            HandCardPresenter.Instance != null
                ? HandCardPresenter.Instance.GetSelectedSnapshot()
                : new List<GameObject>();

        if (selected.Count != 1)
        {
            SetText("请只选择一张手牌");
            return;
        }

        SelectedCard = selected[0];
        Confirmed = true;

        if (confirmButton != null) confirmButton.SetActive(false);

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
        {
            Mainmanager.manager.plcontrol.EndSkillSelect();
        }

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();
    }

    /// <summary>放置/更新一张拼点牌。faceUp=false 时显示牌背。</summary>
    public void SetCard(
        bool sourceSide,
        GameObject card,
        bool faceUp)
    {
        Transform slot = sourceSide ? sourceSlot : targetSlot;
        if (slot == null || card == null) return;

        // 防御：同一槽位重复调用时不叠加牌。
        ClearSlot(slot);

        GameObject clone = Instantiate(card, slot, false);
        clone.name = card.name;
        clone.SetActive(true);

        RectTransform rect = clone.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
        }

        CardFace face = clone.GetComponent<CardFace>();
        if (face == null) face = clone.AddComponent<CardFace>();

        // 敌人的手牌实例当前可能是牌背，
        // 直接 SetFace(false) 会把牌背缓存成“正面”。
        // 必须先复制源牌的正面 Sprite，再决定展示正面还是牌背。
        CardFace sourceFace = card.GetComponent<CardFace>();
        Sprite front = sourceFace != null
            ? sourceFace.FrontSprite
            : null;

        // 极少数情况下敌人手牌实例的 FrontSprite 还未缓存，
        // 从同名牌的 prefab 上取正面图。
        if (front == null && CardController.Instance != null)
        {
            GameObject prefab = CardController.Instance.FindCard(card.name);
            Image prefabImage = prefab != null
                ? prefab.GetComponent<Image>()
                : null;

            if (prefabImage != null)
                front = prefabImage.sprite;
        }

        if (front != null)
            face.ShowFront(front);

        Sprite back = CardController.Instance != null
            ? CardController.Instance.CardBack
            : null;

        face.SetFace(faceUp, back);

        CardButton button = clone.GetComponent<CardButton>();
        if (button != null) button.DisableForDisplay();

        if (sourceSide) sourceView = clone;
        else targetView = clone;
    }

    /// <summary>亮出双方牌面。</summary>
    public void Reveal()
    {
        SetFace(sourceView, true);
        SetFace(targetView, true);

        if (confirmButton != null) confirmButton.SetActive(false);
    }

    public void ShowResult(
        int sourcePoint,
        int targetPoint,
        string resultText)
    {
        SetText(
            "发起者 " + sourcePoint + " 点 / " +
            "目标 " + targetPoint + " 点\n" +
            resultText);
    }

    public void SetText(string value)
    {
        if (text != null) text.text = value;
    }

    public void Hide()
    {
        opened = false;
        Confirmed = false;
        SelectedCard = null;
        currentSelector = null;

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcontrol != null)
        {
            Mainmanager.manager.plcontrol.EndSkillSelect();
        }

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();

        ClearSlot(sourceSlot);
        ClearSlot(targetSlot);
        sourceView = null;
        targetView = null;

        if (gameObject != null) gameObject.SetActive(false);

        if (handle != null)
        {
            FlowGate.Release(handle);
            handle = null;
        }
    }

    private void BindNodes()
    {
        if (bg == null) bg = FindGameObject(transform, "PinDianBG");
        if (setRoot == null) setRoot = FindGameObject(transform, "PinDianSet");
        if (sourceSlot == null) sourceSlot = FindDeep(transform, "Source");
        if (targetSlot == null) targetSlot = FindDeep(transform, "Target");
        if (titleText == null) titleText = FindText(transform, "title");
        if (sourceNameText == null) sourceNameText = FindText(transform, "SourceName");
        if (targetNameText == null) targetNameText = FindText(transform, "TargetName");
        if (confirmButton == null) confirmButton = FindGameObject(transform, "Confirm");
        if (text == null) text = FindText(transform, "Text");

        if (confirmButton != null)
        {
            Button button = confirmButton.GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(OnConfirm);
            }
        }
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

    private static void SetFace(GameObject card, bool faceUp)
    {
        if (card == null) return;

        CardFace face = card.GetComponent<CardFace>();
        if (face == null) return;

        Sprite back = CardController.Instance != null
            ? CardController.Instance.CardBack
            : null;

        face.SetFace(faceUp, back);
    }

    private static void ClearSlot(Transform slot)
    {
        if (slot == null) return;

        for (int i = slot.childCount - 1; i >= 0; i--)
            Destroy(slot.GetChild(i).gameObject);
    }
}
