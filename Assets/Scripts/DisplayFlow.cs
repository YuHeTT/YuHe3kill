using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 展示区生命周期管理器（P26）。
///
/// ============================================================
/// 核心思想：按“结算作用域”分桶
/// ============================================================
///
/// 不是每次清空都清空整个 displayarea，而是：
///
/// - 每次 BeginScope 创建一个独立的展示作用域；
/// - Show 只把牌登记到“当前作用域”；
/// - EndScope 只清理这个作用域里的牌；
/// - 其他正在结算的作用域，牌继续留在展示区。
///
/// 例子：
///
/// scope A：玩家使用锦囊，对手无懈，玩家再无懈
///   handle = BeginScope(this)
///   Show(锦囊)
///   Show(无懈1)
///   Show(无懈2)
///   EndScope(handle)        // 0.8 秒后一起清这三张
///
/// scope B：使用杀，雌雄弃牌，八卦判定，闪
///   handle = BeginScope(this)
///   Show(杀)
///   Show(雌雄弃牌)
///   Show(八卦判定牌)
///   Show(闪)
///   EndScope(handle)        // 0.8 秒后一起清这四张
///
/// 响应牌和子效果不创建新的 scope。
///
/// 这样不会出现“后一个无懈把前一个锦囊和无懈提前清空”的问题。
///
/// ============================================================
/// 和旧方案的区别
/// ============================================================
///
/// 旧方案只有一个全局 depth 和一个全局 pending clear：
///
///     BeginScope  depth++
///     EndScope    depth--
///     depth == 0  清空全部展示区
///
/// 问题：
/// - 内层结束仍可能清空外层；
/// - 一个旧计时器会影响所有作用域；
/// - 无法表达“只清理同一 depth 的牌”。
///
/// 新方案：
///
///     List<Scope> scopes
///     每个 Scope 有自己的 Cards 和 ClearRoutine
///
/// EndScope 只处理自己这一层。
///
/// ============================================================
/// discard 的定位
/// ============================================================
///
/// discard 只用于“技能单次弃牌”：
///
/// 当前已有 scope（例如杀结算里的雌雄弃牌）：
///
///     DisplayFlow.Instance.Show(card);
///
/// 没有外层 scope 时：
///
///     ScopeHandle handle =
///         DisplayFlow.Instance.BeginScope(this);
///     DisplayFlow.Instance.Show(card);
///     DisplayFlow.Instance.EndScope(handle, 1.5f);
///
/// 弃牌阶段因为会连续弃多张，不走 discard：
///
///     阶段开始：handle = BeginScope(this)
///     每张牌：Show(card)
///     阶段结束：EndScope(handle)
///
/// 这样弃牌阶段只产生一次清空，且不会误伤其他正在结算的作用域。
///
/// ============================================================
/// 尚未接入
/// ============================================================
///
/// 本脚本只提供 DisplayFlow 本身，没有修改 General、WuXieFlow、
/// PanDingFlow、CardController 等脚本。接入步骤见
/// Docx/阶段方案-P26.md。
/// </summary>
public class DisplayFlow : MonoBehaviour
{
    public static DisplayFlow Instance { get; private set; }

    /// <summary>当前仍在进行的作用域数量。</summary>
    public int Depth => scopes.Count;

    /// <summary>是否还有作用域在等待延迟清空。</summary>
    public bool HasPendingClear
    {
        get
        {
            for (int i = 0; i < endedScopes.Count; i++)
            {
                if (endedScopes[i].ClearRoutine != null)
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// 正在进行的展示作用域。
    /// 后进先出：最后一个就是当前作用域。
    /// </summary>
    private readonly List<Scope> scopes = new List<Scope>();

    /// <summary>
    /// 已经 EndScope、等待延迟清空的作用域。
    /// 保留它是为了 Transfer 时还能找到自己的牌。
    /// </summary>
    private readonly List<Scope> endedScopes = new List<Scope>();

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 开始一次独立结算的展示作用域。
    ///
    /// 不取消任何旧的清空计时器：
    /// 旧作用域的清空只能影响旧作用域自己的牌。
    /// </summary>
    public ScopeHandle BeginScope(object owner = null)
    {
        Scope scope = new Scope
        {
            Owner = owner
        };

        ScopeHandle handle = new ScopeHandle
        {
            Scope = scope
        };

        scope.Handle = handle;
        scopes.Add(scope);

        return handle;
    }

    /// <summary>当前栈顶 scope 的 handle；没有则为 null。</summary>
    public ScopeHandle CurrentHandle =>
        CurrentScope != null
            ? CurrentScope.Handle
            : null;

    /// <summary>
    /// 把一张牌登记到当前作用域。
    ///
    /// 只登记，不移动牌。
    /// 真正放进 displayarea 仍由 General.ShowDiscardCard 完成。
    /// </summary>
    public void Show(GameObject card)
    {
        if (card == null)
            return;

        Scope scope = CurrentScope;
        if (scope == null)
        {
            Debug.LogWarning(
                "[DisplayFlow] Show 没有 BeginScope，牌不会参与自动清空");
            return;
        }

        if (!scope.Cards.Contains(card))
            scope.Cards.Add(card);
    }

    /// <summary>
    /// 把牌从当前/最近的作用域中移除。
    ///
    /// 用于：
    /// - 闪电转移到下一个判定区；
    /// - 判定牌回手；
    /// - 装备牌进入装备区；
    /// - 顺手/五谷获得的牌。
    ///
    /// 调用方必须自己完成实际移动。
    /// </summary>
    public void Transfer(GameObject card)
    {
        if (card == null)
            return;

        // 先找正在进行的 scope，再找等待清空的 scope。
        for (int i = scopes.Count - 1; i >= 0; i--)
        {
            if (scopes[i].Cards.Remove(card))
                return;
        }

        for (int i = endedScopes.Count - 1; i >= 0; i--)
        {
            if (endedScopes[i].Cards.Remove(card))
                return;
        }
    }

    /// <summary>
    /// 结束当前作用域。
    ///
    /// 只清空这个 scope 里登记的牌。
    /// 其他 scope 的牌继续留在展示区。
    /// </summary>
    public void EndScope(ScopeHandle handle, float delay = 0.8f)
    {
        if (handle == null || handle.Ended)
            return;

        Scope scope = handle.Scope;
        if (scope == null)
        {
            handle.Ended = true;
            return;
        }

        int index = scopes.IndexOf(scope);
        if (index < 0)
        {
            Debug.LogWarning(
                $"[DisplayFlow] EndScope 找不到 handle，可能重复结束或已被 ClearNow。owner={scope.Owner}");
            handle.Ended = true;
            return;
        }

        scopes.RemoveAt(index);
        handle.Ended = true;

        if (scope.Cards.Count == 0)
            return;

        endedScopes.Add(scope);
        scope.ClearRoutine = StartCoroutine(ClearScopeRoutine(scope, delay));
    }

    /// <summary>
    /// 立即清空所有正在等待/进行中的作用域。
    /// 只建议调试或强制结束对局时使用。
    /// </summary>
    public void ClearNow()
    {
        // 停止所有等待中的清空。
        for (int i = 0; i < endedScopes.Count; i++)
        {
            if (endedScopes[i].ClearRoutine != null)
            {
                StopCoroutine(endedScopes[i].ClearRoutine);
                endedScopes[i].ClearRoutine = null;
            }
        }

        // 先清已经结束的 scope。
        for (int i = 0; i < endedScopes.Count; i++)
            FlushScope(endedScopes[i]);

        // 再清还有活动 scope 的牌。
        for (int i = 0; i < scopes.Count; i++)
        {
            if (scopes[i].Handle != null)
                scopes[i].Handle.Ended = true;

            FlushScope(scopes[i]);
        }

        endedScopes.Clear();
        scopes.Clear();
    }

    private IEnumerator ClearScopeRoutine(Scope scope, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        scope.ClearRoutine = null;
        endedScopes.Remove(scope);

        FlushScope(scope);
    }

    /// <summary>
    /// 只清空 scope 自己登记的牌，绝对不碰其他 scope 的牌。
    /// </summary>
    private void FlushScope(Scope scope)
    {
        Transform area = GetDisplayArea();

        for (int i = 0; i < scope.Cards.Count; i++)
        {
            GameObject card = scope.Cards[i];

            if (card == null)
                continue;

            // 只有还留在展示区的牌才送进弃牌堆。
            // 已经 Transfer 到判定区/装备区/手牌的自然跳过。
            if (area != null &&
                card.transform.parent == area &&
                CardController.Instance != null)
            {
                CardController.Instance.MoveToDiscard(card);
            }
        }

        scope.Cards.Clear();
    }

    private Scope CurrentScope =>
        scopes.Count > 0
            ? scopes[scopes.Count - 1]
            : null;

    private static Transform GetDisplayArea()
    {
        if (Mainmanager.manager == null)
            return null;

        General player = Mainmanager.manager.playerGeneral;
        if (player == null || player.displayarea == null)
            return null;

        // 1v1 当前玩家/敌人共用同一个 displayarea。
        return player.displayarea.transform;
    }

    /// <summary>
    /// 一个独立的展示作用域。
    /// </summary>
    /// <summary>
    /// 一次 BeginScope 返回的句柄。
    /// EndScope(handle) 只结束这个句柄对应的 scope。
    /// </summary>
    public sealed class ScopeHandle
    {
        internal Scope Scope;
        internal bool Ended;
    }

    internal class Scope
    {
        public ScopeHandle Handle;
        public object Owner;

        public readonly List<GameObject> Cards =
            new List<GameObject>();

        public Coroutine ClearRoutine;
    }
}
