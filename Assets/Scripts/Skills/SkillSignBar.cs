using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class SkillSignBar : MonoBehaviour
{
    [SerializeField]
    private SkillSignView[] slots =
        new SkillSignView[4];

    public void HideAll()
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null) slots[i].Hide();
    }

    public void Show(int index, string text)
    {
        if (index < 0 || index >= slots.Length) return;
        if (slots[index] == null) return;

        slots[index].Show(text);
    }

    public void Hide(int index)
    {
        if (index < 0 || index >= slots.Length) return;
        if (slots[index] != null) slots[index].Hide();
    }

    public void SetText(int index, string text)
    {
        if (index < 0 || index >= slots.Length) return;
        if (slots[index] != null)
            slots[index].SetText(text);
    }
}
