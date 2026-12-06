// ============================================================
// CardFace.cs
// 职责：记住卡牌正面图，在牌背/牌面之间切换。
//
// 没有 Init/Awake：
//   prefab 是成品，第一次 SetFace 时 image.sprite 就是正面，
//   直接记下来即可。
// ============================================================

using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class CardFace : MonoBehaviour
{
    [SerializeField] private Image image;

    private Sprite front;

    /// <summary>设置正面/背面。第一次调用时缓存当前 sprite 作为正面。</summary>
    public void SetFace(bool faceUp, Sprite back)
    {
        if (image == null) image = GetComponent<Image>();
        if (image == null) return;

        if (front == null) front = image.sprite;

        if (faceUp)
        {
            if (front != null) image.sprite = front;
        }
        else if (back != null)
        {
            image.sprite = back;
        }
    }

    public Sprite FrontSprite => front;

    public void ShowFront(Sprite frontSprite)
    {
        if (frontSprite != null)
            front = frontSprite;

        ShowFront();
    }

    /// <summary>恢复正面。展示区用。</summary>
    public void ShowFront()
    {
        if (image == null) image = GetComponent<Image>();
        if (image == null) return;

        if (front == null) front = image.sprite;
        if (front != null) image.sprite = front;
    }
}
