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
    /// 当前全局“使用牌结算深度”。
    /// 借刀的目标使用【杀】时，借刀的使用者也要看到这个深度，
    /// 所以深度由 CardResolutionTracker 全局维护，不按 General 分开。
    /// </summary>
    public int ResolutionDepth => CardResolutionTracker.Depth;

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
    #region 使用牌入口usecard
   
    public bool usecard(
        GameObject card,
        bool ignoreShaCount = false,
        string id = null,
        bool enterCore = true,
        DisplayFlow.ScopeHandle scopeHandle = null)
    {
        if (isdeath) return false;

        if (card != null && id == null) id = card.name;
        if (id == null) return false;

        // 手牌封锁：只拦真实手牌。
        // 八卦阵/技能虚拟牌 card == null，不受影响。
        if (handCardsLocked && IsHandCard(card))
        {
            CardUseFlagService.Clear(card);
            return false;
        }

        // 单牌不可响应标记：消费一次，写入 CardMeta。
        bool unrespondable =
            CardUseFlagService.ConsumeUnrespondable(card);

        if (enterCore &&
            IsOwnPlayPhase() &&
            !CanUse(id, ignoreShaCount))
        {
            CardUseFlagService.Clear(card);
            Debug.Log($"[P4] {id} 无法使用。", this);
            return false;
        }

        if (displayarea == null)
        {
            CardUseFlagService.Clear(card);
            Debug.LogError($"[P4] {name} 的 displayarea 未赋值，无法出牌。", this);
            return false;
        }

        CardMeta hookMeta = CardMeta.FromCard(
            card, id, this, unrespondable);

        // 使用牌时技能钩子。
        // 放在 usecard 而不是 UseCardCore：
        // 无懈/桃/闪等 enterCore=false 的响应也属于“使用”，
        // 它们不会进入 UseCardCore，但仍然应该触发这个时机。
        if (Skills != null)
        {
            // 旧的字符串钩子保留，兼容已有技能。
            Skills.OnUseCard(id);

            // 新钩子带实体牌信息，特殊手牌技能用它判断标记。
            Skills.OnUseCard(hookMeta);
        }

        // 观察者技能：其他角色使用牌时通知对方。
        General watchedOpponent = GetOpponent();
        if (watchedOpponent != null &&
            watchedOpponent.Skills != null)
        {
            watchedOpponent.Skills.OnOtherUseCard(this, hookMeta);
        }

        if (!enterCore)
        {
            // 无懈/闪等响应：走 usecard 公共入口，
            // 但不启动 UseCardCore，不创建新 scope。
            if (card != null) ShowDiscardCard(card);

            if (id != "Tao") musicmanager.instance.PlayShot(id, isman);

            return true;
        }

        FlowLease cardUseLease = FlowGate.Begin(
            FlowKind.CardUse,
            this,
            HandInputMode.Disabled,
            blocksInput: false,
            blocksSettlement: true,
            hidesPlayUI: true,
            label: "UseCard:" + id);

        StartCoroutine(
            UseCardCore(
                card,
                ignoreShaCount,
                id,
                scopeHandle,
                cardUseLease,
                unrespondable));

        return true;
    }

    /// <summary>
    /// 主动使用一张牌，并等它完整结算结束。
    ///
    /// 与 usecard 的区别：
    /// - usecard：fire-and-forget，适合响应链/UI 事件；
    /// - UseCardAsync：调用方自己启动、自己等待，适合丈八/技能转化。
    /// </summary>
    public IEnumerator UseCardAsync(
        GameObject card,
        bool ignoreShaCount = false,
        string id = null,
        bool enterCore = true,
        DisplayFlow.ScopeHandle scopeHandle = null)
    {
        // 必须在 usecard 之前取父深度。
        // usecard 会同步启动 UseCardCore，把深度 +1。
        int parentDepth = CardResolutionTracker.Depth;

        if (!usecard(card, ignoreShaCount, id, enterCore, scopeHandle))
        {
            // 调用方传了外部 handle（丈八/铁索）时，失败要负责收掉。
            if (scopeHandle != null && DisplayFlow.Instance != null)
                DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);

            yield break;
        }

        yield return WaitForResolution(parentDepth);
    }

    /// <summary>
    /// 等待一次已经启动的使用牌结算结束。
    ///
    /// parentDepth 必须由调用方在启动嵌套使用之前保存。
    /// 不能在这里默认取当前深度：Ask 返回时嵌套使用可能已经把深度 +1。
    /// </summary>
    public IEnumerator WaitForResolution(int parentDepth)
    {
        // 先等使用牌深度回到父层
        yield return CardResolutionTracker.WaitForDepth(parentDepth);

        // 再等请求/UI/濒死
        yield return FlowGate.WaitForEffects();
    }

    public IEnumerator UseCardCore(
        GameObject card,
        bool ignoreShaCount = false,
        string id = null,
        DisplayFlow.ScopeHandle scopeHandle = null,
        FlowLease cardUseLease = null,
        bool unrespondable = false)
    {
        // 全局深度：所有 General 共享，借刀的目标使用杀时也能被借刀方看到。
        // 用 try/finally 而不是在每个 yield break 前手动 --，避免漏出口。
        CardResolutionTracker.Enter();

        try
        {
            // 一次主动使用 = 一个展示 scope。
            // 丈八/铁索等调用方可以传入自己的 handle；
            // 没有传入时，本次使用自己开一个 scope。
            if (DisplayFlow.Instance != null && scopeHandle == null)
            {
                scopeHandle =
                    DisplayFlow.Instance.BeginScope(this);
            }

        // 朱雀：任意阶段、任意普通杀
        if (id == "Sha" && HasEquip("ZhuQueYuShan"))
        {
            bool useHuoSha = false;

            if (this == Mainmanager.manager.playerGeneral)
            {
                yield return ZhuQueUI.Instance.Ask();
                useHuoSha = ZhuQueUI.Instance.Confirmed;
            }
            else
            {
                // AI 默认转火杀；如果要 AI 决策，在这里替换
                useHuoSha = true;
            }

            if (useHuoSha)
                id = "HuoSha";
        }

        bool isEquip = equipmanager.instance != null && equipmanager.instance.IsEquip(id);
        bool isDelayed = card != null && card.CompareTag("yanshi");

        CardMeta meta = CardMeta.FromCard(
            card, id, this, unrespondable);

        // 普通牌先进入展示区，再执行“指定目标后”的技能。
        // 这样神谕之类的技能询问/等待时，玩家能看到已经使用的牌。
        // 装备牌和延时锦囊仍走各自的原流程，不能提前移出手牌。
        HuaSe suit = HuaSe.None;
        bool cardDisplayed = false;

        if (card != null && !isEquip && !isDelayed)
        {
            CardButton button = card.GetComponent<CardButton>();
            suit = button != null ? button.huase : HuaSe.None;
            ShowDiscardCard(card);
            cardDisplayed = true;
        }

        // 指定目标后、扣次数前。
        // 神谕这类技能会在这里询问、封锁目标技能，
        // 并给当前牌写入“不计次数/伤害+1/不可响应”。
        General targeted = GetOpponent();
        if (Skills != null && targeted != null)
            yield return Skills.OnCardTargetedAsync(meta, targeted);

        bool lateUnrespondable =
            CardUseFlagService.ConsumeUnrespondable(card);
        bool skipUseCount =
            CardUseFlagService.ConsumeSkipUseCount(card);
        int lateDamageBonus =
            CardUseFlagService.ConsumeDamageBonus(card);

        meta = CardMeta.FromCard(
            card,
            id,
            this,
            unrespondable || lateUnrespondable,
            meta.DamageBonus + lateDamageBonus);

        if (IsSha(id) &&
            IsOwnPlayPhase() &&
            !ignoreShaCount &&
            !skipUseCount &&
            !HasEquip("ZhuGeLianNu"))
        {
            cnt_sha -= 1;
        }

        if (thisname == "DY" && DY_cnt > 0) 
        {
            if (usexmox_cnt > 0) usexmox_cnt--;
            else
            {
                usexmox_cnt = 1;
                CardController.Instance.SendPlayerCard(1);
            }
        }
        if (musicmanager.instance != null)
            musicmanager.instance.PlayShot(isEquip ? "ZhuangBei" : id, isman);

        // 延时锦囊：进入判定区，不再走普通牌展示流程
        if (isDelayed)
        {
            useDelayedCard(card);
            if(id== "ShanDian") yield return NotifyBecomingTarget(this, meta);
            else yield return NotifyBecomingTarget(GetOpponent(), meta);

            if (scopeHandle != null)
            {
                DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);
                scopeHandle = null;
            }
            yield break;
        }


        // 装备：先确认能装上，再把牌移走
        if (isEquip)
        {
            if (!useequip(id, card))
            {
                if (scopeHandle != null)
                {
                    DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);
                    scopeHandle = null;
                }
                yield break;
            }

            // 装备成功后才算“成为牌的目标”。
            yield return NotifyBecomingTarget(this, meta);

            // 不再 Destroy(card)
            RefreshHandUI();

            if (scopeHandle != null)
            {
                DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);
                scopeHandle = null;
            }
            yield break;
        }

        // 正常牌已经在目标钩子之前进入展示区。
        // 只有异常路径才需要兜底。
        if (card != null && !cardDisplayed)
        {
            CardButton button = card.GetComponent<CardButton>();
            suit = button != null ? button.huase : HuaSe.None;
            ShowDiscardCard(card);
            cardDisplayed = true;
        }

        GameObject tagSource = card;

        if (tagSource == null && CardController.Instance != null)
        {
            tagSource = CardController.Instance.FindCard(id);
        }

        if (tagSource == null)
        {
            Debug.LogError($"[P24] 找不到牌的 tag 来源：{id}", this);
            if (scopeHandle != null)
            {
                DisplayFlow.Instance.EndScope(scopeHandle, 1.2f);
                scopeHandle = null;
            }
            yield break;
        }

        bool isMultiTargetTrick = tagSource.CompareTag("duomubiao");
        bool isTrick = tagSource.CompareTag("jinnang") || isMultiTargetTrick;

        if (id == "TieSuoLianHuan")
        {
            // 必须 yield，不能 StartCoroutine：
            // 否则 UseCardCore 会先结束，CardResolutionTracker 深度提前归零，
            // 外层就等不到铁索的重铸结算。
            yield return ResolveTieSuoReforge(card, scopeHandle);

            scopeHandle = null;
            yield break;
        }

        // 必须 yield，不能 StartCoroutine：
        // 否则 UseCardCore 的 try/finally 会在 ResolveCard 开始前就 Exit，
        // 借刀/青龙等外层等待会误以为这次使用已经结束。
        yield return ResolveCard(
            id,
            isTrick,
            isMultiTargetTrick,
            suit,
            scopeHandle,
            meta);

        scopeHandle = null;
        yield break;
        }
        finally
        {
            CardResolutionTracker.Exit();
            FlowGate.Release(cardUseLease);
        }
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
    /// <summary>通知目标：成为一张牌的目标。</summary>
    private IEnumerator NotifyBecomingTarget(General target, CardMeta meta)
    {
        if (target == null || target.Skills == null)
            yield break;

        yield return target.Skills.OnBecomingCardTarget(meta);
    }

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
            yield return NotifyBecomingTarget(this, meta);

            cnt_jiu -= 1;
            isjiu = true;
            RefreshHandUI();
            yield break;
        }

        if (id == "Tao")
        {
            yield return NotifyBecomingTarget(this, meta);

            Heal(1);
            yield break;
        }

        if (id == "TaoYuanJieYi")
        {
            yield return ResolveTaoYuan(meta);
            yield break;
        }

        if (id == "WuZhongShengYou")
        {
            yield return NotifyBecomingTarget(this, meta);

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

        yield return NotifyBecomingTarget(target, meta);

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
                    if (target != null) target.usecard(null, false, "Shan", false);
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

        yield return NotifyBecomingTarget(target, meta);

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

        yield return NotifyBecomingTarget(target, meta);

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

        yield return NotifyBecomingTarget(target, meta);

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

        if (self != null && !self.isdeath)
            yield return NotifyBecomingTarget(self, meta);

        if (opponent != null && !opponent.isdeath)
            yield return NotifyBecomingTarget(opponent, meta);

        if (self != null && !self.isdeath && self.HPnow < self.HPmax)
        {
            WuXieResult result = new WuXieResult();
            if (!meta.Unrespondable)
                yield return AskWuXie(self, "TaoYuanJieYi", result);

            if (!result.Canceled)
                self.Heal(1);
        }

        if (opponent != null && !opponent.isdeath && opponent.HPnow < opponent.HPmax)
        {
            WuXieResult result = new WuXieResult();
            if (!meta.Unrespondable)
                yield return AskWuXie(opponent, "TaoYuanJieYi", result);

            if (!result.Canceled)
                opponent.Heal(1);
        }
    }
    #endregion
    #region 借刀杀人
    private IEnumerator ResolveJieDao(CardMeta meta)
    {
        General target = GetOpponent();
        if (target == null || target.isdeath) yield break;

        yield return NotifyBecomingTarget(target, meta);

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

        // 必须在 Ask 之前保存：Ask 返回时目标可能已经启动嵌套杀，深度会 +1。
        int depthBefore = CardResolutionTracker.Depth;

        yield return ResponseFlow.Instance.Ask(request);

        if (GameController.Instance != null && GameController.Instance.IsGameOver)
            yield break;

        if (target == null || target.isdeath)
            yield break;

        // 目标使用了杀：等这张杀完整结算完，再结束借刀。
        if (request.Result != null && request.Result.Played)
        {
            yield return WaitForResolution(depthBefore);
            yield break;
        }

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

        if (self != null && !self.isdeath)
            yield return NotifyBecomingTarget(self, meta);

        if (opponent != null && !opponent.isdeath)
            yield return NotifyBecomingTarget(opponent, meta);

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

            if (wuxie.Canceled) yield break;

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

        yield return NotifyBecomingTarget(target, meta);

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

        yield return NotifyBecomingTarget(target, meta);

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

        // 一次丈八使用 = 一个 scope。
        // 两张实际手牌先进入展示区，再走虚拟杀。
        DisplayFlow.ScopeHandle handle = null;

        if (DisplayFlow.Instance != null)
            handle = DisplayFlow.Instance.BeginScope(this);

        ShowDiscardCard(first);
        ShowDiscardCard(second);

        // 虚拟杀：不直接 ResolveSha。
        // 杀次数、距离、目标、ResolveCard 都复用 usecard 流程。
        // UseCardAsync 会等这次使用完整结束；失败时会负责收掉传入的 handle。
        yield return UseCardAsync(null, false, "Sha", true, handle);
        yield break;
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

        // 必须在 Ask 之前保存深度：Ask 返回时可能已经启动追加杀。
        int depthBefore = CardResolutionTracker.Depth;

        yield return ResponseFlow.Instance.Ask(request);

        if (request.Result != null && request.Result.Played)
            yield return WaitForResolution(depthBefore);

        // 取消没有惩罚，直接结束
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
