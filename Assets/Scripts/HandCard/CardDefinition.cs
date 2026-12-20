using UnityEngine;

/// <summary>
/// 根据实际使用的牌 ID 查询牌种，不再根据实体牌的 tag 猜测牌种。
/// </summary>
public static class CardDefinition
{
    /// <summary>取牌 ID 对应的预制体；虚拟牌和转化牌也使用它判断牌种。</summary>
    public static GameObject Prefab(string id)
    {
        if (CardController.Instance == null) return null;
        return CardController.Instance.FindCard(id);
    }

    /// <summary>牌是否带指定 tag。</summary>
    public static bool HasTag(string id, string tag)
    {
        GameObject prefab = Prefab(id);
        return prefab != null && prefab.CompareTag(tag);
    }

    /// <summary>是否是普通锦囊或多目标锦囊。</summary>
    public static bool IsTrick(string id)
    {
        return HasTag(id, "jinnang") || HasTag(id, "duomubiao");
    }

    /// <summary>是否是标记为多目标的锦囊。</summary>
    public static bool IsMultiTarget(string id)
    {
        return HasTag(id, "duomubiao");
    }

    /// <summary>是否是延时锦囊。</summary>
    public static bool IsDelayed(string id)
    {
        return HasTag(id, "yanshi");
    }

    /// <summary>是否是装备牌。</summary>
    public static bool IsEquip(string id)
    {
        return equipmanager.instance != null &&
               equipmanager.instance.IsEquip(id);
    }

    /// <summary>是否是杀（普通杀/火杀/雷杀）。</summary>
    public static bool IsSha(string id)
    {
        return id == "Sha" || id == "HuoSha" || id == "LeiSha";
    }
}
