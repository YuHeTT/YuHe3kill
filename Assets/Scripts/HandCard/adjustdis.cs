using System.Collections;
using System.Collections.Generic;
using System.Data;
using UnityEngine;
using UnityEngine.UI;

public class adjustdis : MonoBehaviour
{
    public GridLayoutGroup glg;
    public int Maxcnt = 6;
    public int top = 20;
    public int left = 10;
    // Start is called before the first frame update
    void Start()
    {
        if (glg == null) glg = GetComponent<GridLayoutGroup>();
    }

    // Update is called once per frame
    void Update()
    {
        int cnt = transform.childCount;

        int oldLeft = glg.padding.left;
        Vector2 oldSpacing = glg.spacing;

        if (cnt >= Maxcnt)
        {
            glg.spacing = new Vector2(-202 * (cnt - Maxcnt) / (cnt - 1) - 2, 0);
            glg.padding.left = left;
        }
        else
        {
            glg.spacing = Vector2.zero;
            glg.padding.left = left + 101 * (Maxcnt - cnt);
        }

        // 关键：改完 padding/spacing 后立即重建
        if (glg.padding.left != oldLeft || glg.spacing != oldSpacing)
            LayoutRebuilder.ForceRebuildLayoutImmediate(
                (RectTransform)transform);
    }

}
