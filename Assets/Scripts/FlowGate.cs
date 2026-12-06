using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 手牌输入模式。
/// 只控制“手牌能不能点”，不控制“最多能选几张”。
/// </summary>
public enum HandInputMode
{
    Normal,
    Disabled,
    AllSelect
}

/// <summary>
/// 一次流程占用的类型。
/// 不是游戏规则，只用于 FlowGate 统计和调试。
/// </summary>
public enum FlowKind
{
    Skill,
    CardUse,
    Damage,
    Dying,
    Request,
    UI
}

/// <summary>
/// FlowGate 返回的占用凭据。
/// Begin 拿到，Release 归还；不释放会一直阻塞后续流程。
/// </summary>
public sealed class FlowLease
{
    public FlowKind Kind;
    public object Owner;
    public string Label;
    public HandInputMode InputMode;

    public bool BlocksInput;
    public bool BlocksSettlement;
    public bool HidesPlayUI;

    public bool Released;
}

/// <summary>
/// 统一结算门。
///
/// 所有异步流程（技能、使用牌、伤害、濒死、请求、选择 UI）
/// 都登记一个 FlowLease；UI 和阶段只问 FlowGate。
/// </summary>
public static class FlowGate
{
    private static readonly List<FlowLease> leases =
        new List<FlowLease>();

    private static int settlementCount;
    private static int inputLockCount;
    private static int playUIHideCount;

    public static bool IsSettling => settlementCount > 0;
    public static bool IsInputLocked => inputLockCount > 0;
    public static bool IsPlayUIHidden => playUIHideCount > 0;

    public static HandInputMode HandMode
    {
        get
        {
            for (int i = leases.Count - 1; i >= 0; i--)
            {
                FlowLease lease = leases[i];
                if (lease != null &&
                    !lease.Released &&
                    lease.BlocksInput)
                {
                    return lease.InputMode;
                }
            }

            return HandInputMode.Normal;
        }
    }

    public static FlowLease Begin(
        FlowKind kind,
        object owner,
        HandInputMode inputMode = HandInputMode.Disabled,
        bool blocksInput = true,
        bool blocksSettlement = true,
        bool hidesPlayUI = true,
        string label = null)
    {
        FlowLease lease = new FlowLease
        {
            Kind = kind,
            Owner = owner,
            Label = label,
            InputMode = inputMode,
            BlocksInput = blocksInput,
            BlocksSettlement = blocksSettlement,
            HidesPlayUI = hidesPlayUI
        };

        leases.Add(lease);

        if (blocksSettlement) settlementCount++;
        if (blocksInput) inputLockCount++;
        if (hidesPlayUI) playUIHideCount++;

        SyncUI();

        return lease;
    }

    public static void Release(FlowLease lease)
    {
        if (lease == null || lease.Released) return;

        lease.Released = true;
        leases.Remove(lease);

        if (lease.BlocksSettlement && settlementCount > 0)
            settlementCount--;

        if (lease.BlocksInput && inputLockCount > 0)
            inputLockCount--;

        if (lease.HidesPlayUI && playUIHideCount > 0)
            playUIHideCount--;

        SyncUI();
    }

    public static void Reset()
    {
        for (int i = 0; i < leases.Count; i++)
        {
            if (leases[i] != null)
                leases[i].Released = true;
        }

        leases.Clear();
        settlementCount = 0;
        inputLockCount = 0;
        playUIHideCount = 0;

        SyncUI();
    }

    /// <summary>
    /// 等待全部结算结束。
    /// ignoreKinds 用于流程内部等待，避免等自己。
    /// </summary>
    public static IEnumerator WaitUntilSettled(
        params FlowKind[] ignoreKinds)
    {
        yield return WaitSettlement(ignoreKinds, null);
    }

    private static IEnumerator WaitSettlement(
        FlowKind[] ignoreKinds,
        object ignoreOwner)
    {
        int idleFrames = 0;

        while (idleFrames < 2)
        {
            bool busy = HasSettlement(ignoreKinds, ignoreOwner);

            if (busy) idleFrames = 0;
            else idleFrames++;

            yield return null;
        }
    }

    /// <summary>
    /// 技能内部等待：不等待自己所属的 Skill/CardUse 占用，
    /// 也不等待 owner 自己的 Damage 占用。
    /// </summary>
    public static IEnumerator WaitForEffects(object owner = null)
    {
        yield return WaitSettlement(
            new[] { FlowKind.Skill, FlowKind.CardUse },
            owner);
    }

    public static IEnumerator WaitForInputIdle()
    {
        int idleFrames = 0;

        while (idleFrames < 2)
        {
            if (IsInputLocked) idleFrames = 0;
            else idleFrames++;

            yield return null;
        }
    }

    public static IEnumerator Beat(float seconds)
    {
        if (seconds > 0f)
            yield return new WaitForSeconds(seconds);
    }

    private static bool HasSettlement(
        FlowKind[] ignoreKinds,
        object ignoreOwner)
    {
        if (settlementCount <= 0) return false;

        for (int i = 0; i < leases.Count; i++)
        {
            FlowLease lease = leases[i];
            if (lease == null || lease.Released) continue;
            if (!lease.BlocksSettlement) continue;

            if (ignoreOwner != null &&
                ReferenceEquals(lease.Owner, ignoreOwner))
                continue;

            if (IsIgnored(lease.Kind, ignoreKinds))
                continue;

            return true;
        }

        return false;
    }

    private static bool IsIgnored(
        FlowKind kind,
        FlowKind[] ignoreKinds)
    {
        if (ignoreKinds == null) return false;

        for (int i = 0; i < ignoreKinds.Length; i++)
        {
            if (ignoreKinds[i] == kind)
                return true;
        }

        return false;
    }

    private static void SyncUI()
    {
        if (Mainmanager.manager == null)
            return;

        ResponseFlow.SyncUI();
    }
}
