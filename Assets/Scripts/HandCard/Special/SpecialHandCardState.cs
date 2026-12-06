using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 挂在单张手牌实例上的特殊标记容器。
///
/// 重要：
/// - 标记属于“这一张牌”，不是“这个牌名”；
/// - 两张同名【杀】可以只有其中一张带“胡笳”；
/// - 不订阅事件，不主动刷新 UI；
/// - 所有修改建议通过 SpecialHandCardService 进行，
///   由 Service 在修改后直接调用 View.Refresh()。
/// </summary>
[DisallowMultipleComponent]
public sealed class SpecialHandCardState : MonoBehaviour
{
    /// <summary>当前牌上的标记，按添加顺序保存。</summary>
    private readonly List<SpecialHandCardTag> tags =
        new List<SpecialHandCardTag>();

    /// <summary>供查询使用的只读列表。</summary>
    public IReadOnlyList<SpecialHandCardTag> Tags => tags;

    /// <summary>
    /// 添加或更新一个标记。
    /// 同一个 Id 只保留一条；重复添加时用新数据覆盖旧数据。
    /// </summary>
    public bool Add(SpecialHandCardTag tag)
    {
        if (tag == null || string.IsNullOrEmpty(tag.Id))
            return false;

        for (int i = 0; i < tags.Count; i++)
        {
            if (tags[i] != null && tags[i].Id == tag.Id)
            {
                tags[i] = tag;
                return true;
            }
        }

        tags.Add(tag);
        return true;
    }

    /// <summary>移除指定 Id 的标记。</summary>
    public bool Remove(string id)
    {
        if (string.IsNullOrEmpty(id))
            return false;

        for (int i = 0; i < tags.Count; i++)
        {
            if (tags[i] != null && tags[i].Id == id)
            {
                tags.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    /// <summary>清空这张牌上的全部标记。</summary>
    public void Clear()
    {
        tags.Clear();
    }

    /// <summary>是否存在某个标记。</summary>
    public bool Has(string id)
    {
        if (string.IsNullOrEmpty(id))
            return false;

        for (int i = 0; i < tags.Count; i++)
        {
            if (tags[i] != null && tags[i].Id == id)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 取显示优先级最高的标记。
    /// Priority 相同则取先添加的。
    /// </summary>
    public SpecialHandCardTag GetTop()
    {
        SpecialHandCardTag top = null;

        for (int i = 0; i < tags.Count; i++)
        {
            SpecialHandCardTag tag = tags[i];
            if (tag == null) continue;

            if (top == null || tag.Priority > top.Priority)
                top = tag;
        }

        return top;
    }
}
