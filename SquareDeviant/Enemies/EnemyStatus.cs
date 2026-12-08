using UnityEngine;
using System;
using Cysharp.Threading.Tasks;
using Random = UnityEngine.Random;

public enum EnemyRank
{
    Mob,
    Elite,
    Boss
}

public class EnemyStatus : MonoBehaviour, IDamageable
{
    [Header("基本設定")]
    [SerializeField] private CharacterDataSO _data;
    public int CurrentLife { get; private set; }
    public CharacterDataSO Data => _data;
    [Header("AI設定")]
    public EnemyRank rank = EnemyRank.Mob;

    [Header("エフェクト設定")]
    [SerializeField] private EffectDataSO DeathEffect;
    [SerializeField] private float DeathEffectRadius = 1f;
    public float flashDuration = 0.1f;
    private Color _originalColor = Color.white;
    public Color OriginalColor => _originalColor;
    private SpriteRenderer _bodySprite;
    private System.Threading.CancellationTokenSource _flashCts;

    [Header("必殺技ゲージ設定（SharpステージOnly）")]
    [SerializeField] private float _maxSpecialGauge = 100f;
    private float _currentSpecialGauge = 0f;
    public bool IsSpecialReady => _currentSpecialGauge >= _maxSpecialGauge;
    [SerializeField] private float _gainOnHit = 10f;
    [SerializeField] private float _gainOnDamage = 5f;

    public int AdjustedMaxLife => Mathf.RoundToInt(Data.maxLife * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyHpMultiplier() : 1.0f));

    public int AdjustedAttackPower => Mathf.RoundToInt(Data.attackPower * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1.0f));

    public int GetScaledDamage(int baseDamage)
    {
        return Mathf.RoundToInt(baseDamage * (DifficultyManager.Instance != null ? DifficultyManager.Instance.GetEnemyDamageMultiplier() : 1.0f));
    }

    void Awake()
    {
        _bodySprite = GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        if (_data != null)
        {
            CurrentLife = AdjustedMaxLife;
        }
        else
        {
            Debug.LogError($"{gameObject.name}: CharacterDataSO がセットされていません！");
            CurrentLife = 100;
        }
    }

    void OnEnable()
    {
        _isDead = false;

        if (_bodySprite != null)
        {
            if (rank == EnemyRank.Mob)
            {
                _bodySprite.color = new Color32((byte)Random.Range(50, 255), (byte)Random.Range(50, 255), (byte)Random.Range(50, 255), 255);
                _originalColor = _bodySprite.color;
            }
            else
            {
                _originalColor = _bodySprite.color;
            }
        }

        if (_data != null)
        {
            CurrentLife = AdjustedMaxLife;
        }
    }

    void OnDisable()
    {
        _flashCts?.Cancel();
        _flashCts?.Dispose();
        _flashCts = null;

        if (_bodySprite != null)
        {
            Color c = _originalColor;
            c.a = _bodySprite.color.a;
            _bodySprite.color = c;
        }
    }

    public bool IsInvincible { get; set; } = false;
    private bool _isDead = false;

    public void TakeDamage(int damage)
    {
        if (IsInvincible || _isDead) return;

        CurrentLife -= damage;
        Debug.Log($"{gameObject.name} took {damage} damage. HP: {CurrentLife}");
        if (_bodySprite != null && gameObject.activeInHierarchy)
        {
            _flashCts?.Cancel();
            _flashCts?.Dispose();
            _flashCts = new System.Threading.CancellationTokenSource();
            var combinedToken = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(_flashCts.Token, this.GetCancellationTokenOnDestroy()).Token;
            DamagedSequence(combinedToken).Forget();
        }

        AddSpecialGauge(_gainOnDamage);

        if (CurrentLife <= 0) Die();
    }

    public void OnDamageDealt()
    {
        AddSpecialGauge(_gainOnHit);
    }

    public void AddSpecialGauge(float amount)
    {
        if (rank == EnemyRank.Mob) return;

        _currentSpecialGauge = Mathf.Clamp(_currentSpecialGauge + amount, 0, _maxSpecialGauge);
    }

    public void ConsumeSpecialGauge()
    {
        _currentSpecialGauge = 0f;
    }

    // ObjectPoolから再利用される際に呼ぶ
    public void ResetHp()
    {
        CurrentLife = AdjustedMaxLife;
    }

    private async UniTaskVoid DamagedSequence(System.Threading.CancellationToken token)
    {
        float duration = flashDuration;
        float halfDuration = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);

            // Mad本体のフェード処理を邪魔しないため、現在のAlpha値を維持する
            float currentAlpha = _bodySprite.color.a;

            Color startColor = new Color(_originalColor.r, _originalColor.g, _originalColor.b, currentAlpha);
            Color targetRed = new Color(1f, 0f, 0f, currentAlpha);

            _bodySprite.color = Color.Lerp(startColor, targetRed, t);

            await UniTask.NextFrame(token);
        }

        elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / halfDuration);

            float currentAlpha = _bodySprite.color.a;

            Color startRed = new Color(1f, 0f, 0f, currentAlpha);
            Color targetColor = new Color(_originalColor.r, _originalColor.g, _originalColor.b, currentAlpha);

            _bodySprite.color = Color.Lerp(startRed, targetColor, t);

            await UniTask.NextFrame(token);
        }

        Color finalColor = _originalColor;
        finalColor.a = _bodySprite.color.a;
        _bodySprite.color = finalColor;
    }

    public event Action OnDeath;
    public bool manualDeath = false;

    public void PlayDeathEffect()
    {
        if (DeathEffect == null) return;
        Vector3 pos = transform.position;
        Color color = _originalColor;
        bool isBossType = (rank == EnemyRank.Elite || rank == EnemyRank.Boss);
        GameObject effectObj = EffectManager.Instance.PlayEffect(DeathEffect, pos, DeathEffectRadius);
        if (effectObj != null)
        {
            var deathEffectCtrl = effectObj.GetComponent<DeathEffectController>();
            if (deathEffectCtrl != null)
            {
                deathEffectCtrl.PlayEffect(color, isBossType);
            }
        }
    }


    private void Die()
    {
        _isDead = true;
        OnDeath?.Invoke();

        if (!manualDeath)
        {
            Action playEffect = () => 
            {
                PlayDeathEffect();
            };

            if (BattleManager.Instance != null && rank == EnemyRank.Boss)
            {
                BattleManager.Instance.GameClear(playEffect, true);
            }
            else
            {
                playEffect();
            }

            ObjectPoolManager.Instance.Release(gameObject);
        }
        else
        {
            if (BattleManager.Instance != null && rank == EnemyRank.Boss)
            {
                BattleManager.Instance.GameClear(null, true);
            }
        }
    }
}
