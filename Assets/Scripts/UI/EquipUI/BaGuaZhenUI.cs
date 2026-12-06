using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 八卦阵 UI 与简单判定入口。
///
/// 玩家：AskAndJudge()
/// 敌人：Judge()
///
/// 判定结束后用 PanDingText 显示：
///     XX的八卦阵判定生效
///     XX的八卦阵判定失效
///
/// 判定期间通过 FlowGate 标记“正在结算”：
/// - 出牌 UI 隐藏；
/// - 手牌不可点；
/// - FlowGate.WaitForEffects 等待；
/// - 不再借用 BeginSkillSelect，避免把所有手牌解锁。
/// </summary>
public class BaGuaZhenUI : MonoBehaviour
{
    [Header("按钮与文字")]
    [SerializeField] private GameObject confirmButton;
    [SerializeField] private GameObject cancelButton;
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    public static BaGuaZhenUI Instance { get; private set; }

    public bool Confirmed { get; private set; }
    public bool Canceled { get; private set; }

    /// <summary>最近一次简单判定牌。</summary>
    public CardButton JudgeResult { get; private set; }

    /// <summary>八卦判定是否生效，即是否红色。</summary>
    public bool Dodged { get; private set; }

    private FlowLease busyHandle;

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

    /// <summary>玩家：询问是否发动八卦阵。只弹 UI，不判定。</summary>
    public IEnumerator Ask()
    {
        Confirmed = false;
        Canceled = false;

        Show();

        while (!Confirmed && !Canceled)
            yield return null;

        Hide();
    }

    /// <summary>
    /// 敌人直接判定；玩家由 AskAndJudge 调用。
    /// 判定期间标记 IsSkillSelecting，敌人回合会等待。
    /// </summary>
    public IEnumerator Judge(General owner)
    {
        BeginBusy();

        yield return JudgeInternal(owner);

        EndBusy();
    }

    /// <summary>
    /// 玩家完整流程：询问 → 确认后判定。
    /// 取消时不判定，Dodged = false。
    /// </summary>
    public IEnumerator AskAndJudge(General owner)
    {
        BeginBusy();

        yield return Ask();

        if (!Confirmed)
        {
            Dodged = false;
            EndBusy();
            yield break;
        }

        yield return JudgeInternal(owner);

        EndBusy();
    }

    /// <summary>
    /// 真正的判定和 PanDingText 文案。
    /// 不负责 BeginSkillSelect/EndSkillSelect。
    /// </summary>
    private IEnumerator JudgeInternal(General owner)
    {
        JudgeResult = null;
        Dodged = false;

        if (PanDingUI.Instance == null)
            yield break;

        PanDingUI.Instance.HideText();

        yield return PanDingUI.Instance.SimpleJudge("八卦阵");

        JudgeResult = PanDingUI.Instance.SimpleResult;

        Dodged =
            JudgeResult != null &&
            (JudgeResult.huase == HuaSe.HongTao ||
             JudgeResult.huase == HuaSe.FangKuai);

        if (owner != null)
        {
            string name = owner.endname;
            string result = Dodged ? "生效" : "失效";

            PanDingUI.Instance.ShowText(
                $"{name}的八卦阵判定{result}");

            yield return new WaitForSeconds(1.2f);

            PanDingUI.Instance.HideText();
        }
    }

    /// <summary>
    /// 进入“结算中”。
    ///
    /// 不使用 BeginSkillSelect，避免把所有手牌设为可点。
    /// 统一由 FlowGate 处理：
    /// - 出牌 UI 隐藏；
    /// - 手牌 Disabled；
    /// - 敌人等待。
    /// </summary>
    private void BeginBusy()
    {
        busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.Disabled);
    }

    /// <summary>结束“结算中”，恢复出牌 UI 和手牌。</summary>
    private void EndBusy()
    {
        FlowGate.Release(busyHandle);
        busyHandle = null;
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
                label.text = "是否发动【八卦阵】？";
        }
    }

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
