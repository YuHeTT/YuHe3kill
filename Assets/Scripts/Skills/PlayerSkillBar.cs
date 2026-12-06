using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlayerSkillBar : MonoBehaviour
{
    public static PlayerSkillBar Instance { get; private set; }

    [SerializeField] private RectTransform buttonRoot;
    [SerializeField] private SkillButtonView[] slots;

    private General player;
    private bool subscribed;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        player = Mainmanager.manager != null
            ? Mainmanager.manager.playerGeneral
            : null;

        TrySubscribe();
        Refresh();
    }

    private void OnDestroy()
    {
        Unsubscribe();

        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (player == null)
        {
            player = Mainmanager.manager != null
                ? Mainmanager.manager.playerGeneral
                : null;

            if (player == null) return;

            TrySubscribe();
            Refresh();
        }

        // 技能集合变化由 SkillsChanged 事件触发 Refresh；
        // 这里只刷新可点性，不做绑定。
        RefreshInteractable();
    }

    /// <summary>按钮数量/绑定/可点性全部刷新。</summary>
    public void Refresh()
    {
        if (player == null || player.Skills == null) return;

        TrySubscribe();
        RebuildBindings();
        RefreshInteractable();
    }

    /// <summary>弃牌阶段/出牌阶段结束时强制全部不可点。</summary>
    public void SetAllInteractable(bool value)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].gameObject.activeSelf) continue;
            slots[i].SetInteractable(value);
        }
    }

    private void TrySubscribe()
    {
        if (subscribed) return;
        if (player == null || player.Skills == null) return;

        player.Skills.SkillsChanged += Refresh;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        if (player != null && player.Skills != null)
            player.Skills.SkillsChanged -= Refresh;

        subscribed = false;
    }

    private void RebuildBindings()
    {
        if (player == null || player.Skills == null) return;

        List<SkillBase> activeSkills = new List<SkillBase>();

        for (int i = 0; i < player.Skills.All.Count; i++)
        {
            SkillBase skill = player.Skills.All[i];
            if (skill.IsActive)
                activeSkills.Add(skill);
        }

        if (activeSkills.Count > slots.Length)
        {
            Debug.LogWarning(
                "[SkillBar] 主动技 " + activeSkills.Count +
                " 个，但只有 " + slots.Length + " 个 slot。");
        }

        for (int i = 0; i < slots.Length; i++)
        {
            if (i < activeSkills.Count)
                slots[i].Bind(activeSkills[i], OnSkillClicked);
            else
                slots[i].Unbind();   // 隐藏 + 清空旧绑定
        }

        if (buttonRoot != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(buttonRoot);
        }
    }

    private void RefreshInteractable()
    {
        if (player == null || player.Skills == null) return;

        bool inPlayPhase = IsInPlayPhase();
        bool busy = FlowGate.IsInputLocked || FlowGate.IsSettling;

        for (int i = 0; i < slots.Length; i++)
        {
            SkillButtonView slot = slots[i];
            if (!slot.gameObject.activeSelf) continue;

            string skillId = slot.SkillId;
            if (string.IsNullOrEmpty(skillId)) continue;

            // 弃牌阶段/回合外一律 false。
            // 正在结算技能时也一律 false，避免重复点击。
            slot.SetInteractable(
                inPlayPhase &&
                !busy &&
                player.Skills.CanActivate(skillId));
        }
    }

    private bool IsInPlayPhase()
    {
        return Mainmanager.manager != null &&
               Mainmanager.manager.plcontrol != null &&
               Mainmanager.manager.plcontrol.currentPeriod == Period.ChuPai;
    }

    private void OnSkillClicked(string skillId)
    {
        if (player == null || player.Skills == null) return;

        player.Skills.TryActivate(skillId);
        RefreshInteractable();
    }
}
