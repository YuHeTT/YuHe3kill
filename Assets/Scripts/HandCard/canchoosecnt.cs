using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 限制挂载物体下所有子物体 Toggle 的最多勾选数量。
/// 本步改造后它只做两件事：
///   1. 维护“最多选几张”（上限由外部 LimitProvider 提供）；
///   2. 超限时取消最早勾选。
/// 不再自己读回合阶段，也不再有 Update。
/// </summary>
[DisallowMultipleComponent]
public class canchoosecnt : MonoBehaviour
{
    [Tooltip("最多允许同时勾选的数量，0 表示一个都不允许勾选")]
    [Min(0)]
    public int cnt;

    [Tooltip("自动禁用子物体上的 ToggleGroup：ToggleGroup 会强制单选，导致 cnt > 1 失效")]
    public bool disableToggleGroup = true;

    /// <summary>
    /// 上限提供者。由 playercontroller 注入，代表“当前阶段/请求最多能选几张”。
    /// 只会在阶段切换、手牌增删、OnEnable 时被拉取，不再每帧轮询。
    /// 约定：必须是纯函数，不能在里面改状态（否则可能递归触发 SetCnt）。
    /// </summary>
    public Func<int> LimitProvider { get; set; }

    private readonly List<Toggle> toggles = new List<Toggle>();
    private readonly List<UnityAction<bool>> listeners = new List<UnityAction<bool>>();
    private readonly List<Toggle> selectionOrder = new List<Toggle>();

    private void Awake()
    {
        // fail-closed：还没拿到 provider 之前，一张都不许选
        cnt = 0;

        RefreshToggles();
        ClampSelection();
    }

    private void OnEnable()
    {
        RefreshToggles();
        ClampSelection();
        RefreshLimit();
    }

    private void OnDisable()
    {
        UnregisterListeners();
    }

    //检查是否注入provider
    private bool warnedMissingProvider;
    private System.Collections.IEnumerator Start()
    {
        // 等一帧：playercontroller.Start 会在这一帧注入 provider
        yield return null;

        if (LimitProvider == null && !warnedMissingProvider)
        {
            warnedMissingProvider = true;
            Debug.LogWarning("[canchoosecnt] 未注入 LimitProvider，手牌将始终不可选。请检查 playercontroller.Start。", this);
        }
    }


    /// <summary>
    /// 手牌增删（发牌落地、出牌、弃牌）时重新拉取上限。
    /// 替代原来的“每帧比较 lastChildCount”。
    /// </summary>
    private void OnTransformChildrenChanged()
    {
        RefreshToggles();
        RefreshLimit();
    }

    /// <summary>重新向上限提供者取值并收敛。阶段切换时由 playercontroller 调用。</summary>
    public void RefreshLimit()
    {
        int limit = 0;
        if (LimitProvider == null) Debug.LogWarning("此时LimitProvider为空");
        if (LimitProvider != null) limit = LimitProvider();

        
        SetCnt(limit);
    }

    /// <summary>
    /// 重新收集所有子物体上的 Toggle，并注册勾选回调。
    /// </summary>
    public void RefreshToggles()
    {
        UnregisterListeners();

        toggles.AddRange(GetComponentsInChildren<Toggle>(true));

        // ToggleGroup 只要启用，勾选一个时就会把其他 Toggle 关掉，必须禁用才能多选
        if (disableToggleGroup)
        {
            ToggleGroup[] groups = GetComponentsInChildren<ToggleGroup>(true);
            for (int i = 0; i < groups.Length; i++)
            {
                groups[i].allowSwitchOff = true;
                groups[i].enabled = false;
            }
        }

        for (int i = 0; i < toggles.Count; i++)
        {
            Toggle toggle = toggles[i];
            if (toggle == null)
            {
                listeners.Add(null);
                continue;
            }

            if (disableToggleGroup && toggle.group != null)
            {
                toggle.group.allowSwitchOff = true;
                toggle.group.enabled = false;
            }

            Toggle captured = toggle;
            UnityAction<bool> listener = isOn => OnToggleValueChanged(captured, isOn);
            captured.onValueChanged.AddListener(listener);
            listeners.Add(listener);
        }

        RebuildSelectionOrder();
    }

    /// <summary>
    /// 运行时设置上限，并立即取消超出的勾选。
    /// </summary>
    public void SetCnt(int value)
    {
        cnt = Mathf.Max(0, value);
        ClampSelection();
    }

    private void OnToggleValueChanged(Toggle toggle, bool isOn)
    {
        if (toggle == null) return;

        if (!isOn)
        {
            selectionOrder.Remove(toggle);
            return;
        }

        // 重新勾选时排到队尾，保证“最靠前”始终是最早勾选的那个
        selectionOrder.Remove(toggle);
        selectionOrder.Add(toggle);

        // 超出上限：保留本次勾选，取消最早勾选的那一个；cnt = 0 时全部取消
        TrimToLimit();
    }

    private int CountSelected()
    {
        int count = 0;
        for (int i = 0; i < toggles.Count; i++)
        {
            Toggle toggle = toggles[i];
            if (toggle != null && toggle.isOn) count++;
        }
        return count;
    }

    /// <summary>
    /// 重建勾选顺序：保留已有的先后关系，新出现的勾选按层级顺序排到后面。
    /// </summary>
    private void RebuildSelectionOrder()
    {
        selectionOrder.RemoveAll(t => t == null || !t.isOn);

        for (int i = 0; i < toggles.Count; i++)
        {
            Toggle toggle = toggles[i];
            if (toggle != null && toggle.isOn && !selectionOrder.Contains(toggle))
            {
                selectionOrder.Add(toggle);
            }
        }
    }

    private void ClampSelection()
    {
        RebuildSelectionOrder();
        TrimToLimit();
    }

    /// <summary>
    /// 取消最早勾选的 Toggle，直到数量不超过 cnt。
    /// 统一使用 isOn = false 而不是 SetIsOnWithoutNotify，
    /// 保证监听 onValueChanged 的脚本（例如卡牌复位）也会执行。
    /// </summary>
    private void TrimToLimit()
    {
        int limit = Mathf.Max(0, cnt);

        selectionOrder.RemoveAll(t => t == null || !t.isOn);

        while (CountSelected() > limit && selectionOrder.Count > 0)
        {
            Toggle oldest = selectionOrder[0];
            selectionOrder.RemoveAt(0);

            if (oldest == null || !oldest.isOn) continue;

            oldest.isOn = false;
        }

        // 兜底：队列没有覆盖到的勾选（例如外部用 SetIsOnWithoutNotify 改了状态）
        if (CountSelected() > limit)
        {
            int selected = 0;
            for (int i = 0; i < toggles.Count; i++)
            {
                Toggle toggle = toggles[i];
                if (toggle == null || !toggle.isOn) continue;

                selected++;
                if (selected <= limit) continue;

                toggle.isOn = false;
            }
        }
    }

    private void UnregisterListeners()
    {
        for (int i = 0; i < toggles.Count && i < listeners.Count; i++)
        {
            if (toggles[i] != null && listeners[i] != null)
            {
                toggles[i].onValueChanged.RemoveListener(listeners[i]);
            }
        }
        toggles.Clear();
        listeners.Clear();
    }

    private void OnValidate()
    {
        cnt = Mathf.Max(0, cnt);
        if (Application.isPlaying)
        {
            ClampSelection();
        }
    }
}
