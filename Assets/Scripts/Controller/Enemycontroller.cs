using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌人回合状态机。
/// 回合流程：准备 → 判定 → 摸牌 → 出牌 → 弃牌 → 结束 → 回合外。
/// 每个阶段拆成 Enter（进入时执行一次）、Update（阶段内每帧执行）、Exit（离开时执行一次）三个钩子。
/// 目前只搭空框架，具体阶段规则后续补充。
/// </summary>
public class Enemycontroller : MonoBehaviour
{
    [Header("状态机")]
    public Period currentPeriod = Period.HuiHeWai;

    public General enemyGeneral;
    public GameObject enemycardlist;

    public General player;

    private DisplayFlow.ScopeHandle pandingScopeHandle;
    private DisplayFlow.ScopeHandle qipaiScopeHandle;


    // Start is called before the first frame update
    void Start()
    {
        // 与 enemybase 的写法一致：启动时手动进入初始阶段
        enemyGeneral = Mainmanager.manager.enemyGeneral;
        enemycardlist = Mainmanager.manager.enemycardlist;

        player = Mainmanager.manager.playerGeneral;
    }

    // Update is called once per frame
    void Update()
    {
        switch (currentPeriod)
        {
            case Period.ZhunBei: ZhunBeiUpdate(); break;
            case Period.Panding: PandingUpdate(); break;
            case Period.Mopai: MopaiUpdate(); break;
            case Period.ChuPai: ChuPaiUpdate(); break;
            case Period.QiPai: QiPaiUpdate(); break;
            case Period.End: EndUpdate(); break;
            case Period.HuiHeWai: HuiHeWaiUpdate(); break;
        }
    }

    #region 状态机

    // ---------- 准备阶段 ----------
    public virtual void ZhunBeiEnter()
    {
        if (enemyGeneral != null)
        {
            enemyGeneral.cnt_sha = 1;
            enemyGeneral.cnt_jiu = 1;
            enemyGeneral.isjiu = false;
        }

        StartCoroutine(ZhunBeiRoutine());
    }

    private IEnumerator ZhunBeiRoutine()
    {
        // 翻面：翻回并跳过整个回合。
        // ChangePeriod 会触发对方准备阶段，因此这里必须直接结束协程。
        if (enemyGeneral != null && enemyGeneral.isfanmian)
        {
            enemyGeneral.isfanmian = false;
            yield return new WaitForSeconds(0.5f);
            ChangePeriod(Period.HuiHeWai);
            yield break;
        }

        // 其他角色（玩家）准备阶段开始。
        if (player != null && player.Skills != null)
            yield return player.Skills
                .OnOtherTurnStartAsync(enemyGeneral);

        if (enemyGeneral == null || enemyGeneral.isdeath)
            yield break;

        if (GameController.Instance != null &&
            GameController.Instance.IsGameOver)
            yield break;

        if (enemyGeneral.Skills != null)
            yield return enemyGeneral.Skills.OnTurnStartAsync();

        if (enemyGeneral == null || enemyGeneral.isdeath)
            yield break;

        yield return FlowGate.WaitUntilSettled();
        ZhunBeiEnd();
    }

    public virtual void ZhunBeiUpdate()
    {
        
    }
    public virtual void ZhunBeiEnd()
    {
        DelayThen(1.5f, Period.Panding);
    }
    public virtual void ZhunBeiExit() { }

    // ---------- 判定阶段 ----------
    public virtual void PandingEnter()
    {
        StartCoroutine(ResolvePandingPhase(enemyGeneral));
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
        if (enemyGeneral.Skills != null)
            draw = enemyGeneral.Skills.ModifyDrawCount(draw);

        CardController.Instance.SendEnemyCard(draw);

        if (PanDingFlow.SkipChuPai)
            DelayThen(1.8f, Period.QiPai);
        else
            DelayThen(1.8f, Period.ChuPai);
    }
    public virtual void MopaiUpdate()
    {


    }
    public virtual void MopaiExit()
    {


    }

    // ---------- 出牌阶段 ----------
    public virtual void ChuPaiEnter()
    {
        StartCoroutine(ChuPaiRoutine());
    }

    public virtual void ChuPaiUpdate() 
    { }

    public virtual void ChuPaiExit() 
    { }
    public void chupaitoqipai()
    {
        ChangePeriod(Period.QiPai);
    }

    /// <summary>
    /// 敌人出牌阶段：
    /// 反复选“当前最想用且 CanUse 通过”的牌，
    /// 用完后等待响应/濒死结算，直到没牌可出。
    /// </summary>
    private IEnumerator ChuPaiRoutine()
    {
        // 技能：自己出牌阶段开始。
        if (enemyGeneral != null && enemyGeneral.Skills != null)
            yield return enemyGeneral.Skills.OnPlayPhaseStartAsync();

        // 技能：其他角色出牌阶段开始（当前只接敌人回合侧）。
        if (player != null && player.Skills != null)
            yield return player.Skills.OnOtherPlayPhaseStart(enemyGeneral);

        // 所有“出牌阶段开始时”技能已经结算完。
        yield return FlowGate.WaitUntilSettled();

        if (enemyGeneral != null &&
            enemyGeneral.Skills != null &&
            enemyGeneral.Skills.ShouldAISkipPlayPhase())
        {
            if (GameController.Instance != null &&
                GameController.Instance.IsGameOver)
                yield break;

            if (currentPeriod == Period.ChuPai)
            {
                Debug.Log("[AI] 技能要求跳过出牌阶段", this);
                chupaitoqipai();
            }

            yield break;
        }

        // AI 主动技；ActivateAI 内部会等待每个技能结算。
        if (enemyGeneral.Skills != null)
            yield return enemyGeneral.Skills.ActivateAI();

        // 技能/钩子可能留下 UI 或请求，出牌前再等一次空闲。
        yield return FlowGate.WaitUntilSettled();

        int guard = 0;

        while (currentPeriod == Period.ChuPai && guard++ < 30)
        {
            if (GameController.Instance != null && GameController.Instance.IsGameOver)
                yield break;

            yield return FlowGate.WaitUntilSettled();

            GameObject card = ChoosePlayCard();
            if (card == null)
                break;

            //防止响应后立即出牌
            yield return new WaitForSeconds(0.8f);

            // 必须在 usecard 之前保存深度：
            // usecard 会启动结算，嵌套使用可能立刻把深度 +1。
            int depthBefore = enemyGeneral.ResolutionDepth;

            if (!enemyGeneral.usecard(card))
                break;

            // 让 usecard 启动的结算协程先跑起来
            yield return new WaitForSeconds(0.45f);

            // 等这次使用牌深度回到 0，再等玩家响应/无懈链/濒死求桃。
            yield return enemyGeneral.WaitForResolution(depthBefore);

            // 伤害钩子（例如徐钰程底线）可能是异步的，必须等技能空闲。
            yield return FlowGate.WaitUntilSettled();
        }

        yield return new WaitForSeconds(0.5f);
        if (currentPeriod == Period.ChuPai &&
            (GameController.Instance == null || !GameController.Instance.IsGameOver))
        {
            Debug.Log("[AI] 出牌结束，进入弃牌", this);
            chupaitoqipai();
        }
    }

    /// <summary>
    /// 从敌人手牌里选一张“可用且分数最高”的牌。
    /// 没有可出的牌返回 null。
    /// </summary>
    private GameObject ChoosePlayCard()
    {
        if (enemyGeneral == null || enemyGeneral.cardlistcontrol == null)
            return null;

        Transform hand = enemyGeneral.cardlistcontrol.transform;
        GameObject best = null;
        int bestScore = 0;

        for (int i = 0; i < hand.childCount; i++)
        {
            GameObject card = hand.GetChild(i).gameObject;
            if (card == null) continue;

            string id = card.name;

            // 条件全部交给 General.CanUse
            if (!enemyGeneral.CanUse(id)) continue;

            int score = PlayScore(id);
            if (score > bestScore)
            {
                best = card;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>AI 出牌优先级：数字越大越想用。</summary>
    private int PlayScore(string id)
    {
        if (id == "TieSuoLianHuan") return 102;
        if (id == "GuoHeChaiQiao") return 100;
        if (id == "WuZhongShengYou") return 99;
        if (id == "ShunShouQianYang") return 98;
        if (id == "BingLiangCunDuan") return 97;
        if (id == "LeBuSiShu") return 96;
        if (equipmanager.instance != null && equipmanager.instance.IsEquip(id))
            return 95;
        if (id == "HuoGong") return 94;
        if (id == "WuGuFengDeng") return 93;
        if (id == "Jiu") return 92;
        if (IsSha(id)) return 90;
        if (id == "JieDaoShaRen") return 88;
        if (id == "JueDou") return 85;
        if (id == "NanManRuQin") return 80;
        if (id == "WanJianQiFa") return 75;
        if (id == "Tao") return 60;
        if (id == "TaoYuanJieYi")
        {
            General player = Mainmanager.manager.playerGeneral;

            if (enemyGeneral.HPnow >= enemyGeneral.HPmax &&
                player != null && player.HPnow >= player.HPmax)
                return 0;

            return 65;
        }


        return 0;
    }

    private static bool IsSha(string id)
    {
        return id == "Sha" || id == "HuoSha" || id == "LeiSha";
    }




    // ---------- 弃牌阶段 ----------
    public virtual void QiPaiEnter()
    {
        // 内卷：满足条件时跳过整个弃牌阶段。
        if (enemyGeneral.Skills != null &&
            enemyGeneral.Skills.ShouldSkipDiscardPhase())
        {
            ChangePeriod(Period.End);
            return;
        }

        int handLimit = enemyGeneral.HPnow;
        if (enemyGeneral.Skills != null)
            handLimit = enemyGeneral.Skills.ModifyHandLimit(handLimit);

        // 玷污：目标手牌上限 -X。
        handLimit = Mathf.Max(
            0,
            DirtyMarkState.ApplyHandLimit(enemyGeneral, handLimit));

        enemyGeneral.cardcntmax = handLimit;

        // 弃牌阶段一个 scope，多张弃牌统一在 QiPaiExit 清空。
        qipaiScopeHandle =
            DisplayFlow.Instance != null
                ? DisplayFlow.Instance.BeginScope(this)
                : null;

        StartCoroutine(DiscardDownToHp(1f, 0.08f));
    }

    public virtual void QiPaiUpdate()
    {
        if (enemyGeneral.cardcntmax >= enemycardlist.transform.childCount)
        {
            ChangePeriod(Period.End);
        }
    }

    public virtual void QiPaiExit() 
    {
        if (qipaiScopeHandle != null)
        {
            DisplayFlow.Instance.EndScope(
                qipaiScopeHandle, 1f);

            qipaiScopeHandle = null;
        }
    }

    /// <summary>
    /// P1 的临时行为：从手牌尾部开始弃，直到手牌数 ≤ HP。
    /// P12 接入 AI 后，可改为“按 AI 选择弃哪张”。
    /// </summary>
    private IEnumerator DiscardDownToHp(float startDelay, float interval)
    {
        yield return new WaitForSeconds(startDelay);

        while (currentPeriod == Period.QiPai &&  enemyGeneral != null &&
             enemycardlist != null &&  enemycardlist.transform.childCount > enemyGeneral.cardcntmax)
        {
            if (GameController.Instance != null && GameController.Instance.IsGameOver)
                yield break;

            GameObject card = ChooseDiscard();
            if (card == null) break;

            // 阶段 scope 已经在 QiPaiEnter 开启。
            enemyGeneral.ShowDiscardCard(card);
            Debug.Log("[AI] 弃置 " + card.name, this);

            yield return new WaitForSeconds(interval);
        }

    }

    /// <summary>选手牌里“保留分最低”的一张弃掉。</summary>
    private GameObject ChooseDiscard()
    {
        return GameAI.ChooseDiscard(enemyGeneral);
    }




    // ---------- 结束阶段 ----------
    public virtual void EndEnter()
    {
        StartCoroutine(EndRoutine());
    }

    private IEnumerator EndRoutine()
    {
        if (enemyGeneral != null && enemyGeneral.Skills != null)
            yield return enemyGeneral.Skills.OnTurnEndAsync();

        // 其他角色（玩家）的“其他角色回合结束”钩子。
        if (player != null && player.Skills != null)
            yield return player.Skills.OnOtherTurnEndAsync(enemyGeneral);

        yield return FlowGate.WaitUntilSettled();

        DelayThen(1f, Period.HuiHeWai);
    }
    public virtual void EndUpdate() { }
    public virtual void EndExit() { }

    // ---------- 回合外 ----------
    public virtual void HuiHeWaiEnter()
    {
        Mainmanager.manager.plcontrol.ChangePeriod(Period.ZhunBei);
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
    }


}
