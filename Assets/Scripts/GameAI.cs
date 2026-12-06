using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 简单的牌局 AI 公共逻辑。
///
/// 目前只负责“弃哪张牌”：
/// - 敌人弃牌阶段用 ChooseDiscard；
/// - 腰斩等技能用 TakeDiscards。
/// </summary>
public static class GameAI
{
    /// <summary>从 who 的手牌里选一张“保留分最低”的牌。</summary>
    public static GameObject ChooseDiscard(General who)
    {
        if (who == null || who.cardlistcontrol == null)
            return null;

        Transform hand = who.cardlistcontrol.transform;
        GameObject worst = null;
        int worstScore = int.MaxValue;

        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject card = hand.GetChild(i).gameObject;
            if (card == null) continue;

            int score = DiscardScore(card.name);
            if (score < worstScore)
            {
                worst = card;
                worstScore = score;
            }
        }

        return worst;
    }

    /// <summary>取 count 张最该弃的牌，并先从手牌区摘出。</summary>
    public static List<GameObject> TakeDiscards(General who, int count)
    {
        List<GameObject> result = new List<GameObject>();

        if (who == null || count <= 0)
            return result;

        for (int i = 0; i < count; i++)
        {
            GameObject card = ChooseDiscard(who);
            if (card == null) break;

            // 先摘出原手牌区，再交给 discard 展示。
            card.transform.SetParent(null, false);
            result.Add(card);
        }

        return result;
    }

    /// <summary>AI 弃牌时的保留分：越高越不想弃。</summary>
    public static int DiscardScore(string id)
    {
        if (id == "Tao") return 100;
        if (id == "Jiu") return 92;
        if (id == "Shan") return 90;
        if (id == "LeBuSiShu") return 85;
        if (IsSha(id)) return 80;
        if (id == "WuZhongShengYou") return 70;
        if (id == "WuXieKeJi") return 65;
        if (id == "ShunShouQianYang") return 62;
        if (id == "GuoHeChaiQiao") return 61;
        if (id == "JueDou") return 60;
        if (id == "NanManRuQin") return 55;
        if (id == "WanJianQiFa") return 50;
        if (id == "BingLiangCunDuan") return 45;

        if (equipmanager.instance != null && equipmanager.instance.IsEquip(id))
            return 43;

        if (id == "HuoGong") return 42;
        if (id == "TieSuoLianHuan") return 40;
        if (id == "TaoYuanJieYi") return 39;
        if (id == "WuGuFengDeng") return 38;
        if (id == "JieDaoShaRen") return 37;
        if (id == "ShanDian") return 30;

        return 30;
    }

    private static bool IsSha(string id)
    {
        return id == "Sha" || id == "HuoSha" || id == "LeiSha";
    }
}
