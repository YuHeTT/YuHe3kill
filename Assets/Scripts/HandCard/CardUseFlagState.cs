using UnityEngine;

/// <summary>
/// 单张牌的一次性使用标记。
///
/// 和 General.handCardsLocked 的区别：
/// - handCardsLocked 是角色状态，持续一段时间；
/// - CardUseFlagState 只属于这一张牌，只影响这一次使用。
///
/// 典型用途：
/// 技能把一张【杀】标记为“不可被响应”，
/// usecard 消费后，这张杀本次不询问闪；
/// 下一次使用同一张牌时恢复普通规则。
/// </summary>
[DisallowMultipleComponent]
public sealed class CardUseFlagState : MonoBehaviour
{
    /// <summary>本次使用是否不可被响应。</summary>
    public bool Unrespondable;

    /// <summary>本次使用是否不计入次数（例如杀次数）。</summary>
    public bool SkipUseCount;

    /// <summary>本次使用的伤害加成。</summary>
    public int DamageBonus;

    /// <summary>
    /// 读取并清除“不可响应”标记。
    /// </summary>
    public bool ConsumeUnrespondable()
    {
        if (!Unrespondable) return false;

        Unrespondable = false;
        return true;
    }

    /// <summary>读取并清除“不计入次数”标记。</summary>
    public bool ConsumeSkipUseCount()
    {
        if (!SkipUseCount) return false;

        SkipUseCount = false;
        return true;
    }

    /// <summary>读取并清除伤害加成。</summary>
    public int ConsumeDamageBonus()
    {
        if (DamageBonus == 0) return 0;

        int value = DamageBonus;
        DamageBonus = 0;
        return value;
    }
}
