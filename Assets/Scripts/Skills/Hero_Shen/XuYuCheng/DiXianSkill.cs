using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class DiXianSkill : SkillBase
{
    public override string Id => "DiXian";
    public override string DisplayName => "底线";

    public override bool IsLocked => true;

    public int InitialBottom { get; private set; }
    public int CurrentBottom { get; private set; }

    private bool ready;

    public override IEnumerator OnGameStartAsync()
    {
        ready = false;

        SkillSignBar signs = Owner.skillSigns;
        signs?.HideAll();

        yield return ReJudge("底线");
        ready = true;
    }

    public override IEnumerator OnBecomingCardTarget(CardMeta meta)
    {
        if (!ready || Owner == null || Owner.isdeath)
            yield break;

        if (meta.Point <= 0) yield break;
        if (meta.Point >= CurrentBottom) yield break;

        int old = CurrentBottom;
        CurrentBottom = meta.Point;
        int draw = old - CurrentBottom ;

        Owner.DrawCards(draw);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：底线",
            Color.green,
            1.5f);
        RefreshCurrentSign();

        yield return new WaitForSeconds(1.5f);

        yield break;
    }

    public override IEnumerator OnDamaged(
        General source,
        int amount,
        DamageType damageType)
    {
        if (!ready || Owner == null || Owner.isdeath)
            yield break;

        CurrentBottom = Mathf.Max(0, CurrentBottom - 1);

        int draw = Mathf.Min(4, InitialBottom - CurrentBottom);
        Owner.DrawCards(draw);

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：底线",
            Color.green,
            1.5f);
        RefreshCurrentSign();

        if (CurrentBottom == 0)
        {
            yield return new WaitForSeconds(1.2f);

            // 底线归零后的额外效果：对方获得你两张牌。
            yield return GiveTwoCardsToOpponent();
            yield return new WaitForSeconds(1.2f);
            yield return ReJudge("底线");
        }

        yield return new WaitForSeconds(1.5f);

        yield break;
    }

    private IEnumerator GiveTwoCardsToOpponent()
    {
        General opponent = Owner.GetOpponent();
        if (opponent == null || opponent.isdeath) yield break;
        if (!General.TargetHasAnyCard(Owner)) yield break;

        // 被获得方是玩家：玩家抽 AI 牌，弹选牌 UI。
        // 被获得方是 AI：AI 抽玩家牌，不弹 UI，自动选两张。
        if (opponent == Mainmanager.manager.playerGeneral)
        {
            if (ChouPaiUI.Instance == null) yield break;

            SkillTextUI.ShowText(
                SkillTextUI.AnchorOf(opponent),
                "\"" + Owner.endname + "\"发动技能：底线，请获得对方两张牌",
                Color.yellow,
                2.5f);

            ChouPaiUI.Instance.Show(Owner, new ChouPaiRequest
            {
                Title = "底线",
                AllowHand = true,
                AllowEquip = true,
                AllowJudgment = true,
                MinCount = 2,
                MaxCount = 2
            });

            yield return new WaitUntil(
                () => ChouPaiUI.Instance.Confirmed);

            List<ChouPaiPick> picks =
                new List<ChouPaiPick>(ChouPaiUI.Instance.Choices);

            ChouPaiUI.Instance.Hide();

            for (int i = 0; i < picks.Count; i++)
            {
                if (picks[i] == null) continue;

                yield return opponent.ApplyChouPai(
                    "ShunShouQianYang",
                    Owner,
                    picks[i]);
            }
        }
        else
        {
            SkillTextUI.ShowText(
                SkillTextUI.AnchorOf(opponent),
                "\"" + Owner.endname + "\"发动技能：底线，\"" + opponent.endname + "\"获得其两张牌",
                Color.blue,
                1.6f);

            yield return new WaitForSeconds(1.2f);
            // 被获得方是 AI：AI 抽玩家牌，自动选两张，优先装备。
            for (int i = 0; i < 2; i++)
            {
                if (!General.TargetHasAnyCard(Owner)) break;

                ChouPaiPick pick = Owner.ChooseAIChouPai(Owner);
                if (pick == null) break;

                yield return opponent.ApplyChouPai(
                    "ShunShouQianYang",
                    Owner,
                    pick);
            }
        }

        ResponseFlow.SyncUI();
    }

    private IEnumerator ReJudge(string title)
    {
        // 判定牌需要 scope；否则 SimpleJudge 的展示牌会直接进弃牌堆。
        DisplayFlow.ScopeHandle scope = null;

        if (DisplayFlow.Instance != null)
            scope = DisplayFlow.Instance.BeginScope(Owner);

        yield return PanDingUI.Instance.SimpleJudge(title);

        if (scope != null && DisplayFlow.Instance != null)
            DisplayFlow.Instance.EndScope(scope, 1.2f);

        int point = 1;

        if (PanDingUI.Instance.SimpleResult != null)
            point = Mathf.Max(1, PanDingUI.Instance.SimpleResult.dianshu);

        InitialBottom = point;
        CurrentBottom = point;

        RefreshAllSigns();
    }

    private void RefreshAllSigns()
    {
        SkillSignBar signs = Owner.skillSigns;
        if (signs == null) return;

        signs.Show(0, "初始\n" + InitialBottom);
        signs.Show(1, "当前\n" + CurrentBottom);
    }

    private void RefreshCurrentSign()
    {
        Owner.skillSigns?.SetText(
            1,
            "当前\n" + CurrentBottom);
    }
}
