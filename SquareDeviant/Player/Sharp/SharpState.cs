using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using Cysharp.Threading.Tasks;

public abstract class SharpState
{
    protected SharpController controller;

    public SharpState(SharpController core)
    {
        controller = core;
    }

    public virtual void Enter() { }
    public virtual void Update() { }
    public virtual void FixedUpdate() { }
    public virtual void Exit() { }

    protected bool TryExecutionAttack()
    {
        if (controller.SubAction1Input)
        {
            int mask = LayerMask.GetMask("Enemy");
            Collider2D[] cols = Physics2D.OverlapCircleAll(controller.transform.position, controller.executionRange, mask);
            S_EnemyBaseController targetEnemy = null;
            float minDist = float.MaxValue;

            foreach (var col in cols)
            {
                var enemy = col.GetComponentInParent<S_EnemyBaseController>();
                if (enemy != null && enemy.IsStunned)
                {
                    float dist = Vector2.Distance(controller.transform.position, enemy.transform.position);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        targetEnemy = enemy;
                    }
                }
            }

            if (targetEnemy != null)
            {
                controller.ChangeState(new SharpExecutionState(controller, targetEnemy));
                return true;
            }
        }
        return false;
    }
}

public class SharpIdleState : SharpState
{
    public SharpIdleState(SharpController core) : base(core) { }

    public override void Enter()
    {
        controller.Rb.linearVelocity = Vector2.zero;
        controller.Anim.SetInteger("comboIndex", 0);
    }

    public override void Update()
    {
        if (TryExecutionAttack()) return;

        controller.HandleFacing();

        if (controller.InputVector.sqrMagnitude > 0.01f)
        {
            controller.ChangeState(new SharpMoveState(controller));
            return;
        }

        if (controller.AttackInput)
        {
            controller.ChangeState(new SharpAttackState(controller, 1));
            return;
        }

        if (controller.DashAttackInput && controller.dashSystem.IsReady)
        {
            controller.ChangeState(new SharpDashAttackState(controller, 1));
            return;
        }

        if (controller.SpecialInput && controller.specialSystem != null && controller.specialSystem.CanUseSpecial)
        {
            controller.ChangeState(new SharpSpecialState(controller));
            return;
        }
    }
}

public class SharpMoveState : SharpState
{
    public SharpMoveState(SharpController core) : base(core) { }

    public override void Enter() { }

    public override void FixedUpdate()
    {
        controller.Rb.linearVelocity = controller.InputVector * controller.Status.Data.moveSpeed * controller.Status.SpeedModifier;
        controller.HandleFacing();
    }

    public override void Update()
    {
        if (TryExecutionAttack()) return;

        if (controller.InputVector.sqrMagnitude < 0.01f)
        {
            controller.ChangeState(new SharpIdleState(controller));
            return;
        }

        if (controller.AttackInput)
        {
            controller.ChangeState(new SharpAttackState(controller, 1));
        }

        if (controller.DashAttackInput && controller.dashSystem.IsReady)
        {
            controller.ChangeState(new SharpDashAttackState(controller, 1));
            return;
        }

        if (controller.SpecialInput && controller.specialSystem != null && controller.specialSystem.CanUseSpecial)
        {
            controller.ChangeState(new SharpSpecialState(controller));
            return;
        }
    }

    public override void Exit()
    {

    }
}

public class SharpAttackState : SharpState
{
    private int _comboIndex;
    private float _timer;
    private bool _nextComboQueued = false;

    private bool _isHitboxActive = false;
    private bool _isAttackFinished = false;

    public void OnHitboxStart() { _isHitboxActive = true; }
    public void OnHitboxEnd() 
    { 
        _isHitboxActive = false; 
        if (controller != null) controller.SetSwordActive(false, 0); 
    }
    public void OnParryWindowEnd()
    {
        if (controller != null) controller.IsParryWindowActive = false;
    }
    public void OnAttackFinished() { _isAttackFinished = true; }

    public SharpAttackState(SharpController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        _timer = 0f;
        _isHitboxActive = false;
        _isAttackFinished = false;

        controller.Anim.ResetTrigger("Attack");

        controller.Anim.SetInteger("comboIndex", _comboIndex);
        controller.Anim.SetTrigger("Attack");

        if (controller.swingSound != null)
        {
            AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
            AudioManager.Instance.PlaySE(controller.swingSound);
        }

        _nextComboQueued = false;

        controller.IsParryWindowActive = true;

        Debug.Log($"Attack {_comboIndex} Start");
    }

    public override void FixedUpdate()
    {
        controller.Rb.linearVelocity = controller.InputVector * controller.Status.Data.moveSpeed * controller.Status.SpeedModifier;
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_isHitboxActive)
        {
            // コンボの段数が進むほどリスク（硬直時間）が増えるため、リターンとして後半の攻撃の威力を上げる
            int damage = controller.Status.Data.attackPower * _comboIndex;
            controller.SetSwordActive(true, damage);
        }
        else
        {
            controller.SetSwordActive(false, 0);
        }

        if (controller.AttackInput)
        {
            _nextComboQueued = true;
            Debug.Log("Next Combo Queued!");
        }

        // アニメーションイベントが何らかの理由（ヒットストップの干渉など）で呼ばれなかった場合、攻撃ステートから抜け出せなくなる進行不能バグを防ぐためのフェイルセーフ
        if (_isAttackFinished || _timer > 2.0f)
        {
            if (_nextComboQueued && _comboIndex < 2)
            {
                controller.ChangeState(new SharpAttackState(controller, _comboIndex + 1));
            }
            else
            {
                controller.ChangeState(new SharpIdleState(controller));
            }
        }
    }

    public override void Exit()
    {
        controller.SetSwordActive(false, 0); // 念のため判定OFF

        controller.IsParryWindowActive = false;
    }
}

public class SharpDashAttackState : SharpState
{
    private float _timer;
    private int _comboIndex;
    private bool _nextComboQueued;
    private bool _hasDashed;

    public SharpDashAttackState(SharpController core, int comboIndex) : base(core)
    {
        _comboIndex = comboIndex;
    }

    public override void Enter()
    {
        controller.dashSystem.TryConsumeCharge();

        _timer = 0f;
        _nextComboQueued = false;
        _hasDashed = false;

        controller.Status.SetInvincible(true);

        controller.Rb.linearVelocity = Vector2.zero;

        controller.Anim.SetInteger("comboIndex", _comboIndex);
        controller.Anim.SetTrigger("Attack");

        if (controller.dashSound != null)
        {
            AudioManager.Instance.Pitch(Random.Range(0.9f, 1.1f));
            AudioManager.Instance.PlaySE(controller.dashSound);
        }
    }

    public override void Update()
    {
        float startupTime = controller.dashSystem.beforeFreezeDuration;
        float activeTime = controller.dashSystem.dashDuration;
        float totalDuration = startupTime + activeTime;

        _timer += Time.deltaTime;

        if (controller.DashAttackInput)
        {
            _nextComboQueued = true;
        }

        if (_timer < startupTime)
        {
        }
        else if (_timer < totalDuration)
        {
            if (!_hasDashed)
            {
                StartDashMovement();
                _hasDashed = true;
            }

            // コンボの段数が進むほどリスク（硬直時間）が増えるため、リターンとして後半の攻撃の威力を上げる
            int damage = controller.Status.Data.attackPower * _comboIndex;
            controller.SetSwordActive(true, damage);
        }
        else
        {
            HandleStateEnd();
        }
    }

    private void StartDashMovement()
    {
        // ダッシュ中に敵や敵の弾に引っかかって移動距離が短くなる現象を防ぎ、確実な回避や裏回りを行えるようにするため
        if (controller.PlayerLayer != -1)
        {
            controller.IgnoreEnemyAndAttackLayer(true);
        }            

        Vector2 dashDir;

        if (controller.InputVector.sqrMagnitude > 0.01f)
        {
            dashDir = controller.InputVector.normalized;
            controller.HandleFacing();
        }
        else
        {
            dashDir = controller.GetFacingVector();
        }

        controller.Rb.linearVelocity = dashDir * controller.dashSystem.dashSpeed;

        Debug.Log($">> ダッシュ発動！ 方向:{dashDir}");
    }

    private void HandleStateEnd()
    {
        if (_comboIndex == 1)
        {
            if (_nextComboQueued && controller.dashSystem.IsReady)
            {
                controller.ChangeState(new SharpDashAttackState(controller, 2));
            }
            else
            {
                controller.ChangeState(new SharpFreezeState(controller));
            }
        }
        else
        {
            controller.ChangeState(new SharpFreezeState(controller));
        }
    }

    public override void Exit()
    {
        if (controller.PlayerLayer != -1)
        {
            controller.IgnoreEnemyAndAttackLayer(false);
        }

        controller.SetSwordActive(false, 0);

        controller.Status.SetInvincible(false);
    }
}

public class SharpFreezeState : SharpState
{
    private float _timer;

    public SharpFreezeState(SharpController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;

        controller.Rb.linearVelocity = Vector2.zero;

        Debug.Log("[Freeze] 硬直中...");

    }

    public override void Update()
    {
        _timer += Time.deltaTime;


        if (_timer >= controller.dashSystem.freezeDuration)
        {
            Debug.Log("[Freeze] 硬直解除 -> Idle");
            controller.ChangeState(new SharpIdleState(controller));
        }
    }
}

public class SharpSpecialState : SharpState
{
    private PlayerSpecialSystem _specialSystem;

    public SharpSpecialState(SharpController core) : base(core)
    {
        _specialSystem = core.GetComponent<PlayerSpecialSystem>();
    }

    public override void Enter()
    {
        controller.Rb.linearVelocity = Vector2.zero;

        if (_specialSystem != null)
        {
            ExecuteAndExit().Forget();
        }
        else
        {
            controller.ChangeState(new SharpIdleState(controller));
        }

        Debug.Log(">> Special Attack Start!");
    }

    private async UniTask ExecuteAndExit()
    {
        var token = controller.GetCancellationTokenOnDestroy();

        await _specialSystem.ExecuteSpecialAttack();

        if (token.IsCancellationRequested) return;

        controller.ChangeState(new SharpIdleState(controller));
    }

    public override void Update()
    {
    }

    public override void Exit()
    {
        controller.Rb.linearVelocity = Vector2.zero;
    }
}

public class SharpExecutionState : SharpState
{
    private S_EnemyBaseController _targetEnemy;
    private float _timer;
    private bool _hasReachedTarget;
    private bool _isAttackFinished;
    private Vector2 _startPos;
    private Vector2 _targetPos;
    
    private float _moveSpeed = 40f; // 高速移動スピード

    public SharpExecutionState(SharpController core, S_EnemyBaseController targetEnemy) : base(core)
    {
        _targetEnemy = targetEnemy;
    }

    public override void Enter()
    {
        _timer = 0f;
        _hasReachedTarget = false;
        _isAttackFinished = false;
        controller.Status.SetInvincible(true);
        controller.Rb.linearVelocity = Vector2.zero;

        if (controller.PlayerLayer != -1)
        {
            controller.IgnoreEnemyAndAttackLayer(true);
        }            
        
        _startPos = controller.transform.position;
        if (_targetEnemy != null)
        {
            _targetPos = _targetEnemy.transform.position;
            // ターゲットの少し手前を目標にする
            Vector2 dir = (_startPos - _targetPos).normalized;
            _targetPos += dir * 1.0f; // 1ユニット分手前
        }

        if (controller.executionTrail != null) controller.executionTrail.SetActive(true);

        controller.Anim.SetTrigger("ExecutionDash");
        AudioManager.Instance.PlaySE(controller.executionDashSound);

        controller.ShowTrail();
    }

    public override void FixedUpdate()
    {
        if (!_hasReachedTarget)
        {
            Vector2 currentPos = controller.Rb.position;
            Vector2 dir = (_targetPos - currentPos).normalized;
            float dist = Vector2.Distance(currentPos, _targetPos);
            
            // 目の前にたどり着いた判定
            if (dist < 0.5f || _timer > 0.5f) // フォールバックで0.5秒
            {
                OnReachedTarget();
            }
            else
            {
                controller.Rb.MovePosition(currentPos + dir * _moveSpeed * Time.fixedDeltaTime);
                controller.ForceFacing(dir); // 進行方向を向く
            }
        }
        else
        {
            controller.Rb.linearVelocity = Vector2.zero;
        }
    }

    private void OnReachedTarget()
    {
        if (_hasReachedTarget) return;
        _hasReachedTarget = true;
        _timer = 0f; // タイマーリセット
        
        controller.Rb.linearVelocity = Vector2.zero;

        if (controller.PlayerLayer != -1)
        {
            controller.IgnoreEnemyAndAttackLayer(false);
        }     

        if (controller.executionTrail != null) controller.executionTrail.SetActive(false);

        // 敵の方向を向く
        if (_targetEnemy != null)
        {
            Vector2 toEnemy = ((Vector2)_targetEnemy.transform.position - controller.Rb.position).normalized;
            controller.ForceFacing(toEnemy);
        }

        controller.Anim.SetTrigger("ExecutionAttack");
    }

    public void OnHitboxStart()
    {
        ExecuteDamage();
        _isAttackFinished = true; // 攻撃処理終了フラグ（ステートを抜ける準備）
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        // アニメーションイベントが設定されていない場合のフォールバック
        if (_hasReachedTarget && !_isAttackFinished && _timer > 1.0f)
        {
            ExecuteDamage();
            _isAttackFinished = true;
        }

        if (_isAttackFinished && _timer > 0.5f) // ダメージ発生後0.5秒でIdleへ
        {
            controller.ChangeState(new SharpIdleState(controller));
        }
    }

    private void ExecuteDamage()
    {            
        int damage = controller.Status.Data.attackPower * 4;
        float knockbackForce = 25f;
        
        int mask = LayerMask.GetMask("Enemy");
        Collider2D[] cols = Physics2D.OverlapCircleAll(controller.transform.position, 3.5f, mask);

        // プレイヤーの向きをFacingDirection(int)からVector2に変換（0=下,1=上,2=右,3=左）
        Vector2 playerFacing = controller.FacingDirection switch
        {
            1 => Vector2.up,
            2 => Vector2.right,
            3 => Vector2.left,
            _ => Vector2.down,
        };

        foreach (var col in cols)
        {
            // 前方120度以内の敵のみヒット（背後への誤ヒットを防ぐ）
            Vector2 toEnemy = ((Vector2)col.transform.position - (Vector2)controller.transform.position).normalized;
            float dot = Vector2.Dot(playerFacing, toEnemy);
            if (dot < -0.5f) continue; // 120度超 = Dot < cos(120°) = -0.5


            var enemy = col.GetComponentInParent<S_EnemyBaseController>();
            if (enemy != null && enemy.Status != null && enemy.gameObject.activeInHierarchy && !enemy.Status.IsInvincible)
            {
                if (CameraShake.Instance != null)
                    CameraShake.Instance.Shake(0.4f, 0.4f);
            
                if (controller.executionEffect != null)
                    EffectManager.Instance.PlayEffect(controller.executionEffect, enemy.transform.position, controller.executionEffSize);
            
                var enemyObj = enemy.gameObject;
                bool isCCSword = enemyObj.GetComponent<CC_SwordController>() != null;

                // CC_Swordはダウン状態等の兼ね合いから処刑を受けた時点で確定で死ぬようにする
                bool willDie = enemy.Status.CurrentLife <= damage || isCCSword;
                
                Vector2 dir = (enemy.transform.position - controller.transform.position).normalized;
                if (dir == Vector2.zero) dir = UnityEngine.Random.insideUnitCircle.normalized;
                
                if (willDie)
                {
                    bool wasManualDeath = enemy.Status.manualDeath;
                    
                    enemy.Status.manualDeath = true;
                    // 確定死の場合は即死ダメージを与える
                    enemy.Status.TakeDamage(isCCSword ? int.MaxValue : damage);
                    enemy.ApplyKnockback(dir * knockbackForce, 0.5f);
                    
                    var status = enemy.Status;
                    
                    // CC_SwordController はEnemyCarの子オブジェクトでObjectPoolManager管理外のため、
                    // Release()で強制SetActive(false)させてはいけない。HandleDeath→KnockbackState→TriggerSpinOut の独自死亡ルートに委ねる
                    
                    UniTask.Delay(System.TimeSpan.FromSeconds(0.5f)).ContinueWith(() => {
                        if (enemyObj != null && enemyObj.activeInHierarchy)
                        {
                            // Elite等ですでに手動死亡設定（消滅しない等）がされている場合は強制消滅や爆発をさせない
                            if (!wasManualDeath)
                            {
                                status.PlayDeathEffect();
                                if (BattleManager.Instance != null && status.rank == EnemyRank.Boss)
                                {
                                    BattleManager.Instance.GameClear(null, true);
                                }
                                if (!isCCSword)
                                {
                                    ObjectPoolManager.Instance.Release(enemyObj);
                                }
                            }
                        }
                    }).Forget();
                }
                else
                {
                    enemy.Status.TakeDamage(damage);
                    enemy.ApplyKnockback(dir * knockbackForce, 0.5f);
                    // ノックバック後、別のダウン/スタン状態（連続処刑を防ぐための特殊ステート）に数秒間遷移させる
                    enemy.ChangeState(new S_EnemyExecutionDownState(enemy, 1.0f));
                }
            }
        }
    }

    public override void Exit()
    {
        if (controller.executionTrail != null) controller.executionTrail.SetActive(false);
        controller.Status.SetInvincible(false);
        controller.HideTrail();
    }
}
