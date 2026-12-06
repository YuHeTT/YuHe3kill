using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CiXiongUI : MonoBehaviour
{
    [SerializeField] private GameObject confirmButton;
    [SerializeField] private GameObject cancelButton;
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    public static CiXiongUI Instance { get; private set; }
    public bool Confirmed { get; private set; }
    public bool Canceled { get; private set; }

    private General owner;

    private void Awake()
    {
        Instance = this;
    }

    public void Show()
    {
        gameObject.SetActive(true);

        // 关键：子节点在场景里也是 inactive
        if (confirmButton != null) confirmButton.SetActive(true);
        if (cancelButton != null) cancelButton.SetActive(true);
        if (text != null) text.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }


    public IEnumerator Ask(General owner)
    {
        this.owner = owner;
        Confirmed = false;
        Canceled = false;

        // 全局 busy：FlowGate.WaitForEffects 会等待。
        // AllSelect：手牌全亮，数量由 BeginSkillSelect(1) 控制。
        FlowLease busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.AllSelect);

        Show();

        Mainmanager.manager.plcontrol.BeginSkillSelect(1);

        if (text != null)
            text.GetComponent<Text>().text = "弃置一张手牌，或取消让敌方摸一张牌";

        while (!Confirmed && !Canceled)
            yield return null;

        if (Confirmed)
        {
            List<GameObject> selected = GetSelectedCards();

            if (selected.Count == 1)
                owner.ShowDiscardCard(selected[0]);        // 原来：CardController.Instance.MoveToDiscard
            else
                Confirmed = false;
        }

        Mainmanager.manager.plcontrol.EndSkillSelect();
        Hide();

        FlowGate.Release(busyHandle);

        yield break;
    }

    public void OnConfirm()
    {
        if (GetSelectedCards().Count != 1)
        {
            Debug.Log("[雌雄] 请选择一张手牌");
            return;
        }

        Confirmed = true;
    }

    public void OnCancel()
    {
        Canceled = true;
    }

    private List<GameObject> GetSelectedCards()
    {
        List<GameObject> result = new List<GameObject>();

        Transform hand = owner.cardlistcontrol.transform;
        for (int i = 0; i < hand.childCount; i++)
        {
            CardButton button = hand.GetChild(i).GetComponent<CardButton>();
            if (button != null && button.IsSelected)
                result.Add(button.gameObject);
        }

        return result;
    }
}
