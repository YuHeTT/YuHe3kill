using System.Collections;
using UnityEngine;

/// <summary>
/// 管哥：导管（正确 ID：DaoGuan）。
///
/// 出牌阶段可发动次数：
///   基础 1 次
///   + 饥渴获得的额外次数
///   + 疯狂获得的 20 次
///
/// 每次发动：
///   摸一张牌；
///   把刚摸到的这一张牌标记为“精液”；
///   累计本局发动次数 +1；
///   每累计 5 次，失去 1 点体力；若此时在狂躁状态，则退出狂躁。
///
/// 注意：
/// - DrawCards 是异步发牌，不能摸完立刻取最后一张；
/// - 标记只加给这一张实例，不影响其他同名牌。
/// </summary>
public sealed class DaoGuanSkill : SkillBase
{
    public override string Id => "DaoGuan";
    public override string DisplayName => "导管";

    public override bool IsActive => true;
    public override int AIPriority => 60;

    /// <summary>基础每阶段 1 次；额外次数由饥渴/疯狂提供。</summary>
    private const int BaseUsesPerPlayPhase = 1;

    private int usedThisPlayPhase;

    // 饥渴增加的是永久次数：本局后续每个出牌阶段都保留。
    private int permanentExtraUses;

    // 疯狂增加的是临时次数：只持续本回合，结束阶段清零。
    private int temporaryExtraUses;

    private int totalUses;

    private bool kuangZao;

    /// <summary>
    /// 动态次数：AI 的 ActivateAI 也会读取这个值，
    /// 因此额外次数生效后可以连续发动。
    /// </summary>
    public override int MaxUsesPerPlayPhase =>
        BaseUsesPerPlayPhase +
        permanentExtraUses +
        temporaryExtraUses;

    public int TotalUses => totalUses;

    public bool IsKuangZao => kuangZao;

    public override void OnGameStart()
    {
        usedThisPlayPhase = 0;
        permanentExtraUses = 0;
        temporaryExtraUses = 0;
        totalUses = 0;
        kuangZao = false;
        RefreshSigns();
    }

    public override IEnumerator OnPlayPhaseStartAsync()
    {
        usedThisPlayPhase = 0;
        RefreshSigns();
        yield break;
    }

    public override IEnumerator OnTurnEndAsync()
    {
        // 疯狂 +20 只持续本回合。
        // 饥渴的 permanentExtraUses 不在这里清除。
        temporaryExtraUses = 0;
        usedThisPlayPhase = 0;
        RefreshSigns();
        yield break;
    }

    public override bool CanActivate()
    {
        if (Owner == null || Owner.isdeath) return false;
        if (Owner.cardlistcontrol == null) return false;
        if (Owner==Mainmanager.manager.enemyGeneral && Owner.HPnow == 1 && totalUses % 5 == 4) return false;

        return usedThisPlayPhase < MaxUsesPerPlayPhase;
    }

    public override IEnumerator Activate(General target = null)
    {
        if (!CanActivate()) yield break;

        Transform hand = Owner.cardlistcontrol.transform;
        int before = hand.childCount;

        SkillTextUI.ShowText(
            SkillTextUI.AnchorOf(Owner),
            "\"" + Owner.endname + "\"发动技能：导管",
            Color.cyan,
            1.2f);

        // DrawCards 内部启动发牌协程，不能假设这一帧就落地。
        Owner.DrawCards(1);

        // 等新牌真正进入手牌区。
        while (!Owner.isdeath && hand.childCount <= before)
            yield return null;

        if (Owner.isdeath || hand.childCount <= before)
            yield break;

        GameObject drawn = hand.GetChild(hand.childCount - 1).gameObject;

        SpecialHandCardService.Add(drawn, new SpecialHandCardTag
        {
            Id = "JingYe",
            DisplayName = "精液",
            ShortText = "导管摸到的牌",
            Description = "使用此牌指定其他角色时，可令其中一个目标获得一层玷污。",
            Color = new Color(0.72f, 0.82f, 0.98f, 0.94f),
            Priority = 100,
            SourceSkillId = "DaoGuan"
        });

        usedThisPlayPhase++;
        totalUses++;
        RefreshSigns();

        // 每累计发动 5 次导管：失去 1 点体力；
        // 若在狂躁状态，同时退出狂躁。
        if (totalUses > 0 && totalUses % 5 == 0)
        {
            Owner.LoseHP(1);

            if (kuangZao)
                ExitKuangZao();

            // 失去体力可能进入濒死，必须等完。
            yield return FlowGate.WaitForEffects(Owner);
        }

        // 等标记/手牌 UI 刷新完成。
        yield return FlowGate.WaitForEffects(Owner);
    }

    /// <summary>
    /// 增加永久次数：饥渴使用。
    /// 本局后续出牌阶段都保留。
    /// </summary>
    public void AddPermanentUses(int amount)
    {
        if (amount <= 0) return;

        permanentExtraUses += amount;
        RefreshSigns();
    }

    /// <summary>
    /// 增加临时次数：疯狂使用。
    /// 只持续本回合，结束阶段清零。
    /// </summary>
    public void AddTemporaryUses(int amount)
    {
        if (amount <= 0) return;

        temporaryExtraUses += amount;
        RefreshSigns();
    }

    /// <summary>受到其他角色伤害时由饥渴调用。</summary>
    public void OnDamagedByOther(int damage)
    {
        if (damage <= 0) return;

        AddPermanentUses(damage * 2);
        EnterKuangZao();
    }

    public void EnterKuangZao()
    {
        kuangZao = true;
        RefreshSigns();
    }

    public void ExitKuangZao()
    {
        kuangZao = false;
        RefreshSigns();
    }

    /// <summary>
    /// 狂躁状态：管哥对其他角色造成的伤害 +1。
    ///
    /// 这里只负责“来源视角”的伤害修正；
    /// 真正的调用点在 General.TakeDamage，先于目标防具。
    /// </summary>
    public override int ModifyDamageDealt(
        General target,
        int amount,
        DamageType damageType)
    {
        if (!kuangZao) return amount;
        if (target == null || target == Owner) return amount;

        return amount + 1;
    }

    /// <summary>
    /// 标记区：
    /// 2 号槽：本局导管发动次数；
    /// 3 号槽：狂躁状态。
    ///
    /// 注意：DirtyMarkState 也使用 3 号槽；
    /// 1v1 下管哥通常不是玷污目标，暂不冲突。
    /// </summary>
    private void RefreshSigns()
    {
        if (Owner == null || Owner.skillSigns == null)
            return;

        Owner.skillSigns.Show(
            2,
            "导管\n" + totalUses + "/5");

        if (kuangZao)
            Owner.skillSigns.Show(3, "狂躁");
        else
            Owner.skillSigns.Hide(3);
    }
}
