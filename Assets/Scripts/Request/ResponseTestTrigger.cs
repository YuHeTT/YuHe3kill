// ============================================================
// ResponseTestTrigger.cs
// 职责：P5_2 的临时调试。只负责“打开请求”，
// 提交/放弃全部交给 ResponseUI。
//
// 挂载：mainmanager 或任意常驻物体。
// 正式流程接好后可以禁用或删除。
// ============================================================

using UnityEngine;

public class ResponseTestTrigger : MonoBehaviour
{
    [Tooltip("关掉后这些测试键全部失效，正式发布时建议关掉")]
    [SerializeField] private bool enableTestKeys = true;

    [Header("打开请求")]
    public KeyCode askShanKey = KeyCode.T;    // 敌人对玩家出杀 → 需要闪
    public KeyCode askShaKey = KeyCode.Y;     // 南蛮 → 需要杀
    public KeyCode askTaoKey = KeyCode.U;     // 濒死 → 需要桃
    public KeyCode askWuXieKey = KeyCode.I;   // 锦囊 → 询问无懈
    public KeyCode nestedKey = KeyCode.N;     // 在已有请求上再压一个无懈

    private void Update()
    {
        if (GameController.Instance != null && GameController.Instance.IsGameOver) return;
        if (!enableTestKeys) return;

        if (Input.GetKeyDown(askShanKey))
        {
            Mainmanager.manager.enemyGeneral.StartCoroutine(
                Mainmanager.manager.enemyGeneral.Resolve("Sha", HuaSe.None));
        }
        if (Input.GetKeyDown(askShaKey)) Open(RequestKind.AskSha, CardUsage.Play, "NanManRuQin");
        if (Input.GetKeyDown(askTaoKey)) Open(RequestKind.AskTao, CardUsage.Use, "Dying");
        if (Input.GetKeyDown(askWuXieKey)) Open(RequestKind.AskWuXie, CardUsage.Use, "WuZhongShengYou");
        if (Input.GetKeyDown(nestedKey)) Open(RequestKind.AskWuXie, CardUsage.Use, "WuXieKeJi", true);

    }

    /// <summary>
    /// 打开一个针对玩家的请求。
    /// allowNested = false：已有请求就忽略；
    /// allowNested = true：允许压栈，测试嵌套。
    /// </summary>
    private void Open(RequestKind kind, CardUsage usage, string cause, bool allowNested = false)
    {
        if (Mainmanager.manager == null) return;

        CardRequestCenter center = CardRequestCenter.Instance;
        if (center == null)
        {
            Debug.LogWarning("[测试] 场景缺少 CardRequestCenter。");
            return;
        }

        if (!allowNested && center.Current != null) return;

        if (ResponseFlow.Instance == null)
        {
            Debug.LogWarning("[测试] 场景缺少 ResponseFlow。");
            return;
        }

        CardRequest request = new CardRequest(kind)
        {
            Usage = usage,
            Source = Mainmanager.manager.enemyGeneral,
            Target = Mainmanager.manager.playerGeneral,
            Beneficiary = Mainmanager.manager.playerGeneral,
            CauseCardId = cause,
            Timeout = 8f
        };

        Debug.Log($"[测试] 打开请求 {request}");
        StartCoroutine(ResponseFlow.Instance.Ask(request));
    }

    
}
