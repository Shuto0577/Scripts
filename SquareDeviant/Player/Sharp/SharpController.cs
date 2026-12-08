using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Cysharp.Threading.Tasks;
#if UNITY_EDITOR
using UnityEditor;
#endif

// TODO : リファクタリング対象。入力判定を別スクリプトで制御するようにする。
// ここでは入力を受け取るだけにする。
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CharacterStatus))]
public class SharpController : MonoBehaviour
{
    public CharacterStatus Status { get; private set; }
    public Rigidbody2D Rb { get; private set; }
    public Animator Anim { get; private set; }
    [SerializeField] private SwordHitbox _swordHitbox;
    public PlayerSpecialSystem specialSystem;
    public DashSlashSystem dashSystem;

    private PlayerInput _input;
    public Vector2 InputVector { get; private set; }
    public bool AttackInput { get; private set; }
    public bool DashAttackInput { get; private set; }

    [Header("サウンド")]
    public AudioClip swingSound;
    public AudioClip dashSound;

    [Header("回転制御")]
    [SerializeField] private Transform _swordPivot;

    [Header("パリィ 設定")]
    [SerializeField] private EffectDataSO _reflectEff;
    [SerializeField] private EffectDataSO _parryEff;
    // パリィ成功時の手応えを視覚的に表現し、連続攻撃を仕掛けてくる敵から安全な距離を確保するためのノックバック力
    [SerializeField] private float knockbackForce = 10f;
    [SerializeField] private float effectSize = 1.5f;

    public bool IsParryWindowActive { get; set; }
    // ゲームの難易度と爽快感のバランスを取るため、パリィ成功判定を前方の一定角度(0.5f=120度)に絞ることで、プレイヤーの正確な位置取りを促す
    public float parryAngleThreshold = 0.5f;

    private SharpState _currentState;
    public SharpState CurrentState => _currentState;

    public bool SpecialInput { get; private set; }
    public bool SubAction1Input { get; private set; }
    public bool SubAction2Input { get; private set; }

    [Header("アイテム")]
    public int healthPotionCount = 0;
    public int healAmount = 50;
    public EffectDataSO healEffect;

    [Header("アイテム UI")]
    [Tooltip("UI Canvas上のPotionアイコン用Image（インスペクタで指定）")]
    public Image[] potionImages;

    public void UpdatePotionUI()
    {
        if (potionImages == null) return;
        for (int i = 0; i < potionImages.Length; i++)
        {
            if (potionImages[i] != null)
            {
                // 所持数に応じてImageコンポーネントの有効/無効を切り替える
                potionImages[i].enabled = (i < healthPotionCount);
            }
        }
    }

    [Header("追撃（処刑）設定")]
    public float executionRange = 7.5f;
    [SerializeField] private GameObject executionUIPrefab;
    public AudioClip executionDashSound;
    public GameObject executionTrail;
    public EffectDataSO executionEffect;
    public float executionEffSize = 2.0f;

    private GameObject _currentExecutionUI;
    private S_EnemyBaseController _currentExecutionTarget;

    public int PlayerLayer { get; private set; } = -1;
    public int EnemyLayer { get; private set; } = -1;
    public int EnemyBulletLayer { get; private set; } = -1;
    public int EnemyMeleeLayer { get; private set; } = -1;

    private bool _isInputEnabled = true;
    public void SetInputEnabled(bool enabled)
    {
        _isInputEnabled = enabled;
        if (!enabled)
        {
            Rb.linearVelocity = Vector2.zero;
            InputVector = Vector2.zero;
            AttackInput = false;
            DashAttackInput = false;
            SpecialInput = false;
            SubAction1Input = false;
            SubAction2Input = false;
        }
    }

    public void Stun(float duration)
    {
        if (!_isInputEnabled) return;

        SetInputEnabled(false);

        UniTask.Delay(System.TimeSpan.FromSeconds(duration), cancellationToken: this.GetCancellationTokenOnDestroy())
            .ContinueWith(() => SetInputEnabled(true)).Forget();
    }

    void Awake()
    {
        Status = GetComponent<CharacterStatus>();
        Rb = GetComponent<Rigidbody2D>();
        Anim = GetComponentInChildren<Animator>();
        _input = GetComponent<PlayerInput>();
        if (specialSystem == null) specialSystem = GetComponent<PlayerSpecialSystem>();
        if (dashSystem == null) dashSystem = GetComponent<DashSlashSystem>();
    }

    void Start()
    {
        
        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.RegisterPlayerInput(_input);
        }

        ChangeState(new SharpIdleState(this));
        _swordHitbox.gameObject.SetActive(false);

        HideTrail();

        UpdatePotionUI();

        PlayerLayer = LayerMask.NameToLayer("Player");
        EnemyLayer = LayerMask.NameToLayer("Enemy");
        EnemyBulletLayer = LayerMask.NameToLayer("EnemyBullet");
        EnemyMeleeLayer = LayerMask.NameToLayer("EnemyMelee");
    }

    void Update()
    {
        if (GameMaster.Instance != null && GameMaster.Instance.CurrentState != GameMaster.GameState.Gameplay)
        {
            Rb.linearVelocity = Vector2.zero;
            return;
        }

        if (!_isInputEnabled)
        {
            InputVector = Vector2.zero;
            AttackInput = false;
            DashAttackInput = false;
            SpecialInput = false;
            SubAction1Input = false;
            SubAction2Input = false;
            _currentState?.Update();
            UpdateExecutionUI(); // 非表示にするための呼び出し
            return;
        }

        InputVector = _input.actions["Move"].ReadValue<Vector2>();
        if (Status != null && Status.IsInputReversed)
        {
            InputVector = -InputVector;
        }
        AttackInput = _input.actions["MainAttack"].WasPressedThisFrame();
        DashAttackInput = _input.actions["SubAttack"].WasPressedThisFrame();
        SpecialInput = _input.actions["Special"].WasPressedThisFrame();
        SubAction1Input = _input.actions["SubAction1"].WasPressedThisFrame();
        SubAction2Input = _input.actions["SubAction2"].WasPressedThisFrame();

        if (SubAction2Input && healthPotionCount > 0 && Status.CurrentLife < Status.Data.maxLife)
        {
            healthPotionCount--;
            UpdatePotionUI();
            Status.Heal(healAmount);
            EffectManager.Instance.PlayEffect(healEffect, transform, Vector3.zero, 2.5f);
        }

        _currentState?.Update();
        UpdateExecutionUI();
    }

    void FixedUpdate()
    {
        if (GameMaster.Instance != null && GameMaster.Instance.CurrentState != GameMaster.GameState.Gameplay)
            return;

        _currentState?.FixedUpdate();
    }

    private void OnDestroy()
    {
        // シーン遷移によって破棄された際、現在のステートのExit()は呼ばれないため、
        // Physics2D.IgnoreLayerCollision が true のまま次のシーンに持ち越されないよう確実にリセットする。
        if (PlayerLayer != -1)
        {
            IgnoreEnemyAndAttackLayer(false);
        }
    }

    public void ChangeState(SharpState newState)
    {
        _currentState?.Exit();
        _currentState = newState;
        _currentState.Enter();
    }


    public void SetSwordActive(bool isActive, int damage)
    {
        if (_swordHitbox != null)
        {
            _swordHitbox.SetDamage(damage);
            _swordHitbox.gameObject.SetActive(isActive);
        }
    }

    public void ShowTrail()
    {
        executionTrail?.SetActive(true);
    }

    public void HideTrail()
    {
        executionTrail?.SetActive(false);
    }

    private void UpdateExecutionUI()
    {
        if (executionUIPrefab == null) return;

        S_EnemyBaseController targetEnemy = null;

        if (_isInputEnabled)
        {
            int mask = LayerMask.GetMask("Enemy");
            Collider2D[] cols = Physics2D.OverlapCircleAll(transform.position, executionRange, mask);
            float minDist = float.MaxValue;

            foreach (var col in cols)
            {
                var enemy = col.GetComponentInParent<S_EnemyBaseController>();
                if (enemy != null && enemy.IsStunned)
                {
                    float dist = Vector2.Distance(transform.position, enemy.transform.position);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        targetEnemy = enemy;
                    }
                }
            }
        }

        if (targetEnemy != _currentExecutionTarget)
        {
            if (_currentExecutionUI != null)
            {
                ObjectPoolManager.Instance.Release(_currentExecutionUI);
                _currentExecutionUI = null;
            }

            _currentExecutionTarget = targetEnemy;

            if (_currentExecutionTarget != null)
            {
                _currentExecutionUI = ObjectPoolManager.Instance.GetObject(executionUIPrefab, _currentExecutionTarget.transform.position, Quaternion.identity);
                var uiController = _currentExecutionUI.GetComponent<ExecutionUI>();
                if (uiController != null)
                {
                    string keyName = "F";
                    if (_input != null && _input.actions != null)
                    {
                        var action = _input.actions["SubAction1"];
                        if (action != null)
                        {
                            keyName = $"[{action.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions)}]";
                        }
                    }
                    uiController.Setup(_currentExecutionTarget.transform, keyName);
                }
            }
        }
    }

    public int FacingDirection { get; private set; }

    // WebGL ではブラウザのショートカット(Ctrl+W 等)と衝突するため、キーを直接読まず SubAction1 の割り当てに従う
    private bool _isFacingLockPressed => _input != null && _input.actions["SubAction1"].IsPressed();

    public void HandleFacing()
    {
        Vector2 input = InputVector;

        if (input.sqrMagnitude < 0.01f && !_isFacingLockPressed) return;

        // 斜め入力時に意図しない上下向きになる誤操作を防ぐため、SubAction1 押下中は意図的に横向き(左右)を固定できる制約を設ける
        bool forceSide = _isFacingLockPressed;

        if (forceSide || Mathf.Abs(input.x) > Mathf.Abs(input.y))
        {
            if (input.x > 0) FacingDirection = 2;
            else if (input.x < 0) FacingDirection = 3;
            else if (forceSide) FacingDirection = (FacingDirection == 3) ? 3 : 2;
        }
        else
        {
            if (input.y > 0) FacingDirection = 1;
            else FacingDirection = 0;
        }

        ApplyRotation(input);
    }

    private void ApplyRotation(Vector2 dir)
    {
        if (_swordPivot == null) return;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle + 90f);
    }

    public void ForceFacing(Vector2 dir)
    {
        if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
        {
            if (dir.x > 0) FacingDirection = 2;
            else if (dir.x < 0) FacingDirection = 3;
        }
        else
        {
            if (dir.y > 0) FacingDirection = 1;
            else FacingDirection = 0;
        }

        ApplyRotation(dir);
    }

    public Vector2 GetFacingVector()
    {
        switch (FacingDirection)
        {
            case 0: return Vector2.down;
            case 1: return Vector2.up;
            case 2: return Vector2.right;
            case 3: return Vector2.left;
            default: return Vector2.down;
        }
    }

    public void OnDamageDealt()
    {
        if (specialSystem != null)
        {
            specialSystem.AddGauge(specialSystem.gainOnHit);
        }
    }

    // 被弾処理から呼び出される「全身パリィ判定」メソッド
    public bool TryParry(Vector2 attackerPos, GameObject attackerObject = null, bool isBullet = false, Vector2? secondaryPos = null)
    {
        if (!IsParryWindowActive) return false;

        Vector2 facingDir = GetFacingVector();

        Vector2 dir1 = attackerPos - (Vector2)transform.position;
        if (dir1.sqrMagnitude < 0.1f) dir1 = facingDir; // めり込み対策
        float dot1 = Vector2.Dot(facingDir, dir1.normalized);

        float dot2 = -1f;
        if (secondaryPos.HasValue)
        {
            Vector2 dir2 = secondaryPos.Value - (Vector2)transform.position;
            if (dir2.sqrMagnitude < 0.1f) dir2 = facingDir;
            dot2 = Vector2.Dot(facingDir, dir2.normalized);
        }

        // 敵本体の位置と攻撃判定（剣など）の位置がずれている場合でも、プレイヤーから見てより正面に近い方の角度を優先することで、直感的なパリィ成功率を高める
        float bestDot = Mathf.Max(dot1, dot2);

        if (bestDot >= parryAngleThreshold)
        {
            if (isBullet)
            {
                OnReflect(attackerObject);
                if (attackerObject != null)
                {
                    Rigidbody2D rb = attackerObject.GetComponent<Rigidbody2D>();
                    if (rb != null) rb.linearVelocity = -rb.linearVelocity;
                    var bullet = attackerObject.GetComponent<BulletBase>();
                    if (bullet != null) bullet.Reflect();
                }
            }
            else
            {
                OnParry(attackerObject);
            }
            return true;
        }

        Debug.Log("背後からの攻撃！パリィ失敗！");
        return false;
    }

    public void OnParry(GameObject target)
    {
        Debug.Log("Parry Success!");

        if (specialSystem != null) specialSystem.AddGauge(specialSystem.gainOnHit * 2);
        if (Status != null) Status.SetInvincible(0.5f);

        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.2f, 0.2f);
        EffectManager.Instance.PlayEffect(_parryEff, target.transform.position, effectSize);

        Vector2 facingDir = GetFacingVector();

        if (target != null)
        {
            S_EnemyBaseController enemy = target.GetComponentInParent<S_EnemyBaseController>();
            if (enemy != null)
            {
                enemy.OnParried(facingDir * knockbackForce);
            }
            else
            {
                Rigidbody2D targetRb = target.GetComponentInParent<Rigidbody2D>();
                if (targetRb != null)
                {
                    targetRb.linearVelocity = Vector2.zero;
                    targetRb.AddForce(facingDir * knockbackForce, ForceMode2D.Impulse);
                }
            }
        }
    }

    public void OnReflect(GameObject target)
    {
        EffectManager.Instance.PlayEffect(_reflectEff, target.transform.position, effectSize);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.15f, 0.15f);
        Debug.Log($"Reflected {target.name}!");
    }

    public void IgnoreEnemyAndAttackLayer(bool ignore)
    {
        if (EnemyLayer != -1) Physics2D.IgnoreLayerCollision(PlayerLayer, EnemyLayer, ignore);
        if (EnemyBulletLayer != -1) Physics2D.IgnoreLayerCollision(PlayerLayer, EnemyBulletLayer, ignore);
        if (EnemyMeleeLayer != -1) Physics2D.IgnoreLayerCollision(PlayerLayer, EnemyMeleeLayer, ignore);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;

        Vector3 pos = transform.position;
        Vector2 facingDir = GetFacingVector();

        // 内積(Dot)のしきい値から角度（ラジアン→度）を逆算
        // dot = cos(θ) なので、θ = acos(dot)
        float angleRad = Mathf.Acos(Mathf.Clamp(parryAngleThreshold, -1f, 1f));
        float halfAngle = angleRad * Mathf.Rad2Deg;

        float baseAngle = Mathf.Atan2(facingDir.y, facingDir.x) * Mathf.Rad2Deg;

        // 描画用の開始方向ベクトル（基準から左に半分ずらした位置）
        Vector3 startDir = Quaternion.Euler(0, 0, baseAngle - halfAngle) * Vector3.right;

        Color arcColor = IsParryWindowActive ? new Color(0f, 1f, 0f, 0.4f) : new Color(1f, 0f, 0f, 0.1f);
        Color wireColor = IsParryWindowActive ? Color.green : Color.red;

        float radius = 2.5f;

        Handles.color = arcColor;
        Handles.DrawSolidArc(pos, Vector3.forward, startDir, halfAngle * 2f, radius);

        Handles.color = wireColor;
        Handles.DrawWireArc(pos, Vector3.forward, startDir, halfAngle * 2f, radius);
        
        if (IsParryWindowActive)
        {
            GUIStyle style = new GUIStyle();
            style.normal.textColor = Color.green;
            style.fontSize = 18;
            style.fontStyle = FontStyle.Bold;
            Handles.Label(pos + Vector3.up * 1.5f, "PARRY ACTIVE!", style);
        }
    }
#endif

    public async UniTaskVoid DoHitStop(float duration)
    {
        float prevScale = Time.timeScale;
        if (prevScale == 0f) return;
        Time.timeScale = 0f;
        await UniTask.Delay(System.TimeSpan.FromSeconds(duration), ignoreTimeScale: true);
        Time.timeScale = prevScale;
    }

    public void AnimEvent_HitboxStart()
    {
        if (CurrentState is SharpAttackState attackState)
            attackState.OnHitboxStart();
        else if (CurrentState is SharpExecutionState execState)
        {
            DoHitStop(0.15f).Forget();
            execState.OnHitboxStart();
        }
    }

    public void AnimEvent_HitboxEnd()
    {
        if (CurrentState is SharpAttackState attackState)
        {
            attackState.OnHitboxEnd();
        }
    }

    public void AnimEvent_ParryWindowEnd()
    {
        if (CurrentState is SharpAttackState attackState)
        {
            attackState.OnParryWindowEnd();
        }
    }

    public void AnimEvent_AttackFinished()
    {
        if (CurrentState is SharpAttackState attackState)
        {
            attackState.OnAttackFinished();
        }
    }
}
