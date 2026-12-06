using UnityEngine;
using UnityEngine.UI;


public class DiscardPhaseUI : MonoBehaviour
{
    [SerializeField] private Text tipText;        // QiPai/Text
    [SerializeField] private Transform handRoot;  // PlayerCardlist
    [SerializeField] private Button allChoose;    // QiPai/allchoose

    private void OnEnable()
    {
        Refresh();
    }

    private void Update()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (tipText == null || handRoot == null) return;
        if (Mainmanager.manager == null) return;
        if (Mainmanager.manager.playerGeneral == null) return;

        int need = GetNeedCount();
        tipText.text = $"弃牌阶段，请弃置 {need} 张牌";
    }

    private int GetNeedCount()
    {
        int hand = handRoot.childCount;
        int limit = Mainmanager.manager.playerGeneral.cardcntmax;
        return Mathf.Max(0, hand - limit);
    }

    public void OnAllChoose()
    {
        if (handRoot == null) return;

        int need = GetNeedCount();
        int selected = 0;

        for (int i = 0; i < handRoot.childCount && selected < need; i++)
        {
            CardButton card = handRoot.GetChild(i).GetComponent<CardButton>();
            if (card == null) continue;

            card.SetSelected(true);
            selected++;
        }
    }
}
