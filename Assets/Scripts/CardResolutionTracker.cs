using System.Collections;

/// <summary>
/// 全局“使用牌结算深度”。
///
/// 为什么是全局而不是每个 General 一个：
/// 借刀杀人时，真正使用【杀】的是目标角色，不是借刀的使用者。
/// 借刀的使用者要等这张杀结束，就必须能看见另一个 General 的结算深度。
///
/// 1v1 下共享一个计数器足够；多人局如果出现并发结算，再扩展成带 owner 的 scope。
/// </summary>
public static class CardResolutionTracker
{
    private static int depth;

    /// <summary>当前正在结算的使用牌层数。</summary>
    public static int Depth => depth;

    /// <summary>进入一次使用牌结算。</summary>
    public static void Enter()
    {
        depth++;
    }

    /// <summary>离开一次使用牌结算。归零后不再继续减，避免清理顺序造成负数。</summary>
    public static void Exit()
    {
        if (depth > 0) depth--;
    }

    /// <summary>对局结束/重开时强制归零。</summary>
    public static void Reset()
    {
        depth = 0;
    }

    /// <summary>等到深度回到 parentDepth 或更小。</summary>
    public static IEnumerator WaitForDepth(int parentDepth)
    {
        while (depth > parentDepth)
            yield return null;
    }
}
