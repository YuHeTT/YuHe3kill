using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 界诸葛亮：观星。
///
/// 准备阶段：
/// - 玩家询问是否发动；
/// - AI 默认不发动。
///
/// 观看牌堆顶：
/// - 存活角色数 >= 4：5 张
/// - 存活角色数 < 4：3 张
///
/// 选中牌放牌堆顶，未选中牌放牌堆底。
/// 如果全部置于牌堆底，回合结束时可以再次发动一次。
/// </summary>
public sealed class GuanXingSkill : SkillBase
{
    public override string Id => "GuanXing";
    public override string DisplayName => "观星";

    public override bool IsActive => false;

    private bool allBottomThisTurn;
    private bool extraUsed;

    public override void OnGameStart()
    {
        allBottomThisTurn = false;
        extraUsed = false;
    }

    public override IEnumerator OnTurnStartAsync()
    {
        allBottomThisTurn = false;
        extraUsed = false;

        if (Owner == null || Owner.isdeath) yield break;
        if (CardController.Instance == null) yield break;

        // AI 默认不发动观星。
        if (Owner != Player()) yield break;

        bool use = false;
        yield return AskYesNo(
            "是否发动观星？",
            value => use = value);

        if (!use) yield break;

        yield return DoGuanXing();
    }

    public override IEnumerator OnTurnEndAsync()
    {
        if (!allBottomThisTurn || extraUsed) yield break;
        if (Owner == null || Owner.isdeath) yield break;
        if (Owner != Player()) yield break;

        bool use = false;
        yield return AskYesNo(
            "观星：全部牌置于牌堆底，是否再次发动？",
            value => use = value);

        if (!use) yield break;

        extraUsed = true;
        yield return DoGuanXing();
    }

    private IEnumerator DoGuanXing()
    {
        int count = GetLookCount();
        if (count <= 0) yield break;

        LookCardsResult result = new LookCardsResult();
        yield return LookCardsFlow.Ask(
            new LookCardsRequest
            {
                Source = Owner,
                Zone = LookZone.DeckTop,
                Count = count+9,
                Reason = "观星",
                ConfirmAction = LookConfirmAction.SplitTopBottom,
                SelectedToTop = true,
                AllowMultiple = true,
                RequireSelection = false
            },
            result);

        if (result.Canceled) yield break;

        int total = result.ToTopCount + result.ToBottomCount;
        allBottomThisTurn = total > 0 &&
                            result.ToBottomCount == total;
    }

    private int GetLookCount()
    {
        int alive = 0;
        if (Mainmanager.manager != null)
        {
            if (Mainmanager.manager.playerGeneral != null &&
                !Mainmanager.manager.playerGeneral.isdeath)
                alive++;

            if (Mainmanager.manager.enemyGeneral != null &&
                !Mainmanager.manager.enemyGeneral.isdeath)
                alive++;
        }

        return alive < 4 ? 3 : 5;
    }

    private static General Player()
    {
        return Mainmanager.manager != null
            ? Mainmanager.manager.playerGeneral
            : null;
    }

    private IEnumerator AskYesNo(string text, Action<bool> result)
    {
        if (Owner != Player() || SkillChooseUI.Instance == null)
        {
            result?.Invoke(false);
            yield break;
        }

        SkillChooseRequest request = new SkillChooseRequest
        {
            CenterText = text,
            MinSelect = 0,
            MaxSelect = 0,
            NoCancel = false
        };

        yield return SkillChooseUI.Instance.Ask(request);
        result?.Invoke(request.Confirmed);
    }
}
