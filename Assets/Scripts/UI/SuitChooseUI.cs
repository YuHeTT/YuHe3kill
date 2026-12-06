using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 花色选择请求。
/// </summary>
public sealed class SuitChooseRequest
{
    public General Source;
    public General Target;

    public HuaSe Selected = HuaSe.None;
    public bool Confirmed;
}

/// <summary>
/// 场景里已制作 SuitChooseUI（四个子物体：HeiTao/HongTao/MeiHua/FangKuai）。
///
/// 这个脚本负责把四个 Image 变成可点击按钮，并提供协程询问接口。
/// 场景中的 SuitChooseUI 没有挂脚本时，Ensure() 会在运行时补上。
/// </summary>
[DisallowMultipleComponent]
public sealed class SuitChooseUI : MonoBehaviour
{
    public static SuitChooseUI Instance { get; private set; }

    private bool running;
    private SuitChooseRequest request;
    private FlowLease handle;

    private static readonly string[] ChildNames =
    {
        "HeiTao", "HongTao", "MeiHua", "FangKuai"
    };

    private static readonly HuaSe[] ChildSuits =
    {
        HuaSe.HeiTao, HuaSe.HongTao, HuaSe.MeiHua, HuaSe.FangKuai
    };

    private void Awake()
    {
        Instance = this;
        BindButtons();
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 找到场景里的 SuitChooseUI；没有脚本时运行时补上。
    /// </summary>
    public static SuitChooseUI Ensure()
    {
        if (Instance != null) return Instance;

        GameObject go = GameObject.Find("SuitChooseUI");
        if (go == null)
        {
            GameObject[] all =
                Resources.FindObjectsOfTypeAll<GameObject>();

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "SuitChooseUI")
                {
                    go = all[i];
                    break;
                }
            }
        }

        if (go == null) return null;

        SuitChooseUI ui = go.GetComponent<SuitChooseUI>();
        if (ui == null) ui = go.AddComponent<SuitChooseUI>();

        return ui;
    }

    public IEnumerator Ask(SuitChooseRequest req)
    {
        if (running || req == null) yield break;

        running = true;
        request = req;
        request.Selected = HuaSe.None;
        request.Confirmed = false;

        handle = FlowGate.Begin(
            FlowKind.UI,
            this,
            HandInputMode.Disabled);

        gameObject.SetActive(true);

        while (running)
            yield return null;

        gameObject.SetActive(false);

        FlowGate.Release(handle);
        handle = null;
        request = null;
    }

    private void Select(HuaSe suit)
    {
        if (!running || request == null) return;

        request.Selected = suit;
        request.Confirmed = true;
        running = false;
    }

    private void BindButtons()
    {
        for (int i = 0; i < ChildNames.Length; i++)
        {
            Transform child = FindDeep(transform, ChildNames[i]);
            if (child == null) continue;

            Image image = child.GetComponent<Image>();
            if (image != null) image.raycastTarget = true;

            // SuitChooseUI 的实际结构是：
            // HeiTao(Image)
            //   └─ Button(Image+Button)
            // 优先使用子物体上已经制作好的 Button，不再给顶层 Image 重复加。
            Button button = child.GetComponentInChildren<Button>(true);

            if (button == null)
            {
                // 兼容没有 Button 子物体的旧/简化结构。
                if (image == null) continue;
                button = child.gameObject.AddComponent<Button>();
            }

            if (button.targetGraphic == null && image != null)
                button.targetGraphic = image;

            // 有独立 Button 子物体时，顶层 Image 只做底图，
            // 让射线落到 Button 自己的 TargetGraphic 上。
            if (button.transform != child)
            {
                if (image != null) image.raycastTarget = false;
                if (button.targetGraphic != null)
                    button.targetGraphic.raycastTarget = true;
            }

            button.interactable = true;

            HuaSe suit = ChildSuits[i];
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => Select(suit));
        }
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
