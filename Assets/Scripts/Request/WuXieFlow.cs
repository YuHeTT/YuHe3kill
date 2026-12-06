// ============================================================
// WuXieFlow.cs
// 职责：无懈链。
// 每轮向所有存活角色同时询问无懈；
// 第一个使用的人生效，然后重新问所有人；
// 奇数张无懈抵消原锦囊，偶数张生效。
//
// 挂载：requestmanager
// ============================================================

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class WuXieFlow : MonoBehaviour
{
    public static WuXieFlow Instance { get; private set; }

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    public IEnumerator Ask(General source, string causeCardId, WuXieResult result, General beneficiary = null)
    {
        if (result == null) yield break;
        result.Canceled = false;

        if (ResponseFlow.Instance == null || CardRequestCenter.Instance == null)
            yield break;

        List<General> targets = BuildTargets();
        if (targets.Count == 0) yield break;

        General lastSource = source;
        bool canceled = false;

        for (int i = 0; i < 20; i++)
        {
            CardRequest request = new CardRequest(RequestKind.AskWuXie)
            {
                Usage = CardUsage.Use,
                Source = lastSource,
                Target = null,
                Beneficiary = beneficiary,
                CauseCardId = causeCardId,
                Timeout = 15f
            };

            yield return ResponseFlow.Instance.AskAll(request, targets);

            if (request.Result == null || !request.Result.Played)
                break;

            canceled = !canceled;
            lastSource = request.Result.Player;
        }

        result.Canceled = canceled;
    }

    private static List<General> BuildTargets()
    {
        List<General> targets = new List<General>();
        if (Mainmanager.manager == null) return targets;

        General player = Mainmanager.manager.playerGeneral;
        General enemy = Mainmanager.manager.enemyGeneral;

        if (player != null && !player.isdeath) targets.Add(player);
        if (enemy != null && !enemy.isdeath) targets.Add(enemy);

        return targets;
    }
}

public class WuXieResult
{
    public bool Canceled;
}
