using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

/// <summary>
/// Builder S1 の巨大鉄球オブジェクト。
/// 画面左右どちらかを起点に、振り子運動で画面端から端まで一回スイングする。
/// プレイヤーの位置を通過するよう弧の最下点を狙う。
/// 当たったバリア（BarrierObject）を個別に破壊する（ClearAll は絶対しない）。
/// </summary>
public class BuilderIronBall : MonoBehaviour
{
    [Header("サイズ・速度")]
    [SerializeField] private float armLength = 12f;
    [SerializeField] private float swingDuration = 2.0f;

    [Header("ダメージ")]
    [SerializeField] private int playerDamage = 30;

    [Header("演出")]
    [SerializeField] private EffectDataSO hitEffect;

    public float ArmLength => armLength; // Controllerから参照したいため

    private float _playerHitCooldown = 0.5f;
    private float _lastPlayerHitTime = -100f;

    // 外部から呼ばれる スイング完了通知
    public System.Action OnSwingComplete;

    private CancellationTokenSource _cts;
    private LineRenderer _chainLr;

    private void Awake()
    {
        _chainLr = gameObject.AddComponent<LineRenderer>();
        _chainLr.startWidth = 0.08f;
        _chainLr.endWidth = 0.08f;
        _chainLr.material = new Material(Shader.Find("Sprites/Default"));
        _chainLr.startColor = new Color(0.4f, 0.4f, 0.4f);
        _chainLr.endColor = new Color(0.2f, 0.2f, 0.2f);
        _chainLr.enabled = false;
    }

    private void OnEnable()
    {
        _cts = new CancellationTokenSource();
        _lastPlayerHitTime = -100f;
    }

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        if (_chainLr != null) _chainLr.enabled = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") && Time.time >= _lastPlayerHitTime + _playerHitCooldown)
        {
            _lastPlayerHitTime = Time.time;
            var damageable = other.GetComponent<IDamageable>();
            if (damageable != null)
            {
                damageable.TakeDamage(Mathf.RoundToInt(playerDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1f)));
                if (hitEffect != null)
                    EffectManager.Instance.PlayEffect(hitEffect, other.transform.position, 1.0f);
            }
        }
        else if (other.CompareTag("Barrier"))
        {
            var barrier = other.GetComponent<BarrierObject>();
            if (barrier != null) barrier.TakeDamage(9999);
        }
    }

    public async UniTask SwingParams(float pivotX, float pivotY, float dynamicArmLength, float startAngle, float endAngle, CancellationToken token)
    {
        this.armLength = dynamicArmLength;

        float elapsed = 0f;
        if (_chainLr != null) _chainLr.enabled = true;

        while (elapsed < swingDuration && !token.IsCancellationRequested)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / swingDuration);

            float eased = Mathf.SmoothStep(0f, 1f, t);
            float angle = Mathf.Lerp(startAngle, endAngle, eased);

            float posX = pivotX + Mathf.Sin(angle) * armLength;
            float posY = pivotY - Mathf.Cos(angle) * armLength;

            transform.position = new Vector3(posX, posY, transform.position.z);

            // 支点から鉄球までの「鉄線」を描画する
            if (_chainLr != null)
            {
                _chainLr.SetPosition(0, new Vector3(pivotX, pivotY, 0));
                _chainLr.SetPosition(1, transform.position);
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (_chainLr != null) _chainLr.enabled = false;
        OnSwingComplete?.Invoke();
    }
}
