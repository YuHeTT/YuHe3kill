using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Mainmanager : MonoBehaviour
{
    public static Mainmanager manager;
    public GameObject player;
    public GameObject enemy;
    public GameObject playercardlist;
    public GameObject enemycardlist;

    public HandCardPresenter handCardPresenter;

    public playercontroller plcontrol;
    public General playerGeneral;
    public canchoosecnt plcanchoosecnt;

    public Enemycontroller enemycontrol;
    public General enemyGeneral;



    private void Awake()
    {
        if (manager != null)
            Destroy(manager.gameObject);
        else
            manager = this;
    }

   
}
