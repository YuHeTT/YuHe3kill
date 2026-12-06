using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 武器主动技能按钮控制。
///
/// 丈八按钮规则：
/// - 装备区有丈八：按钮始终显示；
/// - 丈八离开装备区：按钮隐藏；
/// - 是否可以点击由 Button.interactable 决定：
///   - 主动出牌阶段可用；
///   - 或者当前 AskSha 响应可用。
///
/// 点击时：
/// - 如果是 AskSha 响应：隐藏 ResponseUI，打开丈八 UI 的响应模式；
/// - 如果是主动出牌：打开丈八 UI 的主动模式。
/// </summary>
public class WeaponSkillUI : MonoBehaviour
{
    [SerializeField] private GameObject zhangBaButton;   // ZhangBa
    [SerializeField] private ZhangBaUI zhangBaUI;        // ZhangBaUI
    [SerializeField] private GuanShiFuUI guanShiFuUI;    // GuanShiFuUI

    private void Awake()
    {
        if (zhangBaButton != null)
        {
            Button btn = zhangBaButton.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveListener(OnZhangBa);
                btn.onClick.AddListener(OnZhangBa);
            }
        }

        if (zhangBaUI != null) zhangBaUI.Hide();
        if (guanShiFuUI != null) guanShiFuUI.Hide();
    }

    private void Update()
    {
        if (Mainmanager.manager == null ||
            Mainmanager.manager.playerGeneral == null)
            return;

        General player = Mainmanager.manager.playerGeneral;

        bool hasZhangBa = player.HasEquip("ZhangBaSheMao");

        if (zhangBaButton != null)
        {
            // 按钮只由“是否装备”决定显示，不由“当前能否使用”决定。
            if (zhangBaButton.activeSelf != hasZhangBa)
                zhangBaButton.SetActive(hasZhangBa);

            if (hasZhangBa)
            {
                Button btn = zhangBaButton.GetComponent<Button>();
                if (btn != null)
                {
                    // 主动可用 或 AskSha 响应可用，才允许点击。
                    btn.interactable =
                        player.CanUseZhangBaActive() ||
                        player.CanUseZhangBaResponse();
                }
            }
        }

        // 丈八在 UI 打开期间被移除，才关闭丈八 UI。
        // 不要每帧调用 Hide：Hide 内部会 EndSkillSelect，
        // 会把其他 UI 的选牌上限清成 0。
        if (!hasZhangBa &&
            zhangBaUI != null &&
            zhangBaUI.IsShowing)
        {
            zhangBaUI.Hide();
        }
    }

    private void OnZhangBa()
    {
        if (Mainmanager.manager == null ||
            Mainmanager.manager.playerGeneral == null)
            return;

        General player = Mainmanager.manager.playerGeneral;

        // 优先响应 AskSha：决斗/南蛮/青龙等窗口。
        if (player.CanUseZhangBaResponse())
        {
            // 隐藏“请打出一张杀”的响应 UI。
            if (ResponseUI.Instance != null)
                ResponseUI.Instance.Hide();

            if (zhangBaUI != null)
                zhangBaUI.Show(true);

            return;
        }

        // 主动出牌阶段。
        if (player.CanUseZhangBaActive())
        {
            if (zhangBaUI != null)
                zhangBaUI.Show(false);
        }
    }
}
