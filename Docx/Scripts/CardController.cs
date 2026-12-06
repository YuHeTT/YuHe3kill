using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class CardController : MonoBehaviour {
	public GameObject playerTrs;
	public GameObject enemyTrs;
	public GameObject targetTrs;
	public List<GameObject> cardGo;
	public List<CaedList> cardLists = new List<CaedList>();
	public Image back;

	// Use this for initialization
	void Awake() {
		CreateCardGoList();
	}
	
	// Update is called once per frame
	void Update () {
		if(cardLists.Count == 0)
        {
			CreateCardGoList();
		}
	}


	public void SendCard(PlayerAndEnemy playerAndEnemy)
    {
		GameObject go = InstantiateCard();
		if(playerAndEnemy == PlayerAndEnemy.Player)
        {
			OutCardMovePos(go, playerTrs.transform);
			go.transform.localScale = Vector3.one;
        }
        else
        {
			go.GetComponent<Image>().sprite = back.sprite;
			Destroy(go.transform.GetComponent<CardUIDisPlay>());
			Destroy(go.transform.GetComponent<CardButton>());
			Destroy(go.transform.GetComponent<Toggle>());
			OutCardMovePos(go, enemyTrs.transform);
			go.transform.localScale = Vector3.one;
		}
		cardLists.RemoveAt(cardLists.Count - 1);
    }

	/// <summary>
	/// 牌的移动
	/// </summary>
	/// <param name="gameObject"></param>
	/// <param name="tarGetPos"></param>
	public void OutCardMovePos(GameObject gameObject, Transform tarGetPos)
	{
		gameObject.transform.DOMove(tarGetPos.position, 0.5f).OnComplete(() =>
		{
			gameObject.transform.SetParent(tarGetPos);
			GameController.Instance.isGetCard = true;
		});
    }

	/// <summary>
	/// 实例化牌
	/// </summary>
	/// <returns></returns>
	public GameObject InstantiateCard()
    {
		GameObject Go = Instantiate(cardLists[cardLists.Count - 1].CardGo);
		Go.name = cardLists[cardLists.Count - 1].CardGo.name;
		Go.transform.SetParent(targetTrs.transform);
		Go.transform.position = targetTrs.transform.position;
		return Go;
	}

	public void CreateCardGoList()
    {
		AddCardList(5, cardGo[0]);
		AddCardList(30, cardGo[1]);
		AddCardList(15, cardGo[2]);
		AddCardList(8, cardGo[3]);
		AddCardList(6, cardGo[4]);
		AddCardList(2, cardGo[5]);
		AddCardList(3, cardGo[6]);
		AddCardList(3, cardGo[7]);
		AddCardList(5, cardGo[8]);
		AddCardList(1, cardGo[9]);
		AddCardList(1, cardGo[10]);
		AddCardList(3, cardGo[11]);
		AddCardList(4, cardGo[12]);
		AddCardList(1, cardGo[13]);
		AddCardList(1, cardGo[14]);
		AddCardList(1, cardGo[15]);
		AddCardList(1, cardGo[16]);
		AddCardList(1, cardGo[17]);
		AddCardList(1, cardGo[18]);
		AddCardList(1, cardGo[19]);
		AddCardList(2, cardGo[20]);
		AddCardList(2, cardGo[21]);
		AddCardList(1, cardGo[22]);
		AddCardList(1, cardGo[23]);

		for (int i = 0; i < cardLists.Count; i++)
        {
			var temp = cardLists[i];
			var randomIndex = Random.Range(0, cardLists.Count);
			cardLists[i] = cardLists[randomIndex];
			cardLists[randomIndex] = temp;
        }
	}

	/// <summary>
	/// 往牌库里添加牌
	/// </summary>
	/// <param name="Number"></param>
	/// <param name="CardGo"></param>
	public void AddCardList(int Number, GameObject CardGo)
    {
		CaedList caedList = new CaedList(CardGo.ToString(), CardGo);
		for(int i = 0; i < Number; i++)
        {
			cardLists.Add(caedList);

		}
	}
}

public class CaedList
{
	private string name;
	private GameObject cardGo;

	public string Name
    {
		get { return name; }
    }

	public GameObject CardGo
    {
        get { return cardGo; }
    }
	public CaedList(string Name,GameObject CardGo)
    {
		this.name = Name;
		this.cardGo = CardGo;
    }
}
