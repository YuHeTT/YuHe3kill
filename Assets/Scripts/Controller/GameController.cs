using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;


/// <summary>
/// 对局总控：只负责开局、发牌、初始化、死亡判断。
/// 回合切换由 playercontroller / Enemycontroller 在进入回合外时完成。
/// </summary>
public class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; }

    [Header("引用")]
    [SerializeField] private playercontroller player;
    [SerializeField] private Enemycontroller enemy;
    [SerializeField] private CardController cards;

    [Header("结算 UI")]
    [SerializeField] private GameObject endUI;       // Canvas/BackGround/End
    [SerializeField] private Text winnerText;        // End/winnertext
    [SerializeField] private Image winnerImage;      // End/winnerimage
    [SerializeField] private Button endButton;       // End/endbutton
    [SerializeField] private Button againButton;     // End/againbutton


    [Header("开局设置")]
    [SerializeField, Min(1)] private int initialHandCount = 4;
    [SerializeField, Min(1)] private int defaultHP = 4;

    public bool IsGameOver { get; private set; }

    public event Action<PlayerAndEnemy> GameOver;

    private bool isStarted;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        player = Mainmanager.manager.plcontrol;
        enemy = Mainmanager.manager.enemycontrol;
        cards = CardController.Instance;

        // 防止 GameController.Start 先于两个控制器.Start 执行时 General 还没赋值
        if (player != null) player.playerGeneral = Mainmanager.manager.playerGeneral;
        if (enemy != null) enemy.enemyGeneral = Mainmanager.manager.enemyGeneral;

        ApplyBattleSelection();
        StartGame();
    }

    /// <summary>应用 Begin 场景的选将结果。</summary>
    private void ApplyBattleSelection()
    {
        if (!BattleSelection.HasSelection) return;

        if (player != null && player.playerGeneral != null)
        {
            player.playerGeneral.ApplyHero(
                BattleSelection.PlayerHeroId,
                BattleSelection.PlayerPrefab);
        }

        if (enemy != null && enemy.enemyGeneral != null)
        {
            enemy.enemyGeneral.ApplyHero(
                BattleSelection.EnemyHeroId,
                BattleSelection.EnemyPrefab);
        }
    }

    /// <summary>开局：初始化 HP、发起始手牌、进入玩家回合。</summary>
    public void StartGame()
    {
        if (player == null || enemy == null || cards == null)
        {
            Debug.LogError("[GameController] 缺少 player / enemy / cards 引用，无法开始游戏。", this);
            return;
        }

        if (player.playerGeneral == null || enemy.enemyGeneral == null)
        {
            Debug.LogError("[GameController] playerGeneral / enemyGeneral 未赋值，无法开始游戏。", this);
            return;
        }

        StartCoroutine(StartGameRoutine());
    }

    private IEnumerator StartGameRoutine()
    {
        isStarted = true;
        IsGameOver = false;

        //清理请求栈
        if (CardRequestCenter.Instance != null)
            CardRequestCenter.Instance.Clear();

        // 清掉上一局可能残留的协程/延迟调用
        CleanupAllFlows();

        // 直接回到回合外，不触发 HuiHeWaiEnter 的回合切换
        player.currentPeriod = Period.HuiHeWai;
        enemy.currentPeriod = Period.HuiHeWai;

        InitGeneral(player.playerGeneral);
        InitGeneral(enemy.enemyGeneral);

        // Begin 界面的敌人先手：让玩家以翻面状态开局。
        // 玩家第一次准备阶段会翻回并跳过，随后由敌人先行动。
        player.playerGeneral.isfanmian =
            BattleSelection.HasSelection &&
            BattleSelection.EnemyFirst;
        enemy.enemyGeneral.isfanmian = false;

        // 先发初始手牌；牌要落地后，游戏开始技能才能看到手牌。
        cards.SendPlayerCard(initialHandCount);
        cards.SendEnemyCard(initialHandCount);

        // 给发牌动画 1 秒落地时间，再执行游戏开始技能。
        yield return new WaitForSeconds(1f);

        // 游戏开始钩子：可能包含判定/UI，必须等完再进入准备阶段。
        if (player.playerGeneral.Skills != null)
            yield return player.playerGeneral.Skills.OnGameStartAsync();

        if (enemy.enemyGeneral.Skills != null)
            yield return enemy.enemyGeneral.Skills.OnGameStartAsync();

        if (IsGameOver)
            yield break;

        // 开局按玩家主动技数量初始化技能按钮
        PlayerSkillBar.Instance?.Refresh();

        // 先进入玩家准备阶段；
        // 如果 Begin 选择了敌人先手，玩家会以翻面状态跳过这次准备阶段。
        player.ChangePeriod(Period.ZhunBei);
    }

    private void Update()
    {
        if (!isStarted || IsGameOver) return;

        // TODO(P4)：出杀结算接入后删除以下调试键
        if (Input.GetKeyDown(KeyCode.K)) cards.SendPlayerCard(1);              // 摸 1 张
        if (Input.GetKeyDown(KeyCode.V)) cards.SendEnemyCard(1);               // 摸 1 张
        if (Input.GetKeyDown(KeyCode.J)) player.playerGeneral.TakeDamage(1);   // 玩家 -1
        if (Input.GetKeyDown(KeyCode.L)) enemy.enemyGeneral.TakeDamage(1);     // 敌人 -1
        if (Input.GetKeyDown(KeyCode.H)) player.playerGeneral.Heal(1);         // 玩家 +1
        if (Input.GetKeyDown(KeyCode.N)) enemy.enemyGeneral.Heal(1);          // 敌人 +1

        CheckGameOver();
    }

    private void InitGeneral(General general)
    {
        if (general == null) return;

        // 武将体力优先取 HeroDatabase；未配置时保留场景值 / 默认值。
        if (HeroDatabase.TryGet(general.thisname, out HeroDef def) &&
            def.MaxHp > 0)
        {
            general.HPmax = def.MaxHp;
        }

        if (HeroDatabase.TryGet(general.thisname, out def))
        {
            general.endname = def.EndName;
            general.isman = def.IsMan;
            general.group = def.Group;
        }

        if (general.HPmax <= 0) general.HPmax = defaultHP;

        general.isdeath = false;
        general.isDying = false;
        general.isfanmian = false;
        general.cnt_sha = 1;
        general.cnt_jiu = 1;
        general.isjiu = false;
        general.ResetHp(general.HPmax);

        // P1：空技能，只调用生命周期。
        if (general.Skills != null)
            general.Skills.OnGameStart();
    }


    /// <summary>检查胜负。返回 true 表示对局已结束。</summary>
    public bool CheckGameOver()
    {
        if (IsGameOver) return true;
        if (player == null || enemy == null) return false;
        if (player.playerGeneral == null || enemy.enemyGeneral == null) return false;

        if (player.playerGeneral.isdeath)
        {
            EndGame(PlayerAndEnemy.Enemy);
            return true;
        }

        if (enemy.enemyGeneral.isdeath)
        {
            EndGame(PlayerAndEnemy.Player);
            return true;
        }

        return false;
    }

    /// <summary>
    /// 某个 General 死亡时由 General.Die() 直接调用。
    /// 立刻结束对局，保证“先死先判”。
    /// </summary>
    public void NotifyGeneralDied(General general)
    {
        if (IsGameOver || general == null) return;

        if (player != null && general == player.playerGeneral)
        {
            EndGame(PlayerAndEnemy.Enemy);
            return;
        }

        if (enemy != null && general == enemy.enemyGeneral)
        {
            EndGame(PlayerAndEnemy.Player);
        }
    }

    #region 游戏结束EndGame
    private void EndGame(PlayerAndEnemy winner)
    {
        if (IsGameOver) return;   // 新增：防止重复结算

        IsGameOver = true;

        //清理请求栈
        if (CardRequestCenter.Instance != null)
            CardRequestCenter.Instance.Clear();
        //清理协程
        CleanupAllFlows();

        // 直接回到回合外，避免 ChangePeriod 触发下一回合
        player.currentPeriod = Period.HuiHeWai;
        enemy.currentPeriod = Period.HuiHeWai;

        // 锁死手牌选择
        if (Mainmanager.manager != null && Mainmanager.manager.plcanchoosecnt != null)
        {
            Mainmanager.manager.plcanchoosecnt.SetCnt(0);
        }
        //刷新可点性
        if (HandCardPresenter.Instance != null)
            HandCardPresenter.Instance.RefreshAll();


        // 新增：直接改 period 会跳过 ChuPaiExit / QiPaiExit，这里手动收 UI
        if (player.ChupaiUI != null) player.ChupaiUI.SetActive(false);
        if (player.QipaiUI != null) player.QipaiUI.SetActive(false);

        Debug.Log($"[GameController] 对局结束，赢家：{winner}", this);
        GameOver?.Invoke(winner);

        General winnerGeneral = winner == PlayerAndEnemy.Player ? player.playerGeneral : enemy.enemyGeneral;

        StartCoroutine(ShowEnd(winnerGeneral));

    }
    #endregion


    private void OnValidate()
    {
        initialHandCount = Mathf.Max(1, initialHandCount);
        defaultHP = Mathf.Max(1, defaultHP);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    #region 结算UI_ShowEnd()
    private IEnumerator ShowEnd(General winnerGeneral)
    {
        musicmanager.instance.PlayShotMan("Kill_1");
        yield return new WaitForSeconds(1.5f);
        if (endUI == null || winnerGeneral == null) yield break;

        endUI.SetActive(true);

        if (winnerText != null)
            winnerText.text = "胜利者：" + winnerGeneral.endname;

        if (winnerImage != null)
        {
            Transform portrait = winnerGeneral.transform.childCount > 0
                ? winnerGeneral.transform.GetChild(0)
                : null;

            Image image = portrait != null
                ? portrait.GetComponent<Image>()
                : null;

            if (image != null)
                winnerImage.sprite = image.sprite;
        }
    }

    public void QuitGame()
    {
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            Application.Quit();
        #endif
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        BattleSelection.Clear();
        SceneManager.LoadScene("Begin");
    }
    #endregion
    #region 协程清理CleanupAllFlows()
    private void CleanupAllFlows()
    {
        // 1) 先停会继续产生 Show / 伤害的协程。
        CleanupGeneral(player != null ? player.playerGeneral : null);
        CleanupGeneral(enemy != null ? enemy.enemyGeneral : null);

        if (player != null)
        {
            player.StopAllCoroutines();
            player.CancelInvoke();
        }
        if (enemy != null)
        {
            enemy.StopAllCoroutines();
            enemy.CancelInvoke();
        }

        // 2) 清展示区。ClearNow 会把 scope 内和 scope 外的牌都送进弃牌堆。
        if (DisplayFlow.Instance != null)
            DisplayFlow.Instance.ClearNow();

        // 3) 关面板。先关面板，面板自己的 Hide 会 End 掉自己的 busy，
        //    最后再用 FlowGate.Reset 兜底。
        if (ResponseUI.Instance != null) ResponseUI.Instance.Hide();
        if (WuGuUI.Instance != null) WuGuUI.Instance.Hide();
        if (ChouPaiUI.Instance != null) ChouPaiUI.Instance.Hide();
        if (HuoGongUI.Instance != null) HuoGongUI.Instance.Hide();
        if (BaGuaZhenUI.Instance != null) BaGuaZhenUI.Instance.Hide();
        if (CiXiongUI.Instance != null) CiXiongUI.Instance.Hide();
        if (GuanShiFuUI.Instance != null) GuanShiFuUI.Instance.Hide();
        if (ZhangBaUI.Instance != null) ZhangBaUI.Instance.Hide();
        if (ZhuQueUI.Instance != null) ZhuQueUI.Instance.Hide();

        if (PanDingUI.Instance != null)
        {
            PanDingUI.Instance.HideBG();
            PanDingUI.Instance.HideText();
        }

        // 4) 临时兜底：DY 技能文本目前还挂在 General / Enemycontroller / DyingFlow 上。
        //    P32 迁移到 SkillView 后，这段可以删除。
        HideLegacySkillTexts();
        SkillTextUI.HideAll();
        SkillChooseUI.Instance?.ForceClose();
        PlayerSkillBar.Instance?.SetAllInteractable(false);

        // 5) 最后清 busy 栈和全局使用牌深度，保证没有残留的“正在结算”。
        FlowGate.Reset();
        CardResolutionTracker.Reset();
    }

    private static void CleanupGeneral(General g)
    {
        if (g == null) return;

        g.StopAllCoroutines();
        g.CancelInvoke();

        if (g.Skills != null)
        {
            g.Skills.StopAllCoroutines();
            g.Skills.CancelInvoke();
        }
    }

    private void HideLegacySkillTexts()
    {
        HideGeneralSkillTexts(player != null ? player.playerGeneral : null);
        HideGeneralSkillTexts(enemy != null ? enemy.enemyGeneral : null);
    }

    private static void HideGeneralSkillTexts(General g)
    {
        if (g == null) return;

        if (g.DY_XiaoChou != null) g.DY_XiaoChou.SetActive(false);
        if (g.DY_FeiWu != null) g.DY_FeiWu.SetActive(false);
    }
    #endregion

}
