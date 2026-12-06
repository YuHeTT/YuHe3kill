using System.Collections;
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 延时锦囊判定流程。
/// 玩家/敌人的判定阶段把 pandingList 传进来，本类从最后一个子物体开始倒序判定。
///
/// 依赖：
/// - PanDingUI：PanDingBG、Origin、Result、PanDingtext；
/// - EquipmentCard.handCard：判定区展示件指向实际隐藏手牌；
/// - CardController.DrawCard / SpawnReveal：P21 的花色/点数；
/// - WuXieFlow：判定前询问无懈。
///
/// 跳过阶段的结果放在静态字段 SkipMopai / SkipChuPai，
/// 由 playercontroller / Enemycontroller 在 Resolve 结束后读取。
/// </summary>
public class PanDingFlow : MonoBehaviour
{
    [Header("双方判定区")]
    [SerializeField] private Transform playerPandingList; // playerUI/PanDinglist
    [SerializeField] private Transform enemyPandingList;  // enemyUI/PanDinglist (1)

    [Header("闪电转移")]
    [SerializeField] private GameObject shanDianDisplayPrefab; // PanDing/ShanDian.prefab

    /// <summary>玩家判定阶段是否跳过摸牌。</summary>
    public static bool SkipMopai { get; private set; }

    /// <summary>玩家判定阶段是否跳过出牌。</summary>
    public static bool SkipChuPai { get; private set; }

    /// <summary>全局唯一实例。</summary>
    public static PanDingFlow Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    /// <summary>销毁时清空单例。</summary>
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>根据 General 取对应判定区。</summary>
    public Transform GetPandingList(General general)
    {
        if (general == null || Mainmanager.manager == null)
            return null;

        return general == Mainmanager.manager.playerGeneral
            ? playerPandingList
            : enemyPandingList;
    }

    /// <summary>
    /// 执行一次完整判定阶段。
    /// 判定区为空会立即返回，不显示 PanDingBG。
    /// </summary>
    public IEnumerator Resolve(General judge)
    {
        yield return Resolve(judge, GetPandingList(judge));
    }

    /// <summary>
    /// 执行一次完整判定阶段。
    /// 显式传入 pandingList，便于控制器直接使用自己的判定区引用。
    /// </summary>
    public IEnumerator Resolve(General judge, Transform pandingList)
    {
        SkipMopai = false;
        SkipChuPai = false;

        if (judge == null || pandingList == null)
            yield break;

        // 判定区为空：直接结束，由调用方进入摸牌阶段。
        if (pandingList.childCount == 0)
            yield break;

        if (PanDingUI.Instance == null)
            yield break;


        //先记录，避免闪电重复判定
        List<Transform> pending = new List<Transform>();

        for (int i = 0; i < pandingList.childCount; i++)
            pending.Add(pandingList.GetChild(i));

        // 从最后一个开始倒序
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (GameController.Instance != null &&
                GameController.Instance.IsGameOver)
                yield break;

            Transform current = pending[i];
            if (current == null) continue;

            GameObject display = current.gameObject;
            EquipmentCard link = display.GetComponent<EquipmentCard>();

            if (link == null || link.handCard == null)
            {
                display.transform.SetParent(null, false);
                Destroy(display);
                yield return null;
                continue;
            }

            yield return ResolveOne(judge, display, link);
        }

    }

    /// <summary>
    /// 单次判定：
    /// 展示 PanDingBG → 展示件销毁、实际牌进 Origin → 问无懈
    /// → 抽判定牌 → 比较结果 → 文本 → 效果 → 清理。
    /// </summary>
    private IEnumerator ResolveOne(
        General judge,
        GameObject display,
        EquipmentCard link)
    {
        PanDingUI ui = PanDingUI.Instance;
        if (ui == null) yield break;

        string cardName = display.name;
        GameObject handCard = link.handCard;

        ui.ShowBG(CardDisplayName(cardName));

        // 判定区展示件销毁，实际手牌作为 Origin 子物体。
        Destroy(display);

        //origin图片
        if (handCard != null)
        {
            handCard.SetActive(true);

            // 延时锦囊的实际牌来自手牌，可能仍是牌背。
            // 进入 Origin 前必须翻正，否则乐不思蜀/兵粮/闪电显示背面。
            CardFace face = handCard.GetComponent<CardFace>();
            if (face != null)
                face.ShowFront();

            handCard.transform.SetParent(ui.OriginRoot, false);

            RectTransform handRect =
                handCard.GetComponent<RectTransform>();

            if (handRect != null)
            {
                handRect.anchorMin = new Vector2(0.5f, 0.5f);
                handRect.anchorMax = new Vector2(0.5f, 0.5f);
                handRect.pivot = new Vector2(0.5f, 0.5f);
                handRect.anchoredPosition = Vector2.zero;
                handRect.localPosition = Vector3.zero;
                handRect.localScale = Vector3.one;
            }

        }

        // 判定前询问无懈；使用时不问，只在判定时问。
        if (WuXieFlow.Instance != null)
        {
            WuXieResult wuXie = new WuXieResult();
            yield return WuXieFlow.Instance.Ask(
                judge, cardName, wuXie, judge);

            if (wuXie.Canceled)
            {
                ui.HideBG();

                if (handCard != null)
                {
                    if (cardName == "ShanDian")
                    {
                        // 闪电被无懈：不弃置，转到下一个人判定区。
                        TransferLightning(judge, handCard);
                    }
                    else
                    {
                        // 乐不思蜀 / 兵粮寸断：进弃牌堆。
                        judge.ShowDiscardCard(handCard);
                    }
                }

                yield return new WaitForSeconds(0.8f);
                yield break;
            }

        }

        yield return new WaitForSeconds(0.3f);

        // 从牌堆顶抽判定牌到 Result。
        if (CardController.Instance == null)
        {
            ui.HideBG();
            if (handCard != null)
                judge.ShowDiscardCard(handCard);
            yield break;
        }

        CardController.DeckCard data = CardController.Instance.DrawCard();

        if (string.IsNullOrEmpty(data.prefabName))
        {
            ui.HideBG();
            if (handCard != null)
                judge.ShowDiscardCard(handCard);
            yield break;
        }

        GameObject resultCard = CardController.Instance.SpawnReveal(
            data, ui.ResultRoot);

        CardButton result = resultCard != null
            ? resultCard.GetComponent<CardButton>()
            : null;

        bool effective = Evaluate(cardName, result);

        yield return new WaitForSeconds(1f);

        ui.HideBG();
        string displayName = CardDisplayName(cardName);

        if (effective)
        {
            ui.ShowText(
                $"{judge.endname}的{displayName}生效，" +
                EffectText(cardName));
        }
        else
        {
            ui.ShowText($"{judge.endname}的{displayName}失效");
        }


        yield return new WaitForSeconds(1.2f);

        ui.HideText();

        ApplyEffect(judge, cardName, effective);
        if (cardName == "ShanDian" && effective)
            yield return FlowGate.WaitForEffects();

        // 闪电/判定伤害可能已经结束对局。对局结束后不要再把判定牌/延时锦囊
        // Show 到展示区，否则会在 ClearNow 之后又留下无法自动清理的牌。
        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            yield break;

        // 判定牌进弃牌堆。
        if (resultCard != null)
            judge.ShowDiscardCard(resultCard);

        // 闪电失效要转移，不能弃置；其余都弃置。
        if (cardName == "ShanDian" && !effective)
        {
            TransferLightning(judge, handCard);
        }
        else if (handCard != null)
        {
            judge.ShowDiscardCard(handCard);
        }
    }


    #region 生效文字说明
    private static string CardDisplayName(string id)
    {
        if (id == "LeBuSiShu") return "乐不思蜀";
        if (id == "BingLiangCunDuan") return "兵粮寸断";
        if (id == "ShanDian") return "闪电";
        return id;
    }

    private static string EffectText(string id)
    {
        if (id == "LeBuSiShu") return "跳过出牌阶段";
        if (id == "BingLiangCunDuan") return "跳过摸牌阶段";
        if (id == "ShanDian") return "受到3点雷电伤害";
        return "";
    }
    #endregion

    /// <summary>
    /// 比较判定牌：
    /// 乐不思蜀红桃失效；兵粮寸断梅花失效；
    /// 闪电黑桃 2–9 生效。
    /// </summary>
    private static bool Evaluate(string cardName, CardButton result)
    {
        if (result == null) return false;

        if (cardName == "LeBuSiShu")
            return result.huase != HuaSe.HongTao;

        if (cardName == "BingLiangCunDuan")
            return result.huase != HuaSe.MeiHua;

        if (cardName == "ShanDian")
            return result.huase == HuaSe.HeiTao &&
                   result.dianshu >= 2 &&
                   result.dianshu <= 9;

        return false;
    }

    /// <summary>
    /// 执行判定效果。
    /// 乐/兵粮只设置跳过标记，真正跳阶段由控制器读取。
    /// 闪电直接造成 3 点伤害（P21 的 DamageType 参数后续接入）。
    /// </summary>
    private static void ApplyEffect(
        General judge,
        string cardName,
        bool effective)
    {
        if (!effective) return;

        if (cardName == "LeBuSiShu")
            SkipChuPai = true;

        if (cardName == "BingLiangCunDuan")
            SkipMopai = true;

        if (cardName == "ShanDian")
            judge.TakeDamage(3, judge, DamageType.Lei);
    }

    /// <summary>
    /// 闪电失效：把实际牌转到对方判定区，展示件新建。
    /// </summary>
    private void TransferLightning(General judge, GameObject handCard)
    {
        if (judge == null || handCard == null) return;

        if (shanDianDisplayPrefab == null)
        {
            judge.ShowDiscardCard(handCard);
            return;
        }

        General next = judge.GetOpponent();
        if (next == null || next.isdeath)
        {
            judge.ShowDiscardCard(handCard);
            return;
        }

        Transform nextList = GetPandingList(next);
        if (nextList == null)
        {
            judge.ShowDiscardCard(handCard);
            return;
        }

        for (int i = 0; i < nextList.childCount; i++)
        {
            if (nextList.GetChild(i).name == "ShanDian")
            {
                // 对方已有闪电，不再重复放入。
                ReturnLightningToCurrent(judge, handCard);
                return;
            }
        }


        GameObject display = Instantiate(
            shanDianDisplayPrefab, nextList, false);
        display.name = "ShanDian";

        EquipmentCard link = display.GetComponent<EquipmentCard>();
        if (link == null) link = display.AddComponent<EquipmentCard>();
        link.handCard = handCard;

        // 避免下一轮 ShowBG 的 ClearChildren 把实际牌销毁。
        handCard.transform.SetParent(
            CardController.Instance.transform, false);
        handCard.SetActive(false);
    }

    //对方有闪电放回自己判定区
    private void ReturnLightningToCurrent( General judge, GameObject handCard)
    {
        Transform selfList = GetPandingList(judge);
        if (selfList == null)
        {
            judge.ShowDiscardCard(handCard);
            return;
        }

        GameObject display = Instantiate(
            shanDianDisplayPrefab, selfList, false);
        display.name = "ShanDian";

        EquipmentCard link = display.GetComponent<EquipmentCard>();
        if (link == null)
            link = display.AddComponent<EquipmentCard>();

        link.handCard = handCard;

        handCard.transform.SetParent(
            CardController.Instance.transform, false);
        handCard.SetActive(false);
    }

}
