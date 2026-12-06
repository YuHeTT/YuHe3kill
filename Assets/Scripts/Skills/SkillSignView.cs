using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class SkillSignView : MonoBehaviour
{
    [SerializeField] private GameObject root;
    [SerializeField] private Image icon;
    [SerializeField] private Text label;

    public void Show(string text, Sprite sprite = null)
    {
        root.SetActive(true);

        if (icon != null && sprite != null)
            icon.sprite = sprite;

        if (label != null)
            label.text = text;
    }

    public void SetText(string text)
    {
        if (label != null)
            label.text = text;
    }

    public void Hide()
    {
        root.SetActive(false);
    }
}
