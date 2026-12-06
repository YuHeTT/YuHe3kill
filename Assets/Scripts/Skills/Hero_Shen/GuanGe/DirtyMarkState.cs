using UnityEngine;

/// <summary>
/// “玷污”层数容器。
///
/// 挂在被玷污的角色身上，而不是管哥身上：
/// 这样手牌上限、结束阶段和标记显示都能直接读目标角色。
///
/// 标记区使用 SkillSignBar 的 3 号槽。
/// 当前帝线使用 0/1 号槽，3 号槽留给本测试技能。
/// </summary>
[DisallowMultipleComponent]
public sealed class DirtyMarkState : MonoBehaviour
{
    /// <summary>当前玷污层数。</summary>
    public int Layers { get; private set; }

    /// <summary>标记区槽位。</summary>
    private const int SignIndex = 3;

    /// <summary>取目标身上的玷污状态；没有则创建。</summary>
    public static DirtyMarkState Ensure(General target)
    {
        if (target == null) return null;

        DirtyMarkState state =
            target.GetComponent<DirtyMarkState>();

        if (state == null)
            state = target.gameObject.AddComponent<DirtyMarkState>();

        return state;
    }

    /// <summary>取已有状态；没有返回 null。</summary>
    public static DirtyMarkState Get(General target)
    {
        if (target == null) return null;
        return target.GetComponent<DirtyMarkState>();
    }

    /// <summary>给目标增加若干层玷污。</summary>
    public static void AddLayers(General target, int amount)
    {
        if (target == null || target.isdeath || amount <= 0)
            return;

        DirtyMarkState state = Ensure(target);
        if (state == null) return;

        state.Layers += amount;
        state.RefreshSign();
    }

    /// <summary>当前层数。</summary>
    public static int GetLayers(General target)
    {
        DirtyMarkState state = Get(target);
        return state != null ? state.Layers : 0;
    }

    /// <summary>清空目标的所有玷污层数。</summary>
    public static void ClearLayers(General target)
    {
        DirtyMarkState state = Get(target);
        if (state == null) return;

        state.Layers = 0;
        state.RefreshSign();
    }

    /// <summary>
    /// 计算被玷污后的手牌上限。
    /// 只做减法，不在这里判断最低值；调用方负责 Mathf.Max。
    /// </summary>
    public static int ApplyHandLimit(General target, int limit)
    {
        int layers = GetLayers(target);
        return limit - layers;
    }

    /// <summary>刷新标记区显示。</summary>
    private void RefreshSign()
    {
        General owner = GetComponent<General>();
        if (owner == null || owner.skillSigns == null)
            return;

        if (Layers > 0)
        {
            owner.skillSigns.Show(
                SignIndex,
                "玷污\n" + Layers);
        }
        else
        {
            owner.skillSigns.Hide(SignIndex);
        }
    }
}
