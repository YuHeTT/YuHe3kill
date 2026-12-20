using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using static UnityEngine.GraphicsBuffer;
using static UnityEngine.UIElements.UxmlAttributeDescription;

public class General : MonoBehaviour
{
    //标记区
    public SkillSignBar skillSigns;

    public bool isfanmian = false;//是否翻面

    public int usexmox_cnt = 1;//用X摸X
    #region 丁宇技能
    public GameObject DY_XiaoChou;
    public GameObject DY_FeiWu;
    public int DY_cnt = 3;
    #endregion
    public string thisname = "WuJiang";//代码技能用名，英文
    public string endname = "刘备";//结算用武将名称，中文
    public bool isman = true;
    public Group group = Group.None;

    /// <summary>选将界面实例化武将预制体的父节点；为空时自动创建。</summary>
    public Transform heroVisualRoot;
    /// <summary>当前体力。外部只读；修改请走 TakeDamage / Heal / ResetHp。</summary>
    public int HPnow { get; private set; }
    public int HPmax = 4;

    /// <summary>当前武将的技能容器。P1 由 Awake 创建，技能列表可为空。</summary>
    public SkillHost Skills { get; private set; }

    private int pendingDamageHooks;

    /// <summary>是否有尚未完成的异步伤害/技能钩子。</summary>
    public bool HasPendingSkillHooks => pendingDamageHooks > 0;

    /// <summary>
    /// 当前弃牌阶段的手牌上限。
    /// 默认等于 HPnow，技能可在弃牌阶段开始时修改。
    /// </summary>
    public int cardcntmax;
    public Text HpText;

    /// <summary>
    /// 非锁定技是否失效。锁定技不受影响。
    /// 由封锁技能直接设置/清除，不参与场景序列化。
    /// </summary>
    [System.NonSerialized]
    public bool nonLockedSkillsDisabled;

    /// <summary>
    /// 是否不能使用/打出手牌。
    /// 只封锁真实手牌，虚拟牌（八卦阵/技能视为使用）不受影响。
    /// </summary>
    [System.NonSerialized]
    public bool handCardsLocked;

    /// <summary>是否正在濒死结算。true 时不再重复进入濒死。</summary>
    public bool isDying = false;
    /// <summary>是否已死亡。只应由 Die() 置真。</summary>
    public bool isdeath = false;

    //判定逻辑
    public Transform pandingList;


    public int attackdis = 1;
    public int outdis = 1;
    public int indis = 1;

    public int cnt_sha = 1;
    public int cnt_jiu = 1;
    public bool isjiu = false;

    public GameObject equiplistcontrol;
    public GameObject cardlistcontrol;
    public Text cardlistcnt;
    public GameObject displayarea;

    public List<GameObject> allcardlist = new List<GameObject>();//全部卡牌列表
    public List<GameObject> cardlist = new List<GameObject>();//手牌列表
    public List<GameObject> equiplist = new List<GameObject>();//装备槽列表
    public HashSet<string> hasEquip = new HashSet<string>();//已装备列表


    private void Awake()
    {
        Skills = GetComponent<SkillHost>();
        if (Skills == null)
            Skills = gameObject.AddComponent<SkillHost>();

        // P1：按 thisname 组合技能；HeroDatabase 里暂时为空。
        Skills.Init(this, thisname);
    }

    /// <summary>
    /// 应用选将结果：重建技能，并替换武将展示预制体。
    /// 必须在对局 OnGameStart 之前调用。
    /// </summary>
    public void ApplyHero(string heroId, GameObject visualPrefab)
    {
        if (string.IsNullOrEmpty(heroId)) return;

        thisname = heroId;

        if (HeroDatabase.TryGet(heroId, out HeroDef def))
        {
            endname = def.EndName;
            isman = def.IsMan;
            group = def.Group;
        }

        if (Skills == null)
            Skills = GetComponent<SkillHost>();

        if (Skills != null)
            Skills.Init(this, heroId);

        ReplaceHeroVisual(visualPrefab);
    }

    private void ReplaceHeroVisual(GameObject prefab)
    {
        if (prefab == null) return;

        if (heroVisualRoot == null)
        {
            heroVisualRoot = transform;
        }

        for (int i = heroVisualRoot.childCount - 1; i >= 0; i--)
            Destroy(heroVisualRoot.GetChild(i).gameObject);

        GameObject visual = Instantiate(prefab, heroVisualRoot, false);
        visual.SetActive(true);

        RectTransform rect = visual.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }

    // Start is called before the first frame update
    void Start()
    {
        UpdateHPUI();
        for (int i = 0; i < equiplistcontrol.transform.childCount; i++)
        {
            equiplist.Add(equiplistcontrol.transform.GetChild(i).gameObject);
            clearchild(equiplist[i]);
        }
        RefreshHasEquip();
        RecalculateEquipStats();
        RefreshHandUI();
    }

    private void Update()
    {
        cardlistcnt.text = cardlistcontrol.transform.childCount.ToString();
    }

    #region 生命与伤害系统

    #region UI重置ResetHP和UpdateHPUI
    /// <summary>开局/重开时初始化 HP。不改变 isdeath。</summary>
    public void ResetHp(int value)
    {
        HPnow = value;
        UpdateHPUI();
        RefreshHandUI();
    }

    public void UpdateHPUI()
    {
        if (HpText == null) return;

        HpText.text = HPnow + "/" + HPmax;

        // 用乘法避免整数除法的临界值偏差
        if (HPnow * 3 > HPmax * 2) HpText.color = Color.green;
        else if (HPnow * 3 > HPmax) HpText.color = Color.yellow;
        else HpText.color = Color.red;
    }
    #endregion

    /// <summary>原始增减。不夹取，允许负数（濒死需要）。</summary>
    private int ChangeHp(int delta)
    {
        if (isdeath || delta == 0) return 0;

        int before = HPnow;
        HPnow += delta;
        ResetHp(HPnow);

        if (HPnow <= 0) EnterDying();//进入濒死

        return HPnow - before;
    }

    public void LoseHPmax(int amount)
    {
        if (amount <= 0 || isdeath) return;
        HPmax -= amount;
        if (HPmax < 1) Die();
        if (HPnow > HPmax)
        { 
            ChangeHp(HPmax - HPnow);
            musicmanager.instance.PlayShotMan("Hit");
        }
        UpdateHPUI();
    }

    /// <summary>受到伤害。返回实际扣除的点数。</summary>
    public int TakeDamage(int amount, General source = null, DamageType damageType = DamageType.Normal, bool issha = false)
    {
        if (amount <= 0 || isdeath) return 0;

        // 来源的加伤/减伤技能先结算。
        // 例如管哥狂躁：来源造成伤害 +1。
        if (source != null && source.Skills != null)
            amount = source.Skills.ModifyDamageDealt(
                this,
                amount,
                damageType);

        if (amount <= 0) return 0;

        // 目标自己的减伤技能。
        // 例如酷头：移去标记，本次伤害 -1。
        if (Skills != null)
            amount = Skills.ModifyDamageTaken(
                source,
                amount,
                damageType);

        if (amount <= 0) return 0;

        // 目标防具修正放在来源技能之后。
        if (HasEquip("BaiYinShiZi") && amount > 1) 
        {
            //青钢剑忽略白银狮子
            if (issha && source != null && source.HasEquip("QingGangJian")) 
            {

            }
            else amount = 1;
        }
        else if (HasEquip("TengJia") && damageType == DamageType.Huo) amount += 1;


        if (musicmanager.instance != null)
        {
            if (source != null) 
            {
                if (amount == 3) musicmanager.instance.PlayShotMan("Hit_3");
                if (amount >= 4) musicmanager.instance.PlayShotMan("Hit_4");
            }

            if (damageType == DamageType.Normal) musicmanager.instance.PlayShotMan("Hit");
            else if (damageType == DamageType.Lei) musicmanager.instance.PlayShotMan("Hit_Lei");
            else musicmanager.instance.PlayShotMan("Hit_Huo");
        }

        int applied = ChangeHp(-amount);

        if (applied < 0 && Skills != null)
        {
            pendingDamageHooks++;

            FlowLease damageLease = FlowGate.Begin(
                FlowKind.Damage,
                this,
                HandInputMode.Disabled,
                blocksInput: false,
                blocksSettlement: true,
                hidesPlayUI: true,
                label: "Damage:" + source?.name);

            StartCoroutine(NotifyDamagedAfterDying(
                source, -applied, damageType, damageLease));
        }

        return applied;
    }

    /// <summary>
    /// 伤害后通知：如果本次伤害进入濒死，先等濒死完整结束。
    /// 已经死亡则不回调 OnDamaged。
    /// </summary>
    private IEnumerator NotifyDamagedAfterDying(
        General source,
        int amount,
        DamageType damageType,
        FlowLease damageLease)
    {
        try
        {
            while (isDying)
                yield return null;

            // 顺序：先结算受伤者自己的 OnDamaged，
            // 再结算伤害来源的 OnDamageDealt。
            if (!isdeath)
                yield return Skills.OnDamaged(source, amount, damageType);

            if (source != null &&
                source != this &&
                !source.isdeath &&
                source.Skills != null)
            {
                yield return source.Skills.OnDamageDealt(
                    this,
                    amount,
                    damageType);
            }
        }
        finally
        {
            pendingDamageHooks--;
            FlowGate.Release(damageLease);
        }
    }

    /// <summary>失去体力。返回实际扣除的点数。</summary>
    public int LoseHP(int amount)
    {
        if (amount <= 0 || isdeath) return 0;

        musicmanager.instance.PlayShotMan("Hit");

        int applied = ChangeHp(-amount);

        return applied;

    }
    /// <summary>回复体力。默认不超过 HPmax。</summary>
    public int Heal(int amount, bool clampToMax = true)
    {
        if (amount <= 0 || isdeath) return 0;

        int before = HPnow;
        int target = HPnow + amount;
        if (clampToMax && target > HPmax) target = HPmax;
        if (target == before) return 0;

        HPnow = target;
        if (musicmanager.instance != null)
            musicmanager.instance.PlayShotMan("Tao");
        ResetHp(HPnow);
        Debug.Log($"[回复] {name}: {before} -> {HPnow}", this);
        return HPnow - before;
    }

    /// <summary>
    /// 进入濒死。由 TakeDamage 在 HP ≤ 0 时调用。
    /// 不直接置 isdeath；由 DyingFlow 询问完再决定生死。
    /// </summary>
    public void EnterDying()
    {
        if (isdeath || isDying) return;

        if (DyingFlow.Instance != null)
        {
            DyingFlow.Instance.Begin(this);
        }
        else
        {
            // 场景没挂 DyingFlow 时的兜底
            Debug.LogWarning("[Dying] 场景缺少 DyingFlow，直接死亡。", this);
            Die();
        }
    }
    /// <summary>置死亡。幂等，只生效一次。</summary>
    public void Die()
    {
        if (isdeath) return;

        isdeath = true;
        isDying = false;
        Debug.Log($"[死亡] {name}", this);

        if (GameController.Instance != null)
            GameController.Instance.NotifyGeneralDied(this);
    }


    #endregion

    #region 弃牌和用牌逻辑

    #region 刷新可点性RefreshHandUI，调用HandCardPresenter.RefreshAll
    /// <summary>
    /// HP/装备/次数变化后，刷新玩家手牌可点性。
    /// 只对玩家生效；敌人手牌不可交互。
    /// </summary>
    private void RefreshHandUI()
    {
        if (Mainmanager.manager == null) return;
        if (this != Mainmanager.manager.playerGeneral) return;
        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();
    }
    #endregion

    #region 弃置牌入口discard
    /// <summary>
    /// 技能单次弃牌。
    ///
    /// 一次技能可以弃多张，所以参数是 List。
    /// 如果当前已有结算 scope（例如杀结算里的雌雄弃牌），
    /// 只把牌登记到当前 scope，不结束它；
    /// 如果当前没有 scope，就自己 Begin/Show/End。
    /// </summary>
    public void discard(List<GameObject> cards)
    {
        if (cards == null || cards.Count == 0 || displayarea == null)
            return;

        if (DisplayFlow.Instance == null)
        {
            Debug.LogError("[General] DisplayFlow 不存在，无法弃牌展示");
            return;
        }

        DisplayFlow.ScopeHandle handle = null;

        if (DisplayFlow.Instance.Depth == 0)
            handle = DisplayFlow.Instance.BeginScope(this);

        for (int i = 0; i < cards.Count; i++)
        {
            GameObject card = cards[i];
            if (card == null) continue;

            ShowDiscardCard(card);
        }

        if (handle != null)
            DisplayFlow.Instance.EndScope(handle, 1.5f);
    }
    #endregion
    #region 手牌判定

    /// <summary>
    /// 这张牌是不是当前角色手牌区里的真实手牌。
    ///
    /// 虚拟牌 card == null，返回 false。
    /// 展示区/装备区/技能临时牌不在手牌区，返回 false。
    /// </summary>
    public bool IsHandCard(GameObject card)
    {
        if (card == null) return false;
        if (cardlistcontrol == null) return false;

        Transform hand = cardlistcontrol.transform;
        Transform cardTransform = card.transform;

        return cardTransform != hand &&
               cardTransform.IsChildOf(hand);
    }

    #endregion
    #region 打出牌入口playcard
    /// <summary>
    /// 响应打出/使用一张牌：只移出手牌，不结算、不扣次数。
    /// 与 usecard 的区别：
    ///   usecard  = 出牌阶段主动使用，检查次数/距离/满血
    ///   playcard = 响应窗口打出，不检查这些
    /// </summary>
    public void playcard(GameObject card, string id = null)
    {
        if (card != null && id == null) id = card.name;
        if (id == null) return;

        // 手牌封锁只拦真实手牌；card == null 的虚拟响应仍可打出。
        if (handCardsLocked && IsHandCard(card))
            return;

        // 打出牌（响应）时。
        if (Skills != null)
            Skills.OnPlayCard(CardMeta.FromCard(card, id, this));

        if (musicmanager.instance != null)
            musicmanager.instance.PlayShot(id, isman);

        if (card == null) return;

        // 响应牌只登记到外层 scope，不启动新的结算。
        ShowDiscardCard(card);
    }
    #endregion
    #region 使用牌管线（统一协程）
    /// <summary>启动一次新的使用牌管线；只为 UI 回调提供 void 入口。</summary>
    public void StartUseCard(CardUseContext context)
    {
        if (context == null) return;
        if (FlowGate.IsSettling) return;
        StartCoroutine(UseCardAsync(context));
    }

    /// <summary>
    /// 统一的使用牌协程。
    /// 顺序：合法性、音效、重铸特判、使用牌钩子、观察者钩子、
    /// 朱雀转换、目标/无懈/牌效、Finish；finally 清理 scope 与 lease。
    /// </summary>
    public IEnumerator UseCardAsync(CardUseContext context)
    {
        if (context == null || context.Source == null) yield break;
        if (context.Source.isdeath) yield break;

        FlowLease lease = FlowGate.Begin(
            FlowKind.CardUse, context.Source,
            HandInputMode.Disabled, true, true, true,
            "UseCard:" + context.Id);

        try
        {
            if (DisplayFlow.Instance != null && context.ScopeHandle == null)
                context.ScopeHandle = DisplayFlow.Instance.BeginScope(context.Source);

            bool isReforge = context.Form == CardUseForm.Reforge ||
                             context.Id == "TieSuoLianHuan";

            if (!isReforge && !CanStartUse(context))
            {
                context.Outcome = CardUseOutcome.Failed;
                yield break;
            }

            // 朱雀羽扇移到音效之前，确定本次最终 ID。
            yield return ResolveZhuQueIdAsync(context);

            // 音效提前到所有使用牌钩子之前；Tao 只在 Heal 播放。
            PlayCardUseSound(context);

            if (isReforge)
            {
                yield return ResolveTieSuoReforgeAsync(context);
                context.Outcome = CardUseOutcome.Resolved;
                yield break;
            }

            // 使用牌先进入展示区，再执行所有使用牌钩子。
            // 装备/延时锦囊仍在各自效果分支处理移牌。
            bool isEquip = CardDefinition.IsEquip(context.Id);
            bool isDelayed = CardDefinition.IsDelayed(context.Id);
            if (!isEquip && !isDelayed) ShowUseCards(context);

            if (Skills != null)
            {
                Skills.OnUseCard(context.Id);
                Skills.OnUseCard(context.Meta);
            }

            General observer = GetOpponent();
            if (observer != null && observer.Skills != null)
                yield return observer.Skills.OnOtherUseCardAsync(this, context);

            yield return ResolveCardUseAsync(context);
        }
        finally
        {
            if (context.Outcome == CardUseOutcome.None)
                context.Outcome = CardUseOutcome.Failed;

            if (context.ScopeHandle != null && DisplayFlow.Instance != null)
            {
                DisplayFlow.Instance.EndScope(context.ScopeHandle, 1.2f);
                context.ScopeHandle = null;
            }

            FlowGate.Release(lease);
        }
    }

    /// <summary>校验本次使用是否可启动；响应牌/转化牌不检查出牌阶段次数。</summary>
    private bool CanStartUse(CardUseContext context)
    {
        if (context == null || context.Source == null) return false;
        if (context.Source.isdeath) return false;
        if (context.Usage == CardUsage.Play) return false;
        if (context.Form == CardUseForm.Normal && IsOwnPlayPhase() &&
            !CanUse(context.Id, context.IgnoreShaCount))
            return false;
        if (handCardsLocked && IsHandCard(context.PhysicalCard)) return false;
        if (displayarea == null)
        {
            Debug.LogError($"[P19] {name} 的 displayarea 未赋值，无法出牌。", this);
            return false;
        }
        return true;
    }

    /// <summary>播放使用牌音效；Tao 的音效由 Heal 负责，避免重复。</summary>
    private void PlayCardUseSound(CardUseContext context)
    {
        if (musicmanager.instance == null) return;
        if (context.Id == "Tao") return;

        string soundId = CardDefinition.IsEquip(context.Id)
            ? "ZhuangBei"
            : context.Id;

        musicmanager.instance.PlayShot(soundId, isman);
    }

    /// <summary>按旧逻辑执行朱雀羽扇的 Sha→HuoSha 转换。</summary>
    private IEnumerator ResolveZhuQueIdAsync(CardUseContext context)
    {
        if (context.Id != "Sha" || !HasEquip("ZhuQueYuShan")) yield break;

        bool useHuoSha = false;
        if (this == Mainmanager.manager.playerGeneral)
        {
            yield return ZhuQueUI.Instance.Ask();
            useHuoSha = ZhuQueUI.Instance.Confirmed;
        }
        else useHuoSha = true;

        if (useHuoSha) context.Id = "HuoSha";
    }

    /// <summary>为目标集合补齐 1v1 的目标，避免每个牌效重复猜测。</summary>
    private void PrepareUseTargets(CardUseContext context)
    {
        if (context.Targets.Count > 0) return;
        if (context.Id == "WuXieKeJi" || context.Id == "Shan") return;
        if (context.Id == "Tao" || context.Id == "Jiu")
        {
            context.Targets.Add(this);
            return;
        }

        if (context.Id == "WuZhongShengYou")
        {
            context.Targets.Add(this);
            return;
        }

        if (context.Id == "TaoYuanJieYi" || context.Id == "WuGuFengDeng")
        {
            context.Targets.Add(this);
            General other = GetOpponent();
            if (other != null) context.Targets.Add(other);
            return;
        }
        if (context.Id == "ShanDian") { context.Targets.Add(this); return; }
        if (CardDefinition.IsEquip(context.Id)) { context.Targets.Add(this); return; }
        General opponent = GetOpponent();
        if (opponent != null) context.Targets.Add(opponent);
    }

    /// <summary>把全部原始牌展示到当前 DisplayFlow scope。</summary>
    private void ShowUseCards(CardUseContext context)
    {
        for (int i = 0; i < context.OriginalCards.Count; i++)
        {
            GameObject card = context.OriginalCards[i].Card;
            if (card != null) ShowDiscardCard(card);
        }
    }

    /// <summary>执行目标钩子、late flag、次数扣除和牌效，最后调用 Finish。</summary>
    private IEnumerator ResolveCardUseAsync(CardUseContext context)
    {
        PrepareUseTargets(context);

        bool isEquip = CardDefinition.IsEquip(context.Id);
        bool isDelayed = CardDefinition.IsDelayed(context.Id);

        // 无目标牌不执行任何目标函数（闪、无懈等）。
        // 有目标牌才逐目标执行来源/目标钩子。
        if (context.Targets.Count > 0)
        {
            for (int i = 0; i < context.Targets.Count; i++)
            {
                General target = context.Targets[i];
                if (target == null || target.isdeath) continue;
                if (Skills != null) yield return Skills.OnCardTargetedAsync(context, target);
                if (target.Skills != null) yield return target.Skills.OnBecomingCardTarget(context.Meta);
            }
        }

        ApplyUseCounters(context);

        if (isDelayed)
        {
            useDelayedCard(context.PhysicalCard);
            context.Outcome = CardUseOutcome.Resolved;
            if (Skills != null)
                yield return Skills.OnCardUseFinishedAsync(context, context.Outcome);
            yield break;
        }

        if (isEquip)
        {
            if (!useequip(context.Id, context.PhysicalCard))
            {
                context.Outcome = CardUseOutcome.Failed;
                if (Skills != null)
                    yield return Skills.OnCardUseFinishedAsync(context, context.Outcome);
                yield break;
            }
            RefreshHandUI();
            context.Outcome = CardUseOutcome.Resolved;
            if (Skills != null)
                yield return Skills.OnCardUseFinishedAsync(context, context.Outcome);
            yield break;
        }

        bool isMulti = CardDefinition.IsMultiTarget(context.Id);
        bool isTrick = CardDefinition.IsTrick(context.Id);
        yield return ResolveCard(context.Id, isTrick, isMulti,
            context.Suit, null, context.Meta);

        if (context.Outcome == CardUseOutcome.None)
            context.Outcome = CardUseOutcome.Resolved;

        if (Skills != null)
            yield return Skills.OnCardUseFinishedAsync(context, context.Outcome);
    }

    /// <summary>扣杀次数、DY 计数等旧有使用计数器。</summary>
    private void ApplyUseCounters(CardUseContext context)
    {
        if (IsSha(context.Id) && IsOwnPlayPhase() &&
            !context.IgnoreShaCount && !context.SkipUseCount &&
            !HasEquip("ZhuGeLianNu"))
            cnt_sha -= 1;

        if (thisname == "DY" && DY_cnt > 0)
        {
            if (usexmox_cnt > 0) usexmox_cnt--;
            else
            {
                usexmox_cnt = 1;
                CardController.Instance.SendPlayerCard(1);
            }
        }
    }

    /// <summary>铁索重铸：不触发出牌钩子，仅展示并摸一张。</summary>
    private IEnumerator ResolveTieSuoReforgeAsync(CardUseContext context)
    {
        ShowUseCards(context);
        DrawCards(1);
        yield return new WaitForSeconds(0.8f);
    }
    #endregion

    #region 使用延时锦囊牌useDelayCard
    private bool useDelayedCard(GameObject card)
    {
        if (card == null) return false;

        string id = card.name;

        General target = id == "ShanDian"
            ? this
            : GetOpponent();

        if (target == null || target.isdeath) return false;
        if (target.pandingList == null) return false;

        // 同名牌不允许
        for (int i = 0; i < target.pandingList.childCount; i++)
        {
            if (target.pandingList.GetChild(i).name == id)
                return false;
        }

        GameObject prefab = CardController.Instance.FindPanDingPrefab(id);
        if (prefab == null)
        {
            Debug.LogError($"[P22] 找不到 PanDing prefab：{id}", this);
            return false;
        }

        GameObject display = Instantiate(prefab, target.pandingList, false);
        display.name = id;

        EquipmentCard link = display.GetComponent<EquipmentCard>();
        if (link == null) link = display.AddComponent<EquipmentCard>();
        link.handCard = card;

        // 实际手牌隐藏，但实例保留给判定区链接
        card.SetActive(false);
        card.transform.SetParent(CardController.Instance.transform, false);

        RefreshHandUI();
        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();

        return true;
    }
    #endregion

    #region 得到对手GetOpponent
    /// <summary>返回对面的 General（1v1）。多人局再换成目标选择。</summary>
    public General GetOpponent()
    {
        if (Mainmanager.manager == null) return null;

        if (this == Mainmanager.manager.playerGeneral) return Mainmanager.manager.enemyGeneral;
        if (this == Mainmanager.manager.enemyGeneral) return Mainmanager.manager.playerGeneral;

        return null;
    }
    #endregion

    #region 出牌阶段可用性判断CanUse
    /// <summary>
    /// 出牌阶段：这张牌当前能不能使用。
    /// 只判断牌面条件；阶段/请求由 CardRules/Presenter 负责。
    /// </summary>
    public bool CanUse(string id, bool ignoreShaCount = false)
    {
        if (isdeath) return false;

        if (IsSha(id))
        {
            General target = GetOpponent();
            if (target == null || target.isdeath) return false;
            if (attackdis + outdis - 1 < target.indis) return false;
            if (!ignoreShaCount && !HasEquip("ZhuGeLianNu") && cnt_sha <= 0)
                return false;
            return true;
        }

        if (id == "LeBuSiShu" || id == "BingLiangCunDuan" || id == "ShanDian")
        {
            General target = id == "ShanDian" ? this : GetOpponent();

            if (target == null || target.isdeath) return false;
            if (target.pandingList == null) return false;

            for (int i = 0; i < target.pandingList.childCount; i++)
            {
                if (target.pandingList.GetChild(i).name == id)
                    return false;
            }

            return true;
        }



        if (id == "Jiu")
            return cnt_jiu > 0;

        if (id == "Tao")
            return HPnow < HPmax;

        if (id == "TaoYuanJieYi")
        {
            return true;
        }

        if (id == "WuZhongShengYou")
        {
            return CardController.Instance != null
                && CardController.Instance.TotalAvailable > 0;

        }

        if (id == "JueDou" || id == "NanManRuQin" || id == "WanJianQiFa")
        {
            General target = GetOpponent();
            return target != null && !target.isdeath;
        }

        if (id == "JieDaoShaRen")
        {
            General target = GetOpponent();
            if (target == null || target.isdeath) return false;

            if (target.GetEquipped(EquipType.Weapon) == null)
                return false;

            // 目标（敌人）的攻击范围是否覆盖使用者（玩家）
            if (target.attackdis + target.outdis - 1 < indis)
                return false;

            return true;
        }

        if (id == "WuGuFengDeng")
            return CardController.Instance != null
                && CardController.Instance.TotalAvailable > 0;

        if (id == "GuoHeChaiQiao" || id == "ShunShouQianYang")
        {
            General target = GetOpponent();
            if (!TargetHasAnyCard(target)) return false;

            // 顺手：outdis >= target.indis
            if (id == "ShunShouQianYang" && outdis < target.indis)
                return false;

            return true;
        }

        if (id == "HuoGong")
        {
            General target = GetOpponent();
            if (target == null || target.isdeath) return false;

            if (target.cardlistcontrol == null ||
                target.cardlistcontrol.transform.childCount == 0)
                return false;

            return true;
        }

        if (id == "TieSuoLianHuan")
        {
            return IsOwnPlayPhase();
        }

        if (equipmanager.instance != null && equipmanager.instance.IsEquip(id))
        {
            EquipType type = equipmanager.instance.GetEquipType(id);
            if (GetEquipSlot(type) == null) return false;
            return equipmanager.instance.GetEquipPrefab(id, type) != null;
        }

        // 闪/无懈：CardRules 已经按响应牌挡掉
        return true;
    }

    /// <summary>
    /// 主动出牌阶段能否使用丈八蛇矛。
    /// 保留旧方法名，外部旧调用不受影响。
    /// </summary>
    public bool CanUseZhangBa()
    {
        return CanUseZhangBaActive();
    }

    /// <summary>
    /// 主动出牌阶段：检查距离、杀次数、手牌数。
    /// </summary>
    public bool CanUseZhangBaActive()
    {
        if (!HasEquip("ZhangBaSheMao")) return false;
        if (!IsOwnPlayPhase()) return false;
        if (cnt_sha <= 0) return false;

        General target = GetOpponent();
        if (target == null || target.isdeath) return false;

        if (attackdis + outdis - 1 < target.indis) return false;

        if (cardlistcontrol == null) return false;
        if (cardlistcontrol.transform.childCount < 2) return false;

        return true;
    }

    /// <summary>
    /// 响应 AskSha 时能否使用丈八。
    ///
    /// 不检查自己的出牌阶段、杀次数、距离。
    /// 只检查：
    /// - 丈八还在装备区；
    /// - 有两张手牌；
    /// - 当前请求是 AskSha，且玩家是目标、未放弃。
    /// </summary>
    public bool CanUseZhangBaResponse()
    {
        if (!HasEquip("ZhangBaSheMao")) return false;

        if (cardlistcontrol == null ||
            cardlistcontrol.transform.childCount < 2)
            return false;

        CardRequestCenter center = CardRequestCenter.Instance;
        CardRequest request = center != null ? center.Current : null;

        if (request == null || request.Kind != RequestKind.AskSha)
            return false;

        General player = Mainmanager.manager != null
            ? Mainmanager.manager.playerGeneral
            : null;

        if (player == null) return false;
        if (!request.IsTarget(player)) return false;
        if (request.HasPassed(player)) return false;

        return true;
    }

    private bool CanUseGuanShiFu()
    {
        if (!HasEquip("GuanShiFu")) return false;

        int cards = 0;

        if (cardlistcontrol != null)
            cards += cardlistcontrol.transform.childCount;

        if (equiplist != null)
        {
            for (int i = 0; i < equiplist.Count; i++)
            {
                Transform slot = equiplist[i].transform;
                if (slot.childCount == 0) continue;

                GameObject display = slot.GetChild(0).gameObject;

                // 贯石斧自己不能作为发动成本。
                if (display.name == "GuanShiFu") continue;

                cards++;
            }
        }

        return cards >= 2;
    }


    #endregion
    #region 弃牌阶段可弃性判断CanDiscard
    /// <summary>弃牌阶段：这张牌能不能弃。P9 暂无条件。</summary>
    public bool CanDiscard(string id)
    {
        return !isdeath;
    }
    #endregion

    #region 是否在自己的出牌/弃牌阶段/判断对方区域是否有牌
    /// <summary>当前是不是“我自己的出牌阶段”，方便Resolve出杀次数判断。</summary>
    public bool IsOwnPlayPhase()
    {
        if (Mainmanager.manager == null) return false;

        if (this == Mainmanager.manager.playerGeneral)
            return Mainmanager.manager.plcontrol.currentPeriod == Period.ChuPai;

        if (this == Mainmanager.manager.enemyGeneral)
            return Mainmanager.manager.enemycontrol.currentPeriod == Period.ChuPai;

        return false;
    }
    /// <summary>当前是不是“我自己的弃牌阶段”，决定什么时候清空展示区。</summary>
    private bool IsOwnDisPhase()
    {
        if (Mainmanager.manager == null) return false;

        if (this == Mainmanager.manager.playerGeneral)
            return Mainmanager.manager.plcontrol.currentPeriod == Period.QiPai;

        if (this == Mainmanager.manager.enemyGeneral)
            return Mainmanager.manager.enemycontrol.currentPeriod == Period.QiPai;

        return false;
    }

    //判断目标区域内是否有牌，方便过拆顺牵
    public static bool TargetHasAnyCard(General target)
    {
        if (target == null || target.isdeath) return false;

        if (target.cardlistcontrol != null &&
            target.cardlistcontrol.transform.childCount > 0)
            return true;

        if (target.equiplist != null)
        {
            for (int i = 0; i < target.equiplist.Count; i++)
            {
                if (target.equiplist[i] != null &&
                    target.equiplist[i].transform.childCount > 0)
                    return true;
            }
        }

        Transform pandingList =  PanDingFlow.Instance != null
        ? PanDingFlow.Instance.GetPandingList(target) : target.pandingList;

        if (pandingList != null && pandingList.childCount > 0)
            return true;


        return false;
    }
    #endregion

    #region 统一结算入口ResolveCard，AskWuXie，Resolve
    /// <summary>
    /// 非装备牌的统一结算入口：
    /// 锦囊先问无懈，再进 Resolve。
    /// </summary>
    private IEnumerator ResolveCard(
        string id,
        bool isTrick,
        bool isMultiTargetTrick,
        HuaSe suit,
        DisplayFlow.ScopeHandle scopeHandle,
        CardMeta meta)
    {
        if (isTrick &&
            !isMultiTargetTrick &&
            id != "WuXieKeJi" &&
            !meta.Unrespondable)
        {
            WuXieResult result = new WuXieResult();
            yield return AskWuXie(null, id, result);

            if (result.Canceled)
            {
                if (meta.Context != null)
                    meta.Context.Outcome = CardUseOutcome.Canceled;

                // 技能：使用的牌被无懈抵消。
                // P1 空钩子；旧 DY/DY2 分支继续保留。
                if (Skills != null)
                    yield return Skills.OnCardCanceled(id);

                //小丑丁宇技能
                if (this.thisname == "DY" && DY_cnt > 0)
                {
                    DY_XiaoChou.SetActive(true);
                    Invoke("DY_jiesuan", 1.2f);
                    LoseHP(1);
                    yield return FlowGate.WaitForEffects();
                }
          
                if (scopeHandle != null)
                {
                    DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);
                    scopeHandle = null;
                }
                yield break;
            }
        }

        // P29：Resolve 已经是协程，直接等待整次结算结束。
        yield return Resolve(id, suit, meta);

        if (scopeHandle != null)
        {
            DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);
            scopeHandle = null;
        }
    }

    public void DY_jiesuan()
    {
        DY_cnt -= 1;
        DY_XiaoChou.SetActive(false);
        if (DY_cnt == 0)
        {
            DY_FeiWu.SetActive(true);
            Invoke("DY_end", 1.5f);
        }
    }
    public void DY_end()
    {
        DY_FeiWu.SetActive(false);
    }

    private IEnumerator AskWuXie( General target, string cause, WuXieResult result)
    {
        if (WuXieFlow.Instance == null) yield break;
        yield return WuXieFlow.Instance.Ask(this, cause, result, target);
    }



    /// <summary>真正执行牌的效果。</summary>
    /// <summary>
    /// 具体牌效结算。
    ///
    /// P29：从 void + StartCoroutine 改为 IEnumerator。
    /// ResolveCard 直接 yield return，scope 要等这里全部结束才关闭。
    /// </summary>
    public IEnumerator Resolve(string id, HuaSe suit)
    {
        return Resolve(
            id,
            suit,
            new CardMeta(id, suit, 0, this, null));
    }

    public IEnumerator Resolve(string id, HuaSe suit, CardMeta meta)
    {
        if (IsSha(id))
        {
            //扣次数在usecard里面调用
            RefreshHandUI();   // 其他杀要立刻变灰

            General target = GetOpponent();
            if (target == null) yield break;

            yield return ResolveSha(target, id, suit, meta);
            yield break;
        }

        if (id == "Jiu")
        {
            // 濒死时酒回复 1 点体力；平时酒设置本回合下一张杀的加伤。
            if (meta.Context != null && meta.Context.IsDyingResponse)
            {
                General who = meta.Context.Beneficiary ?? this;
                if (who != null && !who.isdeath) who.Heal(1);
                yield break;
            }


            cnt_jiu -= 1;
            isjiu = true;
            RefreshHandUI();
            yield break;
        }

        if (id == "Tao")
        {

            General who = meta.Context != null
                ? meta.Context.Beneficiary ?? this
                : this;
            if (who != null && !who.isdeath) who.Heal(1);
            yield break;
        }

        if (id == "TaoYuanJieYi")
        {
            yield return ResolveTaoYuan(meta);
            yield break;
        }

        if (id == "WuZhongShengYou")
        {

            DrawCards(2);
            yield break;
        }

        if (id == "JueDou")
        {
            yield return ResolveJueDou(meta);
            yield break;
        }

        if (id == "NanManRuQin")
        {
            yield return ResolveNanMan(meta);
            yield break;
        }

        if (id == "WanJianQiFa")
        {
            yield return ResolveWanJian(meta);
            yield break;
        }

        if (id == "JieDaoShaRen")
        {
            yield return ResolveJieDao(meta);
            yield break;
        }

        if (id == "WuGuFengDeng")
        {
            yield return ResolveWuGu(meta);
            yield break;
        }

        if (id == "HuoGong")
        {
            yield return ResolveHuoGong(meta);
            yield break;
        }

        if (id == "GuoHeChaiQiao" ||
            id == "ShunShouQianYang")
        {
            yield return ResolveChouPai(id, meta);
            yield break;
        }

        // 装备在 usecard 里已经处理
        yield break;
    }
    #endregion

    #region 无中生有DrawCards
    /// <summary>按自己/敌人发牌。无中生有使用。</summary>
    public void DrawCards(int cnt)
    {
        if (cnt <= 0 || CardController.Instance == null) return;
        if (Mainmanager.manager == null) return;

        if (this == Mainmanager.manager.playerGeneral)
            CardController.Instance.SendPlayerCard(cnt);
        else
            CardController.Instance.SendEnemyCard(cnt);
    }
    #endregion
    #region 杀
    /// <summary>
    /// 杀的实际结算
    /// </summary>
    private IEnumerator ResolveSha(
        General target,
        string causeCardId,
        HuaSe suit,
        CardMeta meta)
    {
        DamageType damageType = causeCardId == "HuoSha" ? DamageType.Huo : causeCardId == "LeiSha" ? DamageType.Lei : DamageType.Normal;

        int damage = 1 + meta.DamageBonus;
        if (isjiu)
        {
            isjiu = false;
            damage += 1;
        }

        if (target == null) yield break;

        //空城特判
        if (target.Skills.Find("KongCheng") != null)
        {
            if (target.cardlistcontrol.transform.childCount == 0)
            {
                SkillTextUI.ShowText(
                    SkillTextUI.AnchorOf(target),
                    "\"" + target.endname + "\"发动技能：空城",
                    Color.white,
                    0.8f);

                yield return new WaitForSeconds(0.8f);
                yield break;
            }

        }


        //雌雄双剑
        if (HasEquip("CiXiongShuangJian") &&
            target.isman != isman)
        {
            yield return ResolveCiXiong(target);
        }

        if (!HasEquip("QingGangJian"))
        {
            // 仁王盾：黑色杀无效
            if (target.HasEquip("RenWangDun") && (suit == HuaSe.HeiTao || suit == HuaSe.MeiHua))
            {
                yield break;
            }

            // 藤甲：普通杀无效
            if (target.HasEquip("TengJia") &&
                causeCardId == "Sha")
            {
                yield break;
            }
        }

        #region 八卦阵与出闪询问
        //不可响应：不询问八卦/闪，但保留后面的伤害修正。
        CardRequest request = null;
        bool baGuaDodged = false;

        if (!meta.Unrespondable)
        {
            if (target.HasEquip("BaGuaZhen") && !HasEquip("QingGangJian")) 
            {
                yield return new WaitForSeconds(0.3f);
                if (target == Mainmanager.manager.playerGeneral)
                {
                    // 玩家：弹 UI，确认后判定
                    yield return BaGuaZhenUI.Instance.AskAndJudge(GetOpponent());
                }
                else
                {
                    // 敌人：不弹 UI，直接判定
                    yield return BaGuaZhenUI.Instance.Judge(GetOpponent());
                }

                baGuaDodged = BaGuaZhenUI.Instance.Dodged;
                if (baGuaDodged)
                {
                    // 被杀出闪 = 使用，所以走 usecard 虚拟牌。
                    // 八卦阵的虚拟闪只需要音效/提示，不进入 UseCardCore。
                    if (target != null)
                    {
                        CardUseContext shanContext =
                            CardUseContext.FromVirtual(
                                target, "Shan", CardUsage.Use);
                        shanContext.Form = CardUseForm.Response;
                        shanContext.IsNested = true;
                        yield return target.UseCardAsync(shanContext);
                    }
                }
            }
            
            request = new CardRequest(RequestKind.AskShan)
            {
                // 被杀出闪 = 使用
                Usage = CardUsage.Use,
                Source = this,
                Target = target,
                Beneficiary = target,
                CauseCardId = causeCardId,   // Sha / HuoSha / LeiSha
                Timeout = 15f
            };
            //八卦阵未生效再询问出闪
            if(!baGuaDodged)
            {
                // 等玩家/AI 响应；内部会隐藏出牌 UI、显示 ResponseUI
                yield return ResponseFlow.Instance.Ask(request);

                // 响应期间对局可能已经结束
                if (GameController.Instance != null && GameController.Instance.IsGameOver)
                    yield break;

                // 目标可能已经被其他效果打死
                if (target == null || target.isdeath)
                    yield break;
            }
        }
        #endregion

        if ((request != null &&
             request.Result != null &&
             request.Result.Played) || baGuaDodged)
        {
            if (HasEquip("GuanShiFu") && CanUseGuanShiFu())
            {
                bool success = false;

                if (this == Mainmanager.manager.playerGeneral)
                {
                    yield return GuanShiFuUI.Instance.Ask(
                        this, target, result => success = result);
                }
                else
                {
                    success = TryGuanShiFuAI(target);
                }

                if (success)
                    yield return DealShaDamage(target, damage, damageType);
            }
            // 技能：使用的杀被闪抵消。
            // P1 空钩子；旧 DY/DY2 分支继续保留。
            if (Skills != null)
                yield return Skills.OnCardDodged(causeCardId, target);

            //DY技能
            if (this.thisname == "DY" && DY_cnt > 0)
            {
                DY_XiaoChou.SetActive(true);
                Invoke("DY_jiesuan", 1.2f);
                LoseHP(1);
                yield return FlowGate.WaitForEffects();
            }

            if (HasEquip("QingLongYanYueDao"))
                yield return AskQingLong(target);

            yield break;   // 闪成功，不造成伤害
        }

        if (HasEquip("GuDingDao") && target.cardlistcontrol != null &&
              target.cardlistcontrol.transform.childCount == 0)
        {
            damage += 1;
        }

        if (HasEquip("QingGangJian") && target.HasEquip("TengJia") && causeCardId == "HuoSha") 
        {
            damage -= 1;
        }
        // 没闪 / 放弃 / 超时
        yield return DealShaDamage(target, damage, damageType);

    }


    private static bool IsSha(string id)
    {
        return id == "Sha" || id == "HuoSha" || id == "LeiSha";
    }

    //使用杀造成伤害执行效果分支
    private IEnumerator DealShaDamage(General target, int damage, DamageType damageType)
    {
        if (HasEquip("HanBingJian") && (TargetHasAnyHandOrEquip(target)))
        {
            bool useHanBing = false;

            if (this == Mainmanager.manager.playerGeneral)
            {
                yield return HanBingJianUI.Instance.Ask();
                useHanBing = HanBingJianUI.Instance.Confirmed;
            }
            else
            {
                useHanBing = false;
            }

            if (useHanBing)
            {
                yield return ResolveHanBing(target);
                yield break;   // 不造成伤害
            }
        }

        //issha传true，表示是杀的伤害，触发技能时可以区分
        int applied = target.TakeDamage(damage, this, damageType, true);

        // 等濒死/请求结束，避免外层 scope 先关闭。
        yield return FlowGate.WaitForEffects();

        if (applied != 0 &&
            HasEquip("QiLinGong") &&
            (target.GetEquipped(EquipType.JiaMa) != null ||
             target.GetEquipped(EquipType.JianMa) != null))
        {
            yield return ResolveQiLin(target);
        }
    }



    #endregion
    #region 决斗
    /// <summary>
    /// 决斗：目标先出杀，双方轮流；先不出者受 1 伤。
    /// </summary>
    private IEnumerator ResolveJueDou(CardMeta meta)
    {
        General source = this;
        General target = GetOpponent();
        if (target == null || target.isdeath) yield break;

        //空城特判
        if (target.Skills.Find("KongCheng") != null)
        {
            if (target.cardlistcontrol.transform.childCount == 0)
            {
                SkillTextUI.ShowText(
                    SkillTextUI.AnchorOf(target),
                    "\"" + target.endname + "\"发动技能：空城",
                    Color.white,
                    0.8f);

                yield return new WaitForSeconds(0.8f);
                yield break;
            }

        }


        // 不可响应决斗：不进入轮流出杀，目标直接受 1 点伤害。
        if (meta.Unrespondable)
        {
            target.TakeDamage(1 + meta.DamageBonus, source);
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        if (ResponseFlow.Instance == null || CardRequestCenter.Instance == null)
        {
            target.TakeDamage(1 + meta.DamageBonus, source);
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        General current = target;   // 目标先出杀
        General other = source;

        for (int round = 0; round < 20; round++)
        {
            if (GameController.Instance != null && GameController.Instance.IsGameOver)
                yield break;

            if (current == null || current.isdeath) yield break;
            if (other == null || other.isdeath) yield break;

            CardRequest request = new CardRequest(RequestKind.AskSha)
            {
                Usage = CardUsage.Play,
                Source = other,
                Target = current,
                Beneficiary = current,
                CauseCardId = "JueDou",
                Timeout = 15f
            };


            yield return ResponseFlow.Instance.Ask(request);

            if (GameController.Instance != null && GameController.Instance.IsGameOver)
                yield break;

            if (request.Result != null && request.Result.Played)
            {
                // 换对方出杀
                General temp = current;
                current = other;
                other = temp;
                continue;
            }

            // 不出杀 / 取消 / 超时
            current.TakeDamage(1 + meta.DamageBonus, other);
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        // 防御：20 轮还没结束
        if (current != null && !current.isdeath && other != null && !other.isdeath)
        {
            current.TakeDamage(1 + meta.DamageBonus, other);
            yield return FlowGate.WaitForEffects();
        }
    }
    #endregion
    #region 南蛮入侵
    /// <summary>南蛮入侵：目标打出一张杀，否则受 1 伤。</summary>
    private IEnumerator ResolveNanMan(CardMeta meta)
    {
        General target = GetOpponent();
        if (target == null || target.isdeath) yield break;


        //藤甲
        if (target.HasEquip("TengJia"))
            yield break;


        // 不可响应南蛮：不询问杀，直接受 1 点伤害。
        if (meta.Unrespondable)
        {
            target.TakeDamage(1 + meta.DamageBonus, this);
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        if (ResponseFlow.Instance == null || CardRequestCenter.Instance == null)
        {
            target.TakeDamage(1 + meta.DamageBonus, this);
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        CardRequest request = new CardRequest(RequestKind.AskSha)
        {
            Usage = CardUsage.Play,
            Source = this,
            Target = target,
            Beneficiary = target,
            CauseCardId = "NanManRuQin",
            Timeout = 15f
        };


        yield return ResponseFlow.Instance.Ask(request);

        if (GameController.Instance != null && GameController.Instance.IsGameOver)
            yield break;
        if (target == null || target.isdeath) yield break;

        if (request.Result != null && request.Result.Played)
            yield break;   // 打出杀，免伤

        target.TakeDamage(1 + meta.DamageBonus, this);
        yield return FlowGate.WaitForEffects();
    }
    #endregion
    #region 万箭齐发
    /// <summary>万箭齐发：目标使用一张闪，否则受 1 伤。</summary>
    private IEnumerator ResolveWanJian(CardMeta meta)
    {
        General target = GetOpponent();
        if (target == null || target.isdeath) yield break;


        //藤甲
        if (target.HasEquip("TengJia"))
            yield break;


        // 不可响应万箭：不询问八卦/闪，直接受 1 点伤害。
        if (meta.Unrespondable)
        {
            target.TakeDamage(1 + meta.DamageBonus, this);
            yield return FlowGate.WaitForEffects();
            yield break;
        }

        #region 八卦阵
        bool baGuaDodged = false;
        if (target.HasEquip("BaGuaZhen"))
        {
            if (target == Mainmanager.manager.playerGeneral)
            {
                yield return BaGuaZhenUI.Instance.AskAndJudge(GetOpponent());
            }
            else
            {
                yield return BaGuaZhenUI.Instance.Judge(GetOpponent());
            }

            baGuaDodged = BaGuaZhenUI.Instance.Dodged;
        }
        if (baGuaDodged)
        {
            target.playcard(null, "Shan");
            yield break;
        }
        #endregion

        CardRequest request = new CardRequest(RequestKind.AskShan)
        {
            Usage = CardUsage.Play,
            Source = this,
            Target = target,
            Beneficiary = target,
            CauseCardId = "WanJianQiFa",
            Timeout = 15f
        };


        yield return ResponseFlow.Instance.Ask(request);

        if (GameController.Instance != null && GameController.Instance.IsGameOver)
            yield break;
        if (target == null || target.isdeath) yield break;

        if (request.Result != null && request.Result.Played)
            yield break;   // 使用闪，免伤

        target.TakeDamage(1 + meta.DamageBonus, this);
        yield return FlowGate.WaitForEffects();
    }
    #endregion
    #region 桃园结义
    private IEnumerator ResolveTaoYuan(CardMeta meta)
    {
        General self = this;
        General opponent = GetOpponent();

        if (self != null && !self.isdeath && self.HPnow < self.HPmax)
        {
            WuXieResult result = new WuXieResult();
            if (!meta.Unrespondable)
                yield return AskWuXie(self, "TaoYuanJieYi", result);

            if (result.Canceled)
            {
                if (Skills != null)
                    yield return Skills.OnCardCanceled("TaoYuanJieYi");
            }
            else
            {
                self.Heal(1);
            }
        }

        if (opponent != null && !opponent.isdeath && opponent.HPnow < opponent.HPmax)
        {
            WuXieResult result = new WuXieResult();
            if (!meta.Unrespondable)
                yield return AskWuXie(opponent, "TaoYuanJieYi", result);

            if (result.Canceled)
            {
                if (Skills != null)
                    yield return Skills.OnCardCanceled("TaoYuanJieYi");
            }
            else
            {
                opponent.Heal(1);
            }
        }
    }
    #endregion
    #region 借刀杀人
    private IEnumerator ResolveJieDao(CardMeta meta)
    {
        General target = GetOpponent();
        if (target == null || target.isdeath) yield break;


        if (target.GetEquipped(EquipType.Weapon) == null) yield break;

        // 不可响应借刀：跳过目标出杀请求，直接交武器。
        if (meta.Unrespondable)
        {
            target.GiveWeaponTo(this);
            yield break;
        }

        if (ResponseFlow.Instance == null || CardRequestCenter.Instance == null)
        {
            target.GiveWeaponTo(this);
            yield break;
        }

        CardRequest request = new CardRequest(RequestKind.AskSha)
        {
            Usage = CardUsage.Use,
            Source = this,
            Target = target,
            Beneficiary = this,
            CauseCardId = "JieDaoShaRen",
            Timeout = 15f
        };

        // Ask 返回时内层杀 UseCard 已由 ResponseFlow 等待完成。
        yield return ResponseFlow.Instance.Ask(request);

        if (GameController.Instance != null && GameController.Instance.IsGameOver)
            yield break;

        if (target == null || target.isdeath)
            yield break;

        if (request.Result != null && request.Result.Played)
            yield break;

        // 没使用杀/取消/超时：交武器
        target.GiveWeaponTo(this);
    }
    #endregion
    #region 五谷丰登执行
    private IEnumerator ResolveWuGu(CardMeta meta)
    {
        if (WuGuUI.Instance == null) yield break;

        General self = this;
        General opponent = GetOpponent();

        // 五谷使用独立 UI，但同样接入全局 busy。
        FlowLease wuguHandle =
            FlowGate.Begin(FlowKind.UI, WuGuUI.Instance, HandInputMode.Normal);

        ResponseFlow.SyncUI();

        List<GameObject> cards =
            CardController.Instance.RevealTopCards(2, WuGuUI.Instance.CardList);

        // 1) 先显示 CardList/title
        WuGuUI.Instance.ShowCards(cards);

        if (cards.Count == 0)
        {
            FlowGate.Release(wuguHandle);
            ResponseFlow.SyncUI();
            yield break;
        }

        yield return WuGuPick(self, cards, meta.Unrespondable);

        if (opponent != null && !opponent.isdeath && cards.Count > 0)
            yield return WuGuPick(opponent, cards, meta.Unrespondable);

        //选完停留1.2秒
        yield return new WaitForSeconds(1.2f);

        WuGuUI.Instance.Hide();

        for (int i = 0; i < cards.Count; i++)
            ShowDiscardCard(cards[i]);

        FlowGate.Release(wuguHandle);
        ResponseFlow.SyncUI();
    }


    private IEnumerator WuGuPick(
        General who,
        List<GameObject> cards,
        bool unrespondable = false)
    {
        if (who == null || who.isdeath || cards.Count == 0) yield break;

        GameObject chosen = null;


        if (who == Mainmanager.manager.playerGeneral)
        {
            WuXieResult wuxie = new WuXieResult();
            if (!unrespondable)
                yield return AskWuXie(who, "WuGuFengDeng", wuxie);

            if (wuxie.Canceled)
            {
                if (Skills != null)
                    yield return Skills.OnCardCanceled("WuGuFengDeng");
                WuGuUI.Instance.EndSelect();
                yield break;
            }

            // 3) 无懈结束，才激活 Confirm/Timer/Text
            WuGuUI.Instance.BeginSelect("请选择一张牌");
            yield return new WaitUntil(() => WuGuUI.Instance.Confirmed);

            chosen = WuGuUI.Instance.SelectedCard;
            WuGuUI.Instance.EndSelect();   // 只隐藏 Confirm/Timer/Text

        }
        else
        {
            WuXieResult wuxie = new WuXieResult();
            if (!unrespondable)
                yield return AskWuXie(who, "WuGuFengDeng", wuxie);

            if (wuxie.Canceled)
            {
                if (Skills != null)
                    yield return Skills.OnCardCanceled("WuGuFengDeng");
                yield break;
            }

            // AI 默认第一张
            chosen = cards[0];
        }

        if (chosen == null) yield break;

        cards.Remove(chosen);
        who.ReceiveCard(chosen);
    }
    #endregion
    #region 过河拆桥/顺手牵羊
    //执行抽牌
    private IEnumerator ResolveChouPai(string id, CardMeta meta)
    {
        if (ChouPaiUI.Instance == null) yield break;

        General target = GetOpponent();
        if (!TargetHasAnyCard(target)) yield break;


        ChouPaiPick pick = null;

        if (this == Mainmanager.manager.playerGeneral)
        {
            ChouPaiUI.Instance.Show(target, new ChouPaiRequest
            {
                Title = id == "ShunShouQianYang"
                    ? "顺手牵羊"
                    : "过河拆桥",

                AllowHand = true,
                AllowEquip = true,
                AllowJudgment = true,

                MinCount = 1,
                MaxCount = 1
            });

            yield return new WaitUntil(
                () => ChouPaiUI.Instance.Confirmed);

            if (ChouPaiUI.Instance.Choices.Count > 0)
                pick = ChouPaiUI.Instance.Choices[0];

            ChouPaiUI.Instance.Hide();
        }
        else
        {
            pick = ChooseAIChouPai(target);
        }

        if (pick != null)
            yield return ApplyChouPai(id, target, pick);

        ResponseFlow.SyncUI();
    }

    //装备的槽显示件必须从 target 移除，不是从使用者；过河 → MoveToDiscard；顺手 → ReceiveCard；目标玩家时刷新手牌。
    public IEnumerator ApplyChouPai( string id, General target, ChouPaiPick pick)
    {
        if (pick == null) yield break;

        GameObject card = TakeSourceCard(target, pick);
        if (card == null) yield break;

        if (id == "GuoHeChaiQiao")
        {
            // 放到展示区
            ShowDiscardCard(card);

            // 目标手牌/装备变化先刷新
            if (target == Mainmanager.manager.playerGeneral)
            {
                target.RefreshHandUI();
                if (HandCardPresenter.Instance != null)
                    HandCardPresenter.Instance.RefreshAll();
            }

        }
        else if (id == "ShunShouQianYang")
        {
            ReceiveCard(card);

            if (target == Mainmanager.manager.playerGeneral)
            {
                target.RefreshHandUI();
                if (HandCardPresenter.Instance != null)
                    HandCardPresenter.Instance.RefreshAll();
            }
        }
    }

    private GameObject TakeSourceCard(General target, ChouPaiPick pick)
    {
        if (pick.Area == ChouPaiArea.Hand)
            return pick.SourceCard;

        if (pick.Area == ChouPaiArea.Equip)
            return target.RemoveEquipmentCard(pick.SourceDisplay);

        if (pick.Area == ChouPaiArea.Judgment)
            return target.RemovePanDingCard(pick.SourceDisplay);


        return null;
    }

    //销毁装备槽显示件；返回隐藏手牌 prefab；更新 hasEquip 和距离；不负责弃置/获得，交给 ApplyChouPai。
    public GameObject RemoveEquipmentCard(GameObject display)
    {
        if (display == null) return null;

        EquipmentCard link = display.GetComponent<EquipmentCard>();
        GameObject handCard = link != null ? link.handCard : null;

        GameObject slot = display.transform.parent != null
            ? display.transform.parent.gameObject
            : null;

        OnUnequip(display);
        if (slot != null) clearchild(slot);

        RefreshHasEquip();
        RecalculateEquipStats();

        return handCard;
    }

    //销毁判定区预制件
    public GameObject RemovePanDingCard(GameObject display)
    {
        if (display == null) return null;

        EquipmentCard link = display.GetComponent<EquipmentCard>();
        GameObject handCard = link != null ? link.handCard : null;

        Destroy(display);
        return handCard;
    }


    public ChouPaiPick ChooseAIChouPai(General target)
    {
        // 装备优先
        for (int i = 0; i < target.equiplist.Count; i++)
        {
            Transform slot = target.equiplist[i].transform;
            if (slot.childCount == 0) continue;

            GameObject display = slot.GetChild(0).gameObject;
            EquipmentCard link = display.GetComponent<EquipmentCard>();
            if (link == null || link.handCard == null) continue;

            return new ChouPaiPick
            {
                Area = ChouPaiArea.Equip,
                SourceCard = link.handCard,
                SourceDisplay = display
            };
        }

        // 手牌
        if (target.cardlistcontrol != null &&
            target.cardlistcontrol.transform.childCount > 0)
        {
            return new ChouPaiPick
            {
                Area = ChouPaiArea.Hand,
                SourceCard = target.cardlistcontrol.transform.GetChild(0).gameObject,
                SourceDisplay = null
            };
        }

        return null;
    }
    #endregion
    #region 火攻
    private IEnumerator ResolveHuoGong(CardMeta meta)
    {
        General target = GetOpponent();
        if (target == null || target.isdeath)
            yield break;


        HuoGongUI ui = HuoGongUI.Instance;
        if (ui == null)
            yield break;

        // 1. 被火攻者展示一张手牌
        ui.ShowDisplay(target);

        if (target == Mainmanager.manager.playerGeneral)
        {
            yield return new WaitUntil(
                () => ui.DisplayConfirmed);
        }
        else
        {
            ui.AutoSelectFirstDisplay();
            yield return new WaitUntil(
                () => ui.DisplayConfirmed);
        }

        GameObject shown = ui.DisplayedCard;

        yield return new WaitForSeconds(1f);

        if (shown == null)
        {
            ui.Hide();
            yield break;
        }

        CardButton shownButton = shown.GetComponent<CardButton>();
        HuaSe suit = shownButton != null
            ? shownButton.huase
            : HuaSe.None;

        // 2. 火攻者选择同花色手牌
        ui.ShowSelect(this, suit);

        if (this == Mainmanager.manager.playerGeneral)
        {
            yield return new WaitUntil(
                () => ui.Confirmed || ui.Canceled);
        }
        else
        {
            bool auto = ui.AutoSelectFirstDiscard();
            if (!auto)
                ui.Cancel();
        }

        // 3. 弃置 + 伤害
        if (ui.Confirmed && ui.DiscardCard != null)
        {
            // 实际弃置牌先进公共展示区，由 scope 统一送弃牌堆。
            ShowDiscardCard(ui.DiscardCard);

            // 弃置牌先在 Discard 槽停留 0.8 秒。
            yield return new WaitForSeconds(0.8f);

            target.TakeDamage(
                1 + meta.DamageBonus, this, DamageType.Huo);
        }

        ui.Hide();
        yield return FlowGate.WaitForEffects();
    }
    #endregion
    #region 铁索重铸
    private IEnumerator ResolveTieSuoReforge(
        GameObject card,
        DisplayFlow.ScopeHandle handle)
    {
        ShowDiscardCard(card);

        DrawCards(1);

        yield return new WaitForSeconds(0.8f);

        if (handle != null)
            DisplayFlow.Instance.EndScope(handle, 1.2f);
    }
    #endregion

    #region 丈八蛇矛技能
    public void UseZhangBa(GameObject first, GameObject second)
    {
        if (first == null || second == null) return;
        if (!CanUseZhangBa()) return;

        General target = GetOpponent();
        if (target == null || target.isdeath) return;

        StartCoroutine(UseZhangBaRoutine(target, first, second));
    }

    private IEnumerator UseZhangBaRoutine(
        General target,
        GameObject first,
        GameObject second)
    {
        RefreshHandUI();

        CardUseContext context = CardUseContext.FromCards(
            this,
            new List<GameObject> { first, second },
            "Sha",
            CardUseForm.Transformed,
            CardUsage.Use);

        context.Targets.Add(target);

        yield return UseCardAsync(context);
    }
    #endregion
    #region 青龙偃月刀询问
    private IEnumerator AskQingLong(General target)
    {
        CardRequest request = new CardRequest(RequestKind.AskSha)
        {
            Usage = CardUsage.Use,
            Source = this,
            Target = this,
            Beneficiary = target,
            CauseCardId = "QingLongYanYueDao",
            Timeout = 15f
        };

        yield return ResponseFlow.Instance.Ask(request);

        // ResponseFlow 已等待本次追加杀完成；取消没有惩罚。
    }
    #endregion
    #region AI贯石斧决策
    private bool TryGuanShiFuAI(General target)
    {
        if (!HasEquip("GuanShiFu")) return false;

        List<GameObject> cards = new List<GameObject>();
        List<GameObject> displays = new List<GameObject>();

        // 手牌第一张
        if (cardlistcontrol.transform.childCount > 0)
        {
            cards.Add(cardlistcontrol.transform.GetChild(0).gameObject);
            displays.Add(null);
        }

        // 装备槽
        for (int i = 0; i < equiplist.Count && cards.Count < 2; i++)
        {
            Transform slot = equiplist[i].transform;
            if (slot.childCount == 0) continue;

            GameObject display = slot.GetChild(0).gameObject;

            // 贯石斧自己不能作为成本。
            if (display.name == "GuanShiFu") continue;

            EquipmentCard link = display.GetComponent<EquipmentCard>();
            if (link == null || link.handCard == null) continue;

            cards.Add(link.handCard);
            displays.Add(display);
        }

        if (cards.Count < 2) return false;

        for (int i = 0; i < 2; i++)
        {
            if (displays[i] != null)
                RemoveEquipmentCard(displays[i]);

            ShowDiscardCard(cards[i]);
        }

        return true;
    }
    #endregion
    #region 麒麟弓及AI决策
    private IEnumerator ResolveQiLin(General target)
    {
        if (target == null || target.isdeath) yield break;

        if (this == Mainmanager.manager.playerGeneral)
        {
            ChouPaiUI ui = ChouPaiUI.Instance;
            if (ui == null) yield break;

            ui.Show(target, new ChouPaiRequest
            {
                Title = "麒麟弓：弃置一张坐骑牌",

                AllowHand = false,
                AllowEquip = true,
                AllowJudgment = false,

                MinCount = 1,
                MaxCount = 1,

                AllowedEquipTypes = new[]
                {
                    EquipType.JiaMa,
                    EquipType.JianMa
                }
            });

            yield return new WaitUntil(() => ui.Confirmed);

            if (ui.Choices.Count > 0)
            {
                GameObject card = TakeSourceCard(
                    target, ui.Choices[0]);

                ShowDiscardCard(card);
            }

            ui.Hide();
        }
        else
        {
            ResolveQiLinAI(target);
        }
    }

    private void ResolveQiLinAI(General target)
    {
        EquipType[] types = { EquipType.JiaMa, EquipType.JianMa };

        for (int i = 0; i < types.Length; i++)
        {
            GameObject display = target.GetEquipped(types[i]);
            if (display == null) continue;

            GameObject card = target.RemoveEquipmentCard(display);
            ShowDiscardCard(card);

            return;
        }
    }
    #endregion
    #region 雌雄双剑
    private IEnumerator ResolveCiXiong(General target)
    {
        if (target == null || target.isdeath) yield break;

        // 玩家用杀打 AI：AI 默认让玩家摸一张
        if (this == Mainmanager.manager.playerGeneral &&
            target != Mainmanager.manager.playerGeneral)
        {
            yield return new WaitForSeconds(0.75f);
            DrawCards(1);
            yield break;
        }

        // AI 用杀打玩家：玩家弹 CiXiongUI
        if (this != Mainmanager.manager.playerGeneral &&
            target == Mainmanager.manager.playerGeneral)
        {
            if (target.cardlistcontrol == null ||
                target.cardlistcontrol.transform.childCount == 0)
            {
                DrawCards(1);
                yield break;
            }

            CiXiongUI ui = CiXiongUI.Instance;
            if (ui == null)
                ui = FindObjectOfType<CiXiongUI>(true);

            if (ui == null)
            {
                Debug.LogError("[雌雄] 找不到 CiXiongUI。", this);
                yield break;
            }

            yield return ui.Ask(target);

            if (!ui.Confirmed)
                DrawCards(1);
        }
    }
    #endregion
    #region 寒冰剑
    private static bool TargetHasAnyHandOrEquip(General target)
    {
        if (target == null || target.isdeath)
            return false;

        // 手牌
        if (target.cardlistcontrol != null &&
            target.cardlistcontrol.transform.childCount > 0)
        {
            return true;
        }

        // 装备
        if (target.equiplist != null)
        {
            for (int i = 0; i < target.equiplist.Count; i++)
            {
                Transform slot = target.equiplist[i].transform;
                if (slot.childCount > 0)
                    return true;
            }
        }

        return false;
    }

    private IEnumerator ResolveHanBing(General target)
    {
        ChouPaiUI ui = ChouPaiUI.Instance;

        // P29：Resolve 已经等待本协程，外层 scope 一定还在，
        // 不再需要 ownScope 兜底。
        ui.Show(target, new ChouPaiRequest
        {
            Title = "寒冰剑",

            AllowHand = true,
            AllowEquip = true,
            AllowJudgment = false,

            MinCount = 1,
            MaxCount = 2
        });

        yield return new WaitUntil(() => ui.Confirmed);

        List<ChouPaiPick> picks = ui.Choices;

        for (int i = 0; i < picks.Count; i++)
        {
            GameObject card = TakeSourceCard(target, picks[i]);
            if (card != null) ShowDiscardCard(card);
        }

        ui.Hide();
    }
    #endregion

    

    #endregion


    #region 装备逻辑函数

    //使用装备总函数
    //查类型 → 找槽 → 记录旧装备 → Equip → 刷新 HashSet → 重算距离

    public bool useequip(string name, GameObject handCard)
    {
        if (equipmanager.instance == null) return false;
        if (!equipmanager.instance.IsEquip(name)) return false;

        EquipType type = equipmanager.instance.GetEquipType(name);
        GameObject slot = GetEquipSlot(type);
        if (slot == null) return false;

        GameObject old = GetEquipped(type);
        GameObject oldHand = null;

        if (old != null)
        {
            EquipmentCard oldLink = old.GetComponent<EquipmentCard>();
            if (oldLink != null) oldHand = oldLink.handCard;
        }

        GameObject go = equipmanager.instance.Equip(this, name, type);
        if (go == null) return false;

        EquipmentCard link = go.AddComponent<EquipmentCard>();
        link.handCard = handCard;

        // 新手牌隐藏
        CardController.Instance.HideEquippedCard(handCard);

        // 旧装备手牌先进公共展示区
        if (oldHand != null)
            ShowDiscardCard(oldHand);

        if (old != null)
            OnUnequip(old);

        RefreshHasEquip();
        RecalculateEquipStats();
        return true;
    }

    //装备销毁时功能
    private void OnUnequip(GameObject oldEquip)
    {
        if (oldEquip == null) return;

        if (oldEquip.name == "BaiYinShiZi")
            Heal(1);
    }


    //接收装备牌进手牌
    public void ReceiveCard(GameObject card)
    {
        if (card == null) return;

        bool faceUp = this == Mainmanager.manager.playerGeneral;
        CardController.Instance.MoveToHand(card, faceUp);

        if (faceUp)
        {
            RefreshHandUI();
            if (HandCardPresenter.Instance != null)
                HandCardPresenter.Instance.RefreshAll();
        }
    }

    public void GiveWeaponTo(General receiver)
    {
        if (receiver == null) return;

        GameObject display = GetEquipped(EquipType.Weapon);
        if (display == null) return;

        EquipmentCard link = display.GetComponent<EquipmentCard>();
        GameObject handCard = link != null ? link.handCard : null;

        GameObject slot = GetEquipSlot(EquipType.Weapon);
        if (slot != null) clearchild(slot);

        RefreshHasEquip();
        RecalculateEquipStats();

        if (handCard != null)
            receiver.ReceiveCard(handCard);
    }


    //取装备槽位（在取当前对应类型装备函数中调用）
    public GameObject GetEquipSlot(EquipType type)
    {
        int index = (int)type;

        if (equiplist == null || index >= equiplist.Count)
        {
            return null;
        }

        return equiplist[index];
    }
    //取当前对应类型装备
    public GameObject GetEquipped(EquipType type)
    {
        GameObject slot = GetEquipSlot(type);
        if (slot == null) return null;

        Transform t = slot.transform;
        if (t.childCount == 0) return null;

        return t.GetChild(0).gameObject;
    }

    //距离计算
    public void RecalculateEquipStats()
    {
        attackdis = 1;

        GameObject weapon = GetEquipped(EquipType.Weapon);
        if (weapon != null && equipmanager.instance != null)
        {
            attackdis = equipmanager.instance.GetWeaponRange(weapon.name);
        }

        outdis = 1 + (GetEquipped(EquipType.JianMa) != null ? 1 : 0);
        indis = 1 + (GetEquipped(EquipType.JiaMa) != null ? 1 : 0);
    }


    //更新已装备列表
    public void RefreshHasEquip()
    {
        hasEquip.Clear();

        for (int i = 0; i < equiplist.Count; i++)
        {
            Transform slot = equiplist[i].transform;
            if (slot.childCount > 0)
            {
                hasEquip.Add(slot.GetChild(0).gameObject.name);
            }
        }
    }
    //外部调用判断是否装备某件装备或者某类型装备
    public bool HasEquip(string name)
    {
        return hasEquip.Contains(name);
    }

    public bool HasEquip(EquipType type)
    {
        return GetEquipped(type) != null;
    }
    #endregion

    #region 展示区牌逻辑

    //清除子物体函数，默认对展示区域使用
    public void clearchild()
    {
        if (displayarea == null) return;

        Transform t = displayarea.transform;

        for (int i = t.childCount - 1; i >= 0; i--)
        {
            GameObject card = t.GetChild(i).gameObject;

            if (CardController.Instance != null)
                CardController.Instance.MoveToDiscard(card);
            
        }
    }
    public void clearchild(GameObject father)
    {
        if (father == null) return;
        Transform t = father.transform;
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            GameObject child = t.GetChild(i).gameObject;

            child.SetActive(false);              // 不和下一件装备同时显示
            child.transform.SetParent(null, false); // 立刻离开槽位，childCount 当帧减少
            Destroy(child);                      // 仍然帧末销毁，old 还能被访问
        }
    }

    /// <summary>结算中“被弃置”的牌：先进展示区，由结算收尾统一送进弃牌堆。</summary>
    public void ShowDiscardCard(GameObject card)
    {
        if (card == null || displayarea == null) return;

        PrepareDisplayCard(card);                          // 翻正 + 禁点 
        card.SetActive(true);
        card.transform.SetParent(displayarea.transform, false);

        // 只登记到当前已存在的 scope。
        // 没有外层 scope 时，不再把牌留在展示区：直接送入弃牌堆。
        // 仍然打一条警告，便于发现“少开 scope”的调用点。
        if (DisplayFlow.Instance != null &&
            DisplayFlow.Instance.Depth > 0)
        {
            DisplayFlow.Instance.Show(card);
        }
        else
        {
            Debug.LogWarning(
                $"[General] ShowDiscardCard 没有外层 scope，牌 {card.name} 直接进入弃牌堆。",
                this);

            if (CardController.Instance != null)
                CardController.Instance.MoveToDiscard(card);
        }
    }

    /// <summary>展示牌：翻正 + 禁用点击，但不变灰。</summary>
    private static void PrepareDisplayCard(GameObject card)
    {
        if (card == null) return;

        CardFace face = card.GetComponent<CardFace>();
        if (face != null) face.ShowFront();

        CardButton button = card.GetComponent<CardButton>();
        if (button != null) button.DisableForDisplay();


    }

    private Coroutine displayClearRoutine;

    private void CancelDisplayClear()
    {
        if (displayClearRoutine != null)
        {
            StopCoroutine(displayClearRoutine);
            displayClearRoutine = null;
        }
    }

    /// <summary>delay 秒后清空展示区；重复调用会重置计时。</summary>
    public void ClearDisplayAfter(float delay)
    {
        if (displayarea == null) return;

        CancelDisplayClear();
        displayClearRoutine = StartCoroutine(ClearDisplayRoutine(delay));
    }

    private IEnumerator ClearDisplayRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);

        displayClearRoutine = null;
        clearchild();
    }

    #endregion




}
