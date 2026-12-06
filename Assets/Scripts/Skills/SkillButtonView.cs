using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class SkillButtonView : MonoBehaviour
{
    public Button button;
    public Text label;
    public Image icon;

    private string skillId;
    private Action<string> onClick;

    public string SkillId => skillId;

    public void Bind(SkillBase skill, Action<string> onClick)
    {
        this.onClick = onClick;
        skillId = skill.Id;

        if (label != null)
            label.text = skill.DisplayName;

        // 不要禁用 icon：
        // 场景里的 icon 往往就是按钮自己的背景 Image，
        // 禁用后按钮会整个看不见。P3 先不使用独立图标。

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnClick);

        gameObject.SetActive(true);
    }

    public void Unbind()
    {
        skillId = null;
        onClick = null;
        button.onClick.RemoveAllListeners();
        gameObject.SetActive(false);
    }

    public void SetInteractable(bool value)
    {
        button.interactable = value;
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private void OnClick()
    {
        onClick?.Invoke(skillId);
    }
}
