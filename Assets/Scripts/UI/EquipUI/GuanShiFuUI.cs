using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class GuanShiFuUI : MonoBehaviour
{
    [SerializeField] private GameObject confirmButton;
    [SerializeField] private GameObject cancelButton;
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    public bool Confirmed { get; private set; }
    public bool Canceled { get; private set; }

    private General owner;
    private readonly Dictionary<GameObject, GameObject> equipCardToDisplay =
        new Dictionary<GameObject, GameObject>();
    private readonly List<GameObject> movedEquipCards = new List<GameObject>();

    public static GuanShiFuUI Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
        if (confirmButton != null)
            confirmButton.GetComponent<Button>().onClick.AddListener(OnConfirm);

        if (cancelButton != null)
            cancelButton.GetComponent<Button>().onClick.AddListener(OnCancel);

    }

    public void Show()
    {

        gameObject.SetActive(true);

        // 关键：Confirm/Cancel/Text 在场景里本身也是 inactive。
        // 只激活根节点不够，必须逐个激活子节点。
        if (confirmButton != null) confirmButton.SetActive(true);
        if (cancelButton != null) cancelButton.SetActive(true);
        if (text != null) text.SetActive(true);

    }



    public void Hide()
    {
        gameObject.SetActive(false);
    }

    public IEnumerator Ask(
    General owner,
    General target,
    System.Action<bool> onResult)
    {
        this.owner = owner;
        Confirmed = false;
        Canceled = false;

        // P29：Resolve 已经等待本协程，外层 scope 一定还在，
        // 不再需要 ownScope 兜底。

        // 贯石斧需要选两张牌，AllSelect 让手牌全亮，
        // 数量由 BeginSkillSelect(2) 控制。
        FlowLease busyHandle =
            FlowGate.Begin(FlowKind.UI, this, HandInputMode.AllSelect);

        Show();
        MoveEquipmentCardsToHand();

        Mainmanager.manager.plcontrol.BeginSkillSelect(2);

        if (text != null)
            text.GetComponent<Text>().text = "弃置两张牌，令此【杀】依然造成伤害";

        while (!Confirmed && !Canceled)
            yield return null;

        bool success = Confirmed;

        if (success)
            ApplySelectedCards();

        ReturnUnselectedEquipment();

        Mainmanager.manager.plcontrol.EndSkillSelect();
        Hide();

        FlowGate.Release(busyHandle);

        onResult?.Invoke(success);
    }

    public void OnConfirm()
    {
        if (GetSelectedCards().Count != 2)
        {
            Debug.Log("[贯石斧] 请选择两张牌");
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

    private void MoveEquipmentCardsToHand()
    {
        movedEquipCards.Clear();
        equipCardToDisplay.Clear();

        Transform hand = owner.cardlistcontrol.transform;

        for (int i = 0; i < owner.equiplist.Count; i++)
        {
            Transform slot = owner.equiplist[i].transform;
            if (slot.childCount == 0) continue;

            GameObject display = slot.GetChild(0).gameObject;

            // 贯石斧自己不能被当作“两张牌”之一。
            if (display.name == "GuanShiFu") continue;

            EquipmentCard link = display.GetComponent<EquipmentCard>();
            if (link == null || link.handCard == null) continue;

            GameObject card = link.handCard;
            card.SetActive(true);
            card.transform.SetParent(hand, false);

            CardFace face = card.GetComponent<CardFace>();
            if (face != null) face.ShowFront();

            CardButton button = card.GetComponent<CardButton>();
            if (button != null) button.EnableForHand();

            movedEquipCards.Add(card);
            equipCardToDisplay[card] = display;
        }

        HandCardPresenter.Instance.RefreshAll();
        Mainmanager.manager.plcanchoosecnt.RefreshLimit();
    }

    private void ApplySelectedCards()
    {
        List<GameObject> selected = GetSelectedCards();

        for (int i = 0; i < selected.Count; i++)
        {
            GameObject card = selected[i];

            if (equipCardToDisplay.TryGetValue(card, out GameObject display))
            {
                owner.RemoveEquipmentCard(display);
                owner.ShowDiscardCard(card);
                movedEquipCards.Remove(card);
            }
            else
            {
                owner.ShowDiscardCard(card);
            }
        }

        equipCardToDisplay.Clear();
    }

    private void ReturnUnselectedEquipment()
    {
        for (int i = 0; i < movedEquipCards.Count; i++)
        {
            GameObject card = movedEquipCards[i];
            if (card == null) continue;

            CardController.Instance.HideEquippedCard(card);
        }

        movedEquipCards.Clear();
        equipCardToDisplay.Clear();

        HandCardPresenter.Instance.RefreshAll();
        Mainmanager.manager.plcanchoosecnt.RefreshLimit();
    }

}
