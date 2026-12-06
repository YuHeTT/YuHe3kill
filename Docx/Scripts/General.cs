using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class General : MonoBehaviour
{
    public int HPnow;
    public int HPmax;

    public GameObject cardlistcontrol;

    public List<GameObject> allcardlist = new List<GameObject>();//全部卡牌列表
    public List<GameObject> cardlist = new List<GameObject>();//手牌列表
    public List<GameObject> equiplist = new List<GameObject>();//装备列表

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    //更新手牌列表
    public void updatecardlist()
    {
        cardlist.Clear();
        for (int i = 0; i < cardlistcontrol.transform.childCount; i++) 
        {
            cardlist.Add(cardlistcontrol.transform.GetChild(i).gameObject); 
        }
    }


}
