using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class equipmanager : MonoBehaviour
{
    public static equipmanager instance;
    public List<GameObject> allweapon;
    public List<GameObject> allarmor;
    public List<GameObject> alljiama;
    public List<GameObject> alljianma;

    private static readonly Dictionary<string, EquipType> EquipTypes =
        new Dictionary<string, EquipType>
        {
            { "ZhuGeLianNu",       EquipType.Weapon },
            { "CiXiongShuangJian", EquipType.Weapon },
            { "QingGangJian",      EquipType.Weapon },
            { "QingLongYanYueDao", EquipType.Weapon },
            { "ZhangBaSheMao",     EquipType.Weapon },
            { "GuanShiFu",         EquipType.Weapon },
            { "ZhuQueYuShan",      EquipType.Weapon },
            { "QiLinGong",         EquipType.Weapon },
            { "FangTianHuaJi",     EquipType.Weapon },
            { "HanBingJian",       EquipType.Weapon },
            { "GuDingDao",         EquipType.Weapon },
            { "BaGuaZhen",         EquipType.Armor  },
            { "BaiYinShiZi",       EquipType.Armor  },
            { "TengJia",           EquipType.Armor  },
            { "RenWangDun",         EquipType.Armor  },
            { "JiaMa",             EquipType.JiaMa  },
            { "JianMa",            EquipType.JianMa },
        };

    private static readonly Dictionary<string, int> WeaponRanges =
        new Dictionary<string, int>
        {
            { "ZhuGeLianNu", 1 },
            { "CiXiongShuangJian", 2 },
            { "QingGangJian", 2 },
            { "HanBingJian",  2 },
            { "GuDingDao",    2 },
            { "QingLongYanYueDao", 3 },
            { "ZhangBaSheMao", 3 },
            { "GuanShiFu", 3 },
            { "FangTianHuaJi", 4 },
            { "ZhuQueYuShan", 4 },
            { "QiLinGong", 5 },
        };


    private void Awake()
    {
        instance = this;
    }

    //判断是否是装备
    public bool IsEquip(string name)
    {
        return EquipTypes.ContainsKey(name);
    }
    //判断装备类型
    public EquipType GetEquipType(string name)
    {
        return EquipTypes[name];
    }
    /*  调用示例
        if (!equipmanager.instance.IsEquip(name)) return;
        EquipType type = equipmanager.instance.GetEquipType(name);
     */

    //得到武器攻击距离
    public int GetWeaponRange(string name)
    {
        if (WeaponRanges.ContainsKey(name))
        {
            return WeaponRanges[name];
        }

        return 1;
    }

    //根据名字得到预制体
    public GameObject GetEquipPrefab(string name, EquipType type)
    {
        List<GameObject> list = null;

        switch (type)
        {
            case EquipType.Weapon: list = allweapon; break;
            case EquipType.Armor: list = allarmor; break;
            case EquipType.JiaMa: list = alljiama; break;
            case EquipType.JianMa: list = alljianma; break;
        }

        if (list == null) return null;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && list[i].name == name)
            {
                return list[i];
            }
        }

        return null;
    }

    //外部调用装备函数
    public GameObject Equip(General owner, string name, EquipType type)
    {
        if (owner == null) return null;

        GameObject slot = owner.GetEquipSlot(type);
        if (slot == null) return null;

        GameObject prefab = GetEquipPrefab(name, type);
        if (prefab == null)
        {
            Debug.LogWarning("找不到装备展示预制体：" + name);
            return null;
        }

        // 关键：先确认有新预制体，再清旧装备
        owner.clearchild(slot);

        GameObject go = Instantiate(prefab, slot.transform, false);
        go.name = name;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        return go;
    }


}
