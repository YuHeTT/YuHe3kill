using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 朱雀羽扇确认 UI。
///
/// 只负责：
/// 1. 显示“是否将普通【杀】当火【杀】使用？”；
/// 2. 等待确认/取消；
/// 3. 把最终选择放在 Confirmed 属性里。
///
/// 显示期间隐藏出牌 UI，关闭后恢复。
/// </summary>
public class ZhuQueUI : MonoBehaviour
{
    [Header("按钮与文字")]
    [SerializeField] private GameObject confirmButton;
    [SerializeField] private GameObject cancelButton;
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    public static ZhuQueUI Instance { get; private set; }

    public bool Confirmed { get; private set; }
    public bool Canceled { get; private set; }

    private void Awake()
    {
        Instance = this;

        if (confirmButton != null)
        {
            Button button = confirmButton.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(OnConfirm);
        }

        if (cancelButton != null)
        {
            Button button = cancelButton.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(OnCancel);
        }

        Hide();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 询问玩家是否把普通杀当火杀使用。
    /// 不接收回调，结果放在 Confirmed 属性。
    /// </summary>
    public IEnumerator Ask()
    {
        Confirmed = false;
        Canceled = false;

        FlowLease busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.Disabled);

        Show();

        while (!Confirmed && !Canceled)
            yield return null;

        Hide();

        FlowGate.Release(busyHandle);
    }

    /// <summary>显示面板并激活子节点。出牌 UI 由 FlowGate 统一隐藏。</summary>
    private void Show()
    {
        gameObject.SetActive(true);

        if (confirmButton != null) confirmButton.SetActive(true);
        if (cancelButton != null) cancelButton.SetActive(true);
        if (timer != null) timer.SetActive(true);

        if (text != null)
        {
            text.SetActive(true);

            Text label = text.GetComponent<Text>();
            if (label != null)
                label.text = "是否将【杀】当【火杀】使用？";
        }

    }

    /// <summary>隐藏面板。</summary>
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    public void OnConfirm()
    {
        Confirmed = true;
    }

    public void OnCancel()
    {
        Canceled = true;
    }
}
