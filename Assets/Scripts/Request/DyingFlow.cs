// ============================================================
// DyingFlow.cs
// 职责：濒死结算。
// HP ≤ 0 时由 General.EnterDying 启动；
// 按顺序询问每个角色是否使用【桃】/【酒】，
// 直到 HP > 0 或所有人都放弃，才置死亡。
//
// 挂载：requestmanager
// 依赖：ResponseFlow（询问）、CardRequestCenter（请求栈）、
//       playercontroller（判断当前回合角色）
// ============================================================

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class DyingFlow : MonoBehaviour
{
    /// <summary>全局唯一实例。</summary>
    public static DyingFlow Instance { get; private set; }

    /// <summary>是否正在濒死结算。ResponseFlow 用它保持出牌 UI 隐藏。</summary>
    public bool IsRunning { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 开始一次濒死。
    /// 已经在结算时忽略新的濒死（1v1 正常不会出现双濒死）。
    /// </summary>
    public void Begin(General dying)
    {
        if (dying == null || dying.isdeath || dying.isDying) return;

        if (IsRunning)
        {
            Debug.LogWarning("[Dying] 已有濒死结算在进行，忽略新的濒死。", this);
            return;
        }

        StartCoroutine(Run(dying));
    }


    #region 濒死结算主循环
    /// <summary>濒死自己的展示 scope handle。</summary>
    private DisplayFlow.ScopeHandle dyingScopeHandle;

    /// <summary>濒死自己的 FlowGate handle。</summary>
    private FlowLease dyingInteractionHandle;

    /// <summary>濒死主循环。</summary>
    private IEnumerator Run(General dying)
    {
        IsRunning = true;
        dying.isDying = true;

        // 濒死始终拥有自己的 scope。
        dyingScopeHandle =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(this)
                : null;

        // 濒死期间统一 busy：出牌 UI 隐藏。
        //
        // 这里必须使用 Normal，而不是 AllSelect：
        // AskTao 请求的合法牌过滤在 CardRules.CanClick / ResponseUI 里，
        // 使用 Normal 时只会亮【桃】和【酒】；
        // AllSelect 会绕过 CardRules，把所有手牌都点亮。
        dyingInteractionHandle =
            FlowGate.Begin(
                FlowKind.Dying,
                this,
                HandInputMode.Normal,
                blocksInput: false,
                blocksSettlement: true,
                hidesPlayUI: true,
                label: "Dying");

        // 进入濒死：在问桃/酒之前。
        if (dying.Skills != null)
            yield return dying.Skills.OnDying();

        // 其他角色的“有角色进入濒死”钩子。
        General dyingOpponent = dying.GetOpponent();
        if (dyingOpponent != null &&
            !dyingOpponent.isdeath &&
            dyingOpponent.Skills != null)
        {
            yield return dyingOpponent.Skills
                .OnOtherDyingAsync(dying);
        }

        // 濒死钩子可能已经把体力回到 0 以上。
        if (dying.HPnow > 0)
        {
            Finish(dying, false);
            yield break;
        }

        // 没有请求系统就没法求桃，直接死
        if (ResponseFlow.Instance == null || CardRequestCenter.Instance == null)
        {
            Finish(dying, true);
            yield break;
        }

        List<General> order = BuildOrder(dying);

        // 防御性上限：最多 20 轮，避免逻辑错误导致死循环
        for (int round = 0; round < 20 && !dying.isdeath && dying.HPnow <= 0; round++)
        {
            if (GameController.Instance != null && GameController.Instance.IsGameOver)
                break;

            bool healedThisRound = false;

            for (int i = 0; i < order.Count; i++)
            {
                General who = order[i];

                if (who == null || who.isdeath) continue;

                // 1v1：AI 不救别人，只自救
                if (who != dying && ResponseFlow.IsAI(who)) continue;

                CardRequest request = new CardRequest(RequestKind.AskTao)
                {
                    Usage = CardUsage.Use,
                    Source = dying,
                    Target = who,
                    Beneficiary = dying,
                    CauseCardId = "Dying",
                    Timeout = 15f
                };

                int before = dying.HPnow;

                yield return ResponseFlow.Instance.Ask(request);

                if (request.Result == null || !request.Result.Played)
                    continue;

                // 桃/酒的回复已经由 UseCard 的牌效完成。
                // DyingFlow 只判断是否已经脱离濒死。
                if (dying.HPnow > before)
                    healedThisRound = true;

                if (dying.HPnow > 0)
                    break;
            }

            if (dying.HPnow > 0) break;       // 救回来了
            if (!healedThisRound) break;       // 这一轮没人出桃
        }

        bool stillDying = !dying.isdeath && dying.HPnow <= 0;
        Finish(dying, stillDying);
        //yield return new WaitForSeconds(0.5f);
    }
    #endregion

    /// <summary>
    /// 结束濒死：复位标记、恢复 UI、必要时死亡。
    /// </summary>
    public void Finish(General dying, bool kill)
    {
        dying.isDying = false;
        IsRunning = false;

        FlowGate.Release(dyingInteractionHandle);
        dyingInteractionHandle = null;

        bool gameOver = GameController.Instance != null && GameController.Instance.IsGameOver;

        if (kill && !gameOver && !dying.isdeath)
        {
            // 技能：即将死亡，给技能一次阻止死亡的机会（例如 DY2 圣人）。
            // P1 空技能返回 false，继续走旧分支。
            bool prevented =
                dying.Skills != null &&
                dying.Skills.TryPreventDeath();

            if (!prevented)
            {
                dying.Die();
            }
        }

        // 恢复出牌 UI；如果还有父请求，SyncUI 会显示父请求
        ResponseFlow.SyncUI();

        // P30：只结束濒死自己的 scope，不影响外层。
        if (dyingScopeHandle != null)
        {
            DisplayFlow.Instance.EndScope(dyingScopeHandle, 1.2f);
            dyingScopeHandle = null;
        }
    }

    /// <summary>
    /// 询问顺序：当前回合角色 → 濒死者 → 另一个角色（去重）。
    /// </summary>
    private static List<General> BuildOrder(General dying)
    {
        List<General> order = new List<General>();

        General current = GetCurrentTurnGeneral();
        if (current != null) order.Add(current);
        if (!order.Contains(dying)) order.Add(dying);

        General opponent = dying.GetOpponent();
        if (opponent != null && !order.Contains(opponent)) order.Add(opponent);

        return order;
    }

    /// <summary>当前回合是谁。</summary>
    private static General GetCurrentTurnGeneral()
    {
        if (Mainmanager.manager == null || Mainmanager.manager.plcontrol == null)
            return null;

        return Mainmanager.manager.plcontrol.currentPeriod != Period.HuiHeWai
            ? Mainmanager.manager.playerGeneral
            : Mainmanager.manager.enemyGeneral;
    }
}
