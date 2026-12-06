using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class WuGuUI : MonoBehaviour
{
    public static WuGuUI Instance { get; private set; }

    [SerializeField] private Transform cardList;

    public Transform CardList => cardList;
    [SerializeField] private GameObject title;
    [SerializeField] private GameObject confirmButton;
    [SerializeField] private GameObject timer;
    [SerializeField] private GameObject text;

    public bool Confirmed { get; private set; }
    public GameObject SelectedCard { get; private set; }

    private void Awake()
    {
        Instance = this;
        Hide();
    }

    public void ShowCards(List<GameObject> cards)
    {
        Confirmed = false;
        SelectedCard = null;

        title.SetActive(true);
        cardList.gameObject.SetActive(true);

        // 这三个等无懈结束再开
        confirmButton.SetActive(false);
        timer.SetActive(false);
        text.SetActive(false);


        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            card.SetActive(true);
            card.transform.SetParent(cardList, false);

            CardButton button = card.GetComponent<CardButton>();
            if (button != null)
            {
                button.EnableForHand();
                button.SetSelectionStyle(CardSelectionStyle.Border);
                button.SetSelected(false);
            }
        }


        // 隐藏出牌 UI，并让手牌变灰
        ResponseFlow.SyncUI();
    }

    public void BeginSelect(string prompt)
    {
        Confirmed = false;
        SelectedCard = null;

        confirmButton.SetActive(true);
        timer.SetActive(true);
        text.SetActive(true);

        if (text != null)
        {
            Text t = text.GetComponent<Text>();
            if (t != null) t.text = prompt;
        }
    }

    public void EndSelect()
    {
        Confirmed = false;
        SelectedCard = null;

        confirmButton.SetActive(false);
        timer.SetActive(false);
        text.SetActive(false);
    }

    public void Hide()
    {
        Confirmed = false;
        SelectedCard = null;

        if (title != null) title.SetActive(false);
        if (cardList != null) cardList.gameObject.SetActive(false);
        if (confirmButton != null) confirmButton.SetActive(false);
        if (timer != null) timer.SetActive(false);
        if (text != null) text.SetActive(false);
    }


    private void Update()
    {
        if (cardList == null || !cardList.gameObject.activeInHierarchy) return;

        // 五谷只能选一张：发现第二张被选，就取消它
        CardButton first = null;
        for (int i = 0; i < cardList.childCount; i++)
        {
            CardButton button = cardList.GetChild(i).GetComponent<CardButton>();
            if (button == null || !button.IsSelected) continue;

            if (first == null) first = button;
            else button.SetSelected(false);
        }
    }

    public void OnConfirm()
    {
        // 找当前选中的牌
        for (int i = 0; i < cardList.childCount; i++)
        {
            CardButton button = cardList.GetChild(i).GetComponent<CardButton>();
            if (button != null && button.IsSelected)
            {
                SelectedCard = button.gameObject;
                Confirmed = true;
                return;
            }
        }

        Debug.Log("[五谷] 请先选一张牌");
    }


}
