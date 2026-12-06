/// <summary>
/// 牌的目标类型判断。
/// 只用于 P13/P14 的测试逻辑，不替代完整的牌效系统。
/// </summary>
public static class CardTargetRules
{
    /// <summary>这张牌是否指定其他角色为目标。</summary>
    public static bool TargetsOther(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;

        if (id == "Sha" || id == "HuoSha" || id == "LeiSha")
            return true;

        switch (id)
        {
            case "JueDou":
            case "GuoHeChaiQiao":
            case "ShunShouQianYang":
            case "HuoGong":
            case "JieDaoShaRen":
            case "NanManRuQin":
            case "WanJianQiFa":
            case "TaoYuanJieYi":
            case "LeBuSiShu":
            case "BingLiangCunDuan":
            case "ShanDian":
                return true;

            default:
                return false;
        }
    }

    /// <summary>杀或伤害类锦囊。</summary>
    public static bool IsDamageCard(string id)
    {
        if (id == "Sha" || id == "HuoSha" || id == "LeiSha")
            return true;

        switch (id)
        {
            case "JueDou":
            case "NanManRuQin":
            case "WanJianQiFa":
            case "HuoGong":
                return true;

            default:
                return false;
        }
    }
}
