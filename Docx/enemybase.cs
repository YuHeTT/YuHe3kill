using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;


public enum EnemyState
{
    Idle,
    Patrol,
    Pursuit,
    Attack,
    GetHit,
    Death
}

public class enemybase : MonoBehaviour
{
    public EnemyState currentState=EnemyState.Patrol;
    private Collider2D collider;
    private bool isjump=false;

    [Header("Idle")]
    public SpriteRenderer SpriteRenderer;
    public Animator enemyAnimator;
    protected float idletime = 1f;

    [Header("Patrol")]
    
    public bool isright = false;
    public Rigidbody2D rb;
    public float speed = 1f;
    public float patrolspeed = 1f;
    public bool canmove = true;

    [Header("Pursuit")]
    [HideInInspector]public GameObject player;
    public float attackdis = 0.6f;
    public float pursuitspeed = 2f;

    [Header("Attack")]
    public bool canattack = true;
    public float attackcool = 1.5f;
    public GameObject attackarea;

    [Header("Gethit")]
    protected float HPMax = 100f;
    protected float HPnow;
    protected float hitbackforce = 5f;

    [Header("Death")]
    private bool isdeath = false;

    public Slider hpslider;
    public Text hpText;
    public Canvas canvas;
    public RectTransform damagenumpos;
    public GameObject damagenum;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public virtual void Start()
    {
        PatrolEnter();
        collider = GetComponent<Collider2D>();
        HPnow = HPMax;
        hpText.text = HPnow.ToString() + "/" + HPMax.ToString();
        player = GameObject.FindWithTag("Player");
        SpriteRenderer.flipX = isright;

    }

    // Update is called once per frame
    public virtual void Update()
    {
        if(isdeath)
        {
            return;
        }
        switch(currentState)
        {
            case EnemyState.Idle:    IdleUpdate();    break;
            case EnemyState.Patrol:  PatrolUpdate();  break;
            case EnemyState.Pursuit: PursuitUpdate(); break;
            case EnemyState.Attack:  AttackUpdate();  break;
            case EnemyState.GetHit:  GetHitUpdate();  break;
            case EnemyState.Death:   DeathUpdate();   break;
        }
        jump();
    }

    public virtual void FixedUpdate()
    {
        if (isdeath) return;
        if(canmove)
        {
            rb.linearVelocityX = (isright ? 1 : -1) * speed;
        }
        else
        {
            rb.linearVelocityX = 0;
        }
    }



    #region 状态机

    //待机
    public virtual void IdleEnter()
    {
        canmove = false;
        enemyAnimator.SetBool("isrun", false);
        Invoke("ChangeIdleToPatrol", idletime);
    }
    public virtual void IdleUpdate()
    {
    }
    public virtual void IdleExit()
    {
    }


    //巡逻
    public virtual void PatrolEnter()
    {
        canmove = true;
        enemyAnimator.SetBool("isrun", true);
    }
    public virtual void PatrolUpdate()
    {
        if(IsWallAhead())
        {
            ChangeState(EnemyState.Idle);
        }
    }
    public virtual void PatrolExit()
    {
    }

    //追击
    public virtual void PursuitEnter()
    {
        CancelInvoke("ChangeIdleToPatrol");
        canmove = true;
        enemyAnimator.SetBool("isrun", true);
        speed = pursuitspeed;
    }
    public virtual void PursuitUpdate()
    {
        if(player.transform.position.x<=transform.position.x)
        {
            isright = false;
            SpriteRenderer.flipX = isright;
        }
        else
        {
            isright = true;
            SpriteRenderer.flipX = isright;
        }

        if (Mathf.Abs(player.transform.position.x - transform.position.x) <= attackdis)
        {
            canmove = false;
            if (player.transform.position.x <= transform.position.x && !isright && canattack)
            {
                ChangeState(EnemyState.Attack);
            }
            if (player.transform.position.x > transform.position.x && isright && canattack)
            {
                ChangeState(EnemyState.Attack);
            }
        }
        else canmove = true;
    }
    public virtual void PursuitExit()
    {
    }

    //攻击
    public virtual void AttackEnter()
    {
        canmove = false;
        enemyAnimator.SetTrigger("attack1");
    }
    public virtual void AttackUpdate()
    {
    }
    public virtual void AttackExit()
    {
    }

    //受击
    public virtual void GetHitEnter()
    {
        canmove = false;
        attackarea.SetActive(false);
        enemyAnimator.SetTrigger("ishit");
        if(player.transform.position.x<=transform.position.x)
        {
            rb.AddForce(new Vector2(hitbackforce, 0));
        }
        else rb.AddForce(new Vector2(-hitbackforce, 0));
    }
    public virtual void GetHitUpdate()
    {
    }
    public virtual void GetHitExit()
    {
    }

    //死亡
    public virtual void DeathEnter()
    {
        enemyAnimator.SetBool("isrun", false);
        rb.linearVelocityX = 0;
        enemyAnimator.SetBool("isdeath", true);
        Destroy(gameObject, 3f);
        isdeath = true;
    }
    public virtual void DeathUpdate()
    {
    }
    public virtual void DeathExit()
    {
    }
    #endregion

    public void ChangeState(EnemyState newState)
    {
        // 退出当前状态
        switch (currentState)
        {
            case EnemyState.Idle:    IdleExit();    break;
            case EnemyState.Patrol:  PatrolExit();  break;
            case EnemyState.Pursuit: PursuitExit(); break;
            case EnemyState.Attack:  AttackExit();  break;
            case EnemyState.GetHit:  GetHitExit();  break;
            case EnemyState.Death:   DeathExit();   break;
        }
        // 进入新状态
        currentState = newState;
        switch (newState)
        {
            case EnemyState.Idle:    IdleEnter();    break;
            case EnemyState.Patrol:  PatrolEnter();  break;
            case EnemyState.Pursuit: PursuitEnter(); break;
            case EnemyState.Attack:  AttackEnter();  break;
            case EnemyState.GetHit:  GetHitEnter();  break;
            case EnemyState.Death:   DeathEnter();   break;
        }
    }

    public void ChangeIdleToPatrol()
    {
        isright = !isright;
        SpriteRenderer.flipX = isright;
        ChangeState(EnemyState.Patrol);
        
    }

    public void ChangePursuitToPatrol()
    {
        speed = patrolspeed;
        ChangeState(EnemyState.Patrol);
    }

    public void setdamage()
    {
        attackarea.SetActive(true);
        rb.linearVelocityX = 0;
    }

    public void setattack()
    {
        canattack = false;

        attackarea.SetActive(false);

        ChangeState(EnemyState.Pursuit);
        Invoke("resetattack", attackcool);
    }

    public void resetattack()
    {
        canattack = true;
    }


    public bool IsWallAhead()
    {
        if (collider == null) collider = GetComponent<Collider2D>();

        Vector2 origin = isright
            ? new Vector2(collider.bounds.max.x, collider.bounds.center.y)
            : new Vector2(collider.bounds.min.x, collider.bounds.center.y);
        Vector2 dir = isright ? Vector2.right : Vector2.left;

        return Physics2D.Raycast(origin, dir, 0.1f, LayerMask.GetMask("wall")).collider != null;
    }

    public void jump()
    {
        if (isjump) return;
        if(isright)
        {
            Vector2 start = new Vector2(collider.bounds.max.x, collider.bounds.center.y);
            RaycastHit2D hit = Physics2D.Raycast(start, Vector2.right, 0.5f, LayerMask.GetMask("ground"));
            if (hit.collider != null)
            {
                rb.linearVelocityY = 6f;
                isjump = true;
                Invoke("resetjump", 3f);
            }
        }
        else
        {
            Vector2 start = new Vector2(collider.bounds.min.x, collider.bounds.center.y);
            RaycastHit2D hit = Physics2D.Raycast(start, Vector2.left, 0.5f, LayerMask.GetMask("ground"));
            if (hit.collider != null)
            {
                rb.linearVelocityY = 6f;
                isjump = true;
                Invoke("resetjump", 3f);
            }
        }

    }

    public void resetjump()
    {
        isjump = false;
    }

    public virtual void gethit(float damage)
    {
        ChangeState(EnemyState.GetHit);
        HPnow -= damage;
        if(HPnow <= 0)
        {
            HPnow = 0;
        }
        hpslider.value = HPnow / HPMax;
        hpText.text = HPnow.ToString() + "/" + HPMax.ToString();
        GameObject go = Instantiate(damagenum, damagenumpos.position, damagenumpos.rotation,canvas.transform);
        go.transform.localScale = damagenumpos.localScale;
        go.GetComponent<Text>().text = "-"+damage.ToString();
        Destroy(go, 0.7f);

        if (HPnow <= 0)
        {
            attackarea.SetActive(false);
            ChangeState(EnemyState.Death);
            Destroy(hpslider, 1f);
            Destroy(hpText, 1f);
        }
    }

    public void ChangeGethitToPursuit()
    {
        ChangeState(EnemyState.Pursuit);
    }

    
}
