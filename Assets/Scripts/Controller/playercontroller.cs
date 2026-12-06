using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家回合状态机。
/// 回合流程：准备 → 判定 → 摸牌 → 出牌 → 弃牌 → 结束 → 回合外。
/// 每个阶段拆成 Enter（进入时执行一次）、Update（阶段内每帧执行）、Exit（离开时执行一次）三个钩子。
/// 目前只搭空框架，具体阶段规则后续补充。
/// </summary>
public class playercontroller : MonoBehaviour
{
    [Header("状态机")]
    public Period currentPeriod = Period.ZhunBei;

    public General playerGeneral;
    public GameObject playercardlist;

    public GameObject ChupaiUI;
    public GameObject QipaiUI;

    private DisplayFlow.ScopeHandle pandingScopeHandle;
    private DisplayFlow.ScopeHandle qipaiScopeHandle;


    // Start is called before the first frame update
    void Start()
    {
        // 与 enemybase 的写法一致：启动时手动进入初始阶段
        playerGeneral = Mainmanager.manager.playerGeneral;
        playercardlist = Mainmanager.manager.playercardlist;
        // 把“上限怎么算”交给手牌区，UI 不再自己读回合状态
        if (Mainmanager.manager.plcanchoosecnt != null)
        {
            Mainmanager.manager.plcanchoosecnt.LimitProvider = GetSelectLimit;
            Mainmanager.manager.plcanchoosecnt.RefreshLimit();
        }
    }

    // Update is called once per frame
    void Update()
    {
        switch (currentPeriod)
        {
            case Period.ZhunBei:  ZhunBeiUpdate();  break;
            case Period.Panding:  PandingUpdate();  break;
            case Period.Mopai:    MopaiUpdate();    break;
            case Period.ChuPai:   ChuPaiUpdate();   break;
            case Period.QiPai:    QiPaiUpdate();    break;
            case Period.End:      EndUpdate();      break;
            case Period.HuiHeWai: HuiHeWaiUpdate(); break;
        }
    }

    /// <summary>
    /// 切换阶段：先退出当前阶段，再进入新阶段。
    /// </summary>
    public virtual void ChangePeriod(Period newPeriod)
    {
        if (newPeriod == currentPeriod) return;

        // 退出当前阶段
        switch (currentPeriod)
        {
            case Period.ZhunBei: ZhunBeiExit(); break;
            case Period.Panding: PandingExit(); break;
            case Period.Mopai: MopaiExit(); break;
            case Period.ChuPai: ChuPaiExit(); break;
            case Period.QiPai: QiPaiExit(); break;
            case Period.End: EndExit(); break;
            case Period.HuiHeWai: HuiHeWaiExit(); break;
        }

        currentPeriod = newPeriod;

        // 进入新阶段
        switch (newPeriod)
        {
            case Period.ZhunBei: ZhunBeiEnter(); break;
            case Period.Panding: PandingEnter(); break;
            case Period.Mopai: MopaiEnter(); break;
            case Period.ChuPai: ChuPaiEnter(); break;
            case Period.QiPai: QiPaiEnter(); break;
            case Period.End: EndEnter(); break;
            case Period.HuiHeWai: HuiHeWaiEnter(); break;
        }
        // 阶段变了，上限跟着变
        if (Mainmanager.manager != null && Mainmanager.manager.plcanchoosecnt != null)
        {
            Mainmanager.manager.plcanchoosecnt.RefreshLimit();
        }
        //可点性也要变
        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();

    }

    #region 手牌可选数量及出牌UI隐藏
    private int skillSelectLimit = 0;

    public bool IsSkillSelecting => skillSelectLimit > 0;

    public void BeginSkillSelect(int limit)
    {
        skillSelectLimit = Mathf.Max(0, limit);

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcanchoosecnt != null)
        {
            Mainmanager.manager.plcanchoosecnt.RefreshLimit();
        }

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();

        SetPlayUIVisible(false);
        ResponseFlow.SyncUI();
    }

    public void EndSkillSelect()
    {
        skillSelectLimit = 0;

        if (Mainmanager.manager != null &&
            Mainmanager.manager.plcanchoosecnt != null)
        {
            Mainmanager.manager.plcanchoosecnt.RefreshLimit();
        }

        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();

        ResponseFlow.SyncUI();
    }


    /// <summary>
    /// 当前允许同时勾选几张手牌。这是“阶段 → 上限”的唯一映射。
    /// </summary>
    public int GetSelectLimit()
    {
        //技能最优先
        if (skillSelectLimit > 0)
            return skillSelectLimit;

        // 响应窗口优先：有请求时，上限由请求决定
        CardRequestCenter center = CardRequestCenter.Instance;
        CardRequest current = center != null ? center.Current : null;
        if (current != null)
        {
            // 多目标请求：玩家是目标，且本轮还没放弃，才能选
            if (playerGeneral != null
                && current.IsTarget(playerGeneral)
                && !current.HasPassed(playerGeneral))
            {
                return Mathf.Max(0, current.MaxCount);
            }

            return 0;
        }


        switch (currentPeriod)
        {
            case Period.ChuPai:
                return 1;

            case Period.QiPai:
                int hand = playercardlist != null ? playercardlist.transform.childCount : 0;
                int limit = playerGeneral.cardcntmax;
                return Mathf.Max(0, hand - limit);

            default:
                return 0;
        }
    }

    // 响应牌时隐藏出牌UI
    public void SetPlayUIVisible(bool visible)
    {
        if (ChupaiUI != null) ChupaiUI.SetActive(visible && currentPeriod == Period.ChuPai);
        if (QipaiUI != null) QipaiUI.SetActive(visible && currentPeriod == Period.QiPai);
    }

    #endregion

    #region 状态机

    // ---------- 准备阶段 ----------
    public virtual void ZhunBeiEnter()
    {
        if (playerGeneral != null)
        {
            playerGeneral.cnt_sha = 1;
            playerGeneral.cnt_jiu = 1;
            playerGeneral.isjiu = false;
        }

        StartCoroutine(ZhunBeiRoutine());
    }

    private IEnumerator ZhunBeiRoutine()
    {
        General enemy = Mainmanager.manager != null
            ? Mainmanager.manager.enemyGeneral
            : null;

        // 每轮开始：双方都收到，且可以等待濒死/UI。
        if (playerGeneral != null && playerGeneral.Skills != null)
            yield return playerGeneral.Skills.OnRoundStartAsync();

        if (enemy != null && enemy.Skills != null)
            yield return enemy.Skills.OnRoundStartAsync();

        yield return FlowGate.WaitUntilSettled();

        if (playerGeneral == null || playerGeneral.isdeath)
            yield break;

        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            yield break;

        // 翻面：翻回并跳过自己的准备阶段及其后所有阶段。
        // 每轮开始钩子必须先执行；ChangePeriod 之后必须 yield break，
        // 否则协程会继续执行本回合准备阶段和 ZhunBeiEnd。
        if (playerGeneral.isfanmian)
        {
            playerGeneral.isfanmian = false;
            yield return new WaitForSeconds(0.5f);
            ChangePeriod(Period.HuiHeWai);
            yield break;
        }

        //先执行自己准备阶段
        if (playerGeneral.Skills != null)
            yield return playerGeneral.Skills.OnTurnStartAsync();

        yield return FlowGate.WaitUntilSettled();

        if (playerGeneral == null || playerGeneral.isdeath)
            yield break;

        // 其他角色（敌人）准备阶段开始。
        if (enemy != null && enemy.Skills != null)
            yield return enemy.Skills
                .OnOtherTurnStartAsync(playerGeneral);

        yield return FlowGate.WaitUntilSettled();

        if (playerGeneral == null || playerGeneral.isdeath)
            yield break;

        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            yield break;

        

        ZhunBeiEnd();
    }

    public virtual void ZhunBeiUpdate() 
    {
       
    }
    public virtual void ZhunBeiEnd()
    {
        DelayThen(2f, Period.Panding);
    }
    public virtual void ZhunBeiExit() { }
    public void ZhunBeiToPanding()
    {
        ChangePeriod(Period.Panding);
    }

    // ---------- 判定阶段 ----------
    public virtual void PandingEnter()
    {
        StartCoroutine(ResolvePandingPhase(playerGeneral));
    }

    private IEnumerator ResolvePandingPhase(General judge)
    {
        // 判定阶段一个 scope；判定牌/延时锦囊 Show 到其中。
        pandingScopeHandle =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(this)
                : null;

        yield return PanDingFlow.Instance.Resolve(judge);

        if (pandingScopeHandle != null)
        {
            DisplayFlow.Instance.EndScope(
                pandingScopeHandle, 1.2f);

            pandingScopeHandle = null;
        }

        yield return FlowGate.WaitUntilSettled();

        if (judge == null || judge.isdeath)
            yield break;

        if (PanDingFlow.SkipMopai && PanDingFlow.SkipChuPai)
            ChangePeriod(Period.QiPai);
        else if (PanDingFlow.SkipMopai)
            ChangePeriod(Period.ChuPai);
        else
            ChangePeriod(Period.Mopai);
    }

    public virtual void PandingUpdate() { }
    public virtual void PandingExit() { }
    
    // ---------- 摸牌阶段 ----------
    public virtual void MopaiEnter() 
    {
        int draw = 2;

        // P1 空钩子：P2 接英姿后，这里会变成 3。
        if (playerGeneral.Skills != null)
            draw = playerGeneral.Skills.ModifyDrawCount(draw);

        CardController.Instance.SendPlayerCard(draw);
        if (PanDingFlow.SkipChuPai)
            DelayThen(1f, Period.QiPai);
        else
            DelayThen(1f, Period.ChuPai);

    }
    public virtual void MopaiUpdate() 
    {
        

    }
    public virtual void MopaiExit() 
    {
        
    
    }
    public void MopaiToChuPai()
    {
        ChangePeriod(Period.ChuPai);
    }

    // ---------- 出牌阶段 ----------
    public virtual void ChuPaiEnter() 
    {
        StartCoroutine(ChuPaiRoutine());
    }

    private IEnumerator ChuPaiRoutine()
    {
        ChupaiUI.SetActive(true);

        if (playerGeneral != null && playerGeneral.Skills != null)
            yield return playerGeneral.Skills.OnPlayPhaseStartAsync();

        yield return FlowGate.WaitUntilSettled();

        // 刷新玩家技能按钮（按主动技数量绑定/隐藏）
        PlayerSkillBar.Instance?.Refresh();
    }
    public virtual void ChuPaiUpdate() 
    { 
    
    }
    public virtual void ChuPaiExit() 
    {
        ChupaiUI.SetActive(false);

        // 离开出牌阶段：主动技按钮一律不可点
        PlayerSkillBar.Instance?.SetAllInteractable(false);
    }
    public void chupaitoqipai()
    {
        ChangePeriod(Period.QiPai);
    }

    // ---------- 弃牌阶段 ----------
    public virtual void QiPaiEnter() 
    {
        // 弃牌阶段开始：无论出牌阶段是否发动过技能，主动技按钮都不可点
        PlayerSkillBar.Instance?.SetAllInteractable(false);

        // 内卷：满足条件时跳过整个弃牌阶段。
        if (playerGeneral.Skills != null &&
            playerGeneral.Skills.ShouldSkipDiscardPhase())
        {
            DelayThen(1.2f, Period.End);
            return;
        }

        QipaiUI.SetActive(true);
        //手牌上限赋值
        int handLimit = playerGeneral.HPnow;

        if (playerGeneral.Skills != null)
            handLimit = playerGeneral.Skills.ModifyHandLimit(handLimit);

        // 玷污：目标手牌上限 -X。
        handLimit = Mathf.Max(
            0,
            DirtyMarkState.ApplyHandLimit(playerGeneral, handLimit));

        playerGeneral.cardcntmax = handLimit;

        // 弃牌阶段是一个 scope：
        // 多张弃牌都 Show 到这个 scope，阶段结束统一 EndScope。
        qipaiScopeHandle =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(this)
                : null;
    }
    public virtual void QiPaiUpdate() 
    {
        if (playerGeneral.cardcntmax >= playercardlist.transform.childCount)
        {
            ChangePeriod(Period.End);
        }
    }
    public virtual void QiPaiExit() 
    {
        QipaiUI.SetActive(false);

        if (qipaiScopeHandle != null)
        {
            DisplayFlow.Instance.EndScope(
                qipaiScopeHandle, 1f);

            qipaiScopeHandle = null;
        }
    }
   

    // ---------- 结束阶段 ----------
    public virtual void EndEnter() 
    {
        StartCoroutine(EndRoutine());
    }

    private IEnumerator EndRoutine()
    {
        if (playerGeneral != null && playerGeneral.Skills != null)
            yield return playerGeneral.Skills.OnTurnEndAsync();

        // 其他角色（敌人）的“其他角色回合结束”钩子。
        General enemy = Mainmanager.manager != null
            ? Mainmanager.manager.enemyGeneral
            : null;

        if (enemy != null && enemy.Skills != null)
            yield return enemy.Skills.OnOtherTurnEndAsync(playerGeneral);

        yield return FlowGate.WaitUntilSettled();

        DelayThen(0.5f, Period.HuiHeWai);
    }
    public virtual void EndUpdate() { }
    public virtual void EndExit() 
    { 
    
    }

    // ---------- 回合外 ----------
    public virtual void HuiHeWaiEnter() 
    {
        Mainmanager.manager.enemycontrol.ChangePeriod(Period.ZhunBei);
    
    }
    public virtual void HuiHeWaiUpdate() { }
    public virtual void HuiHeWaiExit() { }

    #endregion

    private Coroutine pendingPeriod;

    private void DelayThen(float seconds, Period next)
    {
        if (pendingPeriod != null)
            StopCoroutine(pendingPeriod);

        pendingPeriod = StartCoroutine(DelayRoutine(seconds, next));
    }

    private IEnumerator DelayRoutine(float seconds, Period next)
    {
        Period from = currentPeriod;

        yield return new WaitForSeconds(seconds);

        pendingPeriod = null;

        // 期间阶段已经被别人改过：这次延迟作废
        if (currentPeriod != from) yield break;

        ChangePeriod(next);
    }

    

  
}
