using UnityEngine;

/// <summary>
/// Begin 场景选将结果，跨场景保存在静态内存中。
/// 不写磁盘，不依赖 DontDestroyOnLoad。
/// </summary>
public static class BattleSelection
{
    public static bool HasSelection;

    public static string PlayerHeroId;
    public static string EnemyHeroId;

    public static GameObject PlayerPrefab;
    public static GameObject EnemyPrefab;

    /// <summary>Begin 界面选择“敌人先手”。</summary>
    public static bool EnemyFirst;

    public static void Set(
        HeroDef player,
        GameObject playerPrefab,
        HeroDef enemy,
        GameObject enemyPrefab,
        bool enemyFirst = false)
    {
        PlayerHeroId = player != null ? player.Id : null;
        EnemyHeroId = enemy != null ? enemy.Id : null;
        PlayerPrefab = playerPrefab;
        EnemyPrefab = enemyPrefab;
        EnemyFirst = enemyFirst;
        HasSelection =
            !string.IsNullOrEmpty(PlayerHeroId) &&
            !string.IsNullOrEmpty(EnemyHeroId);
    }

    public static void Clear()
    {
        HasSelection = false;
        PlayerHeroId = null;
        EnemyHeroId = null;
        PlayerPrefab = null;
        EnemyPrefab = null;
        EnemyFirst = false;
    }
}
