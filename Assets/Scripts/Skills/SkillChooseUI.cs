using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class SkillChooseRequest
{
    public string PlayerText;
    public string EnemyText;
    public string CenterText;

    // 0 表示不选牌
    public int MinSelect;
    public int MaxSelect;

    // true：只显示 Confirm_nocancel，不显示 Confirm/Cancel
    public bool NoCancel;

    public bool Confirmed;
    public List<GameObject> SelectedCards = new List<GameObject>();
}

public sealed class SkillChooseUI : MonoBehaviour
{
    public static SkillChooseUI Instance { get; private set; }

    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private Button confirmNoCancelButton;

    private FlowLease handle;
    private SkillChooseRequest request;
    private bool running;

    private void Awake()
    {
        Instance = this;

        confirmButton.onClick.AddListener(OnConfirm);
        cancelButton.onClick.AddListener(OnCancel);

        if (confirmNoCancelButton != null)
            confirmNoCancelButton.onClick.AddListener(OnConfirm);

        SetButtonsVisible(false, false);
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public IEnumerator Ask(SkillChooseRequest req)
    {
        if (running || req == null) yield break;

        running = true;
        request = req;
        request.Confirmed = false;
        request.SelectedCards.Clear();

        bool needCards = request.MaxSelect > 0;

        handle = FlowGate.Begin(FlowKind.UI, 
            this,
            needCards ? HandInputMode.AllSelect : HandInputMode.Disabled);

        if (needCards && Mainmanager.manager != null)
            Mainmanager.manager.plcontrol.BeginSkillSelect(request.MaxSelect);

        ShowText(request);
        gameObject.SetActive(true);
        SetButtonsVisible(true, request.NoCancel);

        while (running)
            yield return null;

        SetButtonsVisible(false, false);
        gameObject.SetActive(false);
        SkillTextUI.HideAll();

        if (needCards && Mainmanager.manager != null)
            Mainmanager.manager.plcontrol.EndSkillSelect();

        FlowGate.Release(handle);
        handle = null;

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();
    }

    private void OnConfirm()
    {
        if (!running) return;

        if (request.MaxSelect > 0)
        {
            List<GameObject> selected =
                HandCardPresenter.Instance.GetSelectedSnapshot();

            if (selected.Count < request.MinSelect ||
                selected.Count > request.MaxSelect)
            {
                SkillTextUI.ShowText(
                    SkillTextAnchor.Center,
                    "请选择 " + request.MinSelect +
                        " 到 " + request.MaxSelect + " 张牌",
                    Color.yellow,
                    1.5f);
                return;
            }

            request.SelectedCards = selected;
        }

        request.Confirmed = true;
        running = false;
    }

    private void OnCancel()
    {
        if (!running) return;
        if (request != null && request.NoCancel) return;

        request.Confirmed = false;
        request.SelectedCards.Clear();
        running = false;
    }

    public void ForceClose()
    {
        if (!running)
        {
            SetButtonsVisible(false, false);
            gameObject.SetActive(false);
            return;
        }

        if (request != null)
        {
            request.Confirmed = false;
            request.SelectedCards.Clear();
        }

        running = false;
        SetButtonsVisible(false, false);
        gameObject.SetActive(false);
        SkillTextUI.HideAll();
    }

    private void SetButtonsVisible(bool visible, bool noCancel)
    {
        if (!visible)
        {
            if (confirmButton != null) confirmButton.gameObject.SetActive(false);
            if (cancelButton != null) cancelButton.gameObject.SetActive(false);
            if (confirmNoCancelButton != null)
                confirmNoCancelButton.gameObject.SetActive(false);
            return;
        }

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(!noCancel);

        if (cancelButton != null)
            cancelButton.gameObject.SetActive(!noCancel);

        if (confirmNoCancelButton != null)
            confirmNoCancelButton.gameObject.SetActive(noCancel);
    }

    private void ShowText(SkillChooseRequest req)
    {
        if (!string.IsNullOrEmpty(req.PlayerText))
            SkillTextUI.ShowText(
                SkillTextAnchor.Player, req.PlayerText, Color.white, 0f);

        if (!string.IsNullOrEmpty(req.EnemyText))
            SkillTextUI.ShowText(
                SkillTextAnchor.Enemy, req.EnemyText, Color.white, 0f);

        if (!string.IsNullOrEmpty(req.CenterText))
            SkillTextUI.ShowText(
                SkillTextAnchor.Center, req.CenterText, Color.white, 0f);
    }
}
