using UnityEngine;
using UnityEngine.InputSystem;
using Cysharp.Threading.Tasks;

// TODO : リファクタリング対象。入力判定を別スクリプトで制御するようにする。
// ここでは入力を受け取るだけにする。
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CharacterStatus))]
public class RifleistController : MonoBehaviour
{
    public PlayerSpecialSystem specialSystem;

    [Header("弾の設定")]
    [SerializeField] private GameObject _straightBulletPrefab;
    [SerializeField] private GameObject _wideBulletPrefab;
    [SerializeField] private GameObject _barrierBreakerPrefab;
    [SerializeField] private GameObject _reflector;
    [SerializeField] private Transform _firePoint;
    [SerializeField] private float fireRate = 0.1f;
    [SerializeField] private int _straightShotDamage = 5;
    [SerializeField] private float _straightShotSpeed = 40f;
    [SerializeField] private int _wideShotDamage = 10;
    [SerializeField] private float _wideShotSpeed = 40f;

    private Rigidbody2D _rb;
    private CharacterStatus _status;
    private float minX, maxX, minY, maxY;

    [Header("EffectData")]
    [SerializeField] private EffectDataSO healEffect;

    [Header("UI設定：Barrier Breaker")]
    [SerializeField] private UnityEngine.UI.Image bbCooldownUI;
    [SerializeField] private SkillGlowEffect bbGlowEffect;
    [SerializeField] private float barrierBreakerCooldown = 5f;
    [SerializeField] private AudioClip bbChargedSE;

    [Header("UI設定：Wide Shot")]
    [SerializeField] private UnityEngine.UI.Image wideShotCooldownOverlay;
    [SerializeField] private SkillGlowEffect wideShotGlowEffect;
    [SerializeField] private float wideShotCooldown = 3f;
    [SerializeField] private AudioClip wShotChargedSE;

    [HideInInspector] public bool isGenerated = false;

    [Header("Sound")]
    [SerializeField] private AudioClip sShotSE;
    [SerializeField] private AudioClip wShotSE;
    [SerializeField] private AudioClip BBGenerateSE;

    private InputAction moveAction;
    private InputAction S_shot;
    private InputAction W_shot;
    private InputAction generateBB;
    private InputAction special;
    private InputAction changeAngle;
    private Vector2 input;

    private float nextFireTime = 0f;
    private float nextWideFireTime = 0f;
    private float nextBarrierBreakerTime = 0f;
    private float nextWideShotTime = 0f;
    private bool _isBbReady = true;
    private bool _isWideShotReady = true;
    private bool isSpecialActive = false;

    void Start()
    {
        _rb = GetComponent<Rigidbody2D>();
        _status = GetComponent<CharacterStatus>();
        if (specialSystem == null) specialSystem = GetComponent<PlayerSpecialSystem>();

        var playerInput = GetComponent<PlayerInput>();
        if (GameMaster.Instance != null)
        {
            GameMaster.Instance.RegisterPlayerInput(playerInput);
        }

        moveAction = playerInput.actions["Move"];
        S_shot = playerInput.actions["MainAttack"];
        W_shot = playerInput.actions["SubAttack"];
        generateBB = playerInput.actions["SubAction1"];
        changeAngle = playerInput.actions["SubAction2"];
        special = playerInput.actions["Special"];

        if (_reflector != null)
        {
            var col = _reflector.GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true; // 壁抜け防止＆物理衝突回避のためTriggerにする
            _reflector.SetActive(false);
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            float z = -cam.transform.position.z;
            float marginRatio = 1f / 4.284f;

            Vector3 leftBottom = cam.ViewportToWorldPoint(new Vector3(marginRatio, 0f, z));
            Vector3 rightTop = cam.ViewportToWorldPoint(new Vector3(1f - marginRatio, 1f, z));

            minX = leftBottom.x;
            maxX = rightTop.x;
            minY = leftBottom.y;
            maxY = rightTop.y;
        }

        if (bbGlowEffect != null) bbGlowEffect.SetReadyStatus(true);
        if (wideShotGlowEffect != null) wideShotGlowEffect.SetReadyStatus(true);
    }

    void Update()
    {
        UpdateUI();

        input = moveAction.ReadValue<Vector2>();
        if (_status != null && _status.IsInputReversed)
        {
            input = -input;
        }

        if (S_shot.IsPressed() && Time.time >= nextFireTime && !isSpecialActive)
        {
            FireStraightShot();
            nextFireTime = Time.time + fireRate;
        }

        if (W_shot.WasPressedThisFrame() && Time.time >= nextWideFireTime && !isSpecialActive)
        {
            FireWideShot();
            nextWideFireTime = Time.time + wideShotCooldown;
        }

        if (generateBB.WasPressedThisFrame())
        {
            GenerateBarrierBreaker();
        }

        if (changeAngle.WasPressedThisFrame() && !isSpecialActive)
        {
            ChangeAngle();
        }

        if (special.WasPressedThisFrame())
        {
            if (specialSystem != null && specialSystem.CanUseSpecial)
            {
                ExecuteSpecial().Forget();
                return;
            }
        }
    }

    void FixedUpdate()
    {
        Move();
    }

    private void Move()
    {
        float speed = _status.Data.moveSpeed * _status.SpeedModifier;

        _rb.linearVelocity = (input * speed) + _status.externalVelocity;
    }

    void LateUpdate()
    {
        Vector3 pos = transform.position;

        pos.x = Mathf.Clamp(pos.x, minX, maxX);
        pos.y = Mathf.Clamp(pos.y, minY, maxY);

        transform.position = pos;
    }

    private void FireStraightShot()
    {
        AudioManager.Instance.PlaySE(sShotSE);
        BulletPattern.FireLine(
            _straightBulletPrefab,
            _firePoint.position,
            1,
            _firePoint.up,
            _straightShotSpeed,
            0f,
            _straightShotDamage
        );
    }

    private void FireWideShot()
    {
        AudioManager.Instance.PlaySE(wShotSE);

        BulletPattern.FireFan(
            _wideBulletPrefab,
            _firePoint.position,
            _firePoint.up,
            8,
            60f,
            _wideShotSpeed,
            _wideShotDamage
        );

        nextWideShotTime = Time.time + wideShotCooldown;
    }

    public void GenerateBarrierBreaker()
    {
        if (isGenerated) return;
        if (Time.time < nextBarrierBreakerTime) return;

        if (BBGenerateSE != null) AudioManager.Instance.PlaySE(BBGenerateSE);

        if (_reflector != null)
        {
            _reflector.SetActive(true);
        }

        if (_barrierBreakerPrefab != null)
        {
            GameObject obj = Instantiate(_barrierBreakerPrefab, transform.position, Quaternion.identity);

            // 生成直後にプレイヤー自身と衝突し即座に消滅・被弾する不具合を防ぐため衝突判定を除外
            var myCol = GetComponent<Collider2D>();
            var bbCol = obj.GetComponent<Collider2D>();
            if (myCol != null && bbCol != null)
            {
                Physics2D.IgnoreCollision(myCol, bbCol);
            }

            var controller = obj.GetComponent<BarrierBreakerController>();
            if (controller != null)
            {
                controller.Initialize(gameObject, false);
            }
            isGenerated = true;
        }
    }

    private async UniTaskVoid ExecuteSpecial()
    {
        isSpecialActive = true;

        // ビームの射線が画面上部に固定される仕様に基づき、発射角度を強制リセットする
        transform.rotation = Quaternion.identity;

        await specialSystem.ExecuteSpecialAttack();

        isSpecialActive = false;
    }

    private void ChangeAngle()
    {
        transform.rotation = Quaternion.Euler(0, 0, transform.rotation.eulerAngles.z - 90f);
    }

    public void HealPlayer(int amount)
    {
        EffectManager.Instance.PlayEffect(healEffect, transform, Vector3.zero, 2.5f);
        if (_status != null) _status.Heal(amount);
    }

    public void OnBarrierBreakerDestroyed()
    {
        isGenerated = false;
        nextBarrierBreakerTime = Time.time + barrierBreakerCooldown;

        if (_reflector != null)
        {
            _reflector.SetActive(false);
        }
    }

    private void UpdateUI()
    {
        if (bbCooldownUI != null)
        {
            if (Time.time < nextBarrierBreakerTime)
            {
                bbCooldownUI.fillAmount = 1f - ((nextBarrierBreakerTime - Time.time) / barrierBreakerCooldown);
                _isBbReady = false;
                if (bbGlowEffect != null) bbGlowEffect.SetReadyStatus(false);
            }
            else
            {
                bbCooldownUI.fillAmount = 1f;
                if (!_isBbReady)
                {
                    _isBbReady = true;
                    if (bbGlowEffect != null) bbGlowEffect.PlayReadyEffect();
                    AudioManager.Instance.PlaySE(bbChargedSE);
                }
            }
        }

        if (wideShotCooldownOverlay != null)
        {
            if (Time.time < nextWideShotTime)
            {
                wideShotCooldownOverlay.fillAmount = 1f - ((nextWideShotTime - Time.time) / wideShotCooldown);
                _isWideShotReady = false;
                if (wideShotGlowEffect != null) wideShotGlowEffect.SetReadyStatus(false);
            }
            else
            {
                wideShotCooldownOverlay.fillAmount = 1f;
                if (!_isWideShotReady)
                {
                    _isWideShotReady = true;
                    if (wideShotGlowEffect != null) wideShotGlowEffect.PlayReadyEffect();
                    AudioManager.Instance.PlaySE(wShotChargedSE);
                }
            }
        }
    }
}