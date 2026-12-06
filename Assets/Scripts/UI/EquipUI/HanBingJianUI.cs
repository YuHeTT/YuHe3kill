using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 寒冰剑确认 UI。
///
/// 只负责：
/// 1. 显示“是否发动寒冰剑？”；
/// 2. 等待确认/取消；
/// 3. 把结果放在 Confirmed 属性。
///
/// 确认后的弃牌界面由调用方打开 ChouPaiUI（HanBing 模式）。
/// 本脚本不移动牌、不造成伤害。
/// </summary>
public class HanBingJianUI : MonoBehaviour
{
    [Header("按钮与文字")]
    [SerializeField] private GameObject confirmButton;
    [SerializeField] private GameObject cancelButton;
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    public static HanBingJianUI Instance { get; private set; }

    /// <summary>玩家是否确认发动寒冰剑。</summary>
    public bool Confirmed { get; private set; }

    /// <summary>玩家是否取消。</summary>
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
    /// 询问是否发动寒冰剑。
    /// 外部用法：
    ///
    ///     yield return HanBingJianUI.Instance.Ask();
    ///     if (HanBingJianUI.Instance.Confirmed) { ... }
    /// </summary>
    public IEnumerator Ask()
    {
        Confirmed = false;
        Canceled = false;

        // 全局 busy：隐藏出牌 UI，并让敌人等待。
        // 寒冰剑只是确认/取消，不需要选手牌，所以使用 Disabled。
        FlowLease busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.Disabled);

        Show();

        while (!Confirmed && !Canceled)
            yield return null;

        Hide();
        FlowGate.Release(busyHandle);
    }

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
                label.text = "是否发动【寒冰剑】防止伤害？";
        }
    }

    private void Hide()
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
