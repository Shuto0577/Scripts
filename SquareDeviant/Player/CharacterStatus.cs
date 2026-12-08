using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using System;

// TODO : リファクタリング対象。処理が分散しすぎ+クラスメイト処理の不一致。
// ここでは内部パラメータに関する記述だけを行うようにする。
public class CharacterStatus : MonoBehaviour, IDamageable
{
    [Header("データ設定")]
    [SerializeField] private CharacterDataSO _data;

    [Header("UI設定")]
    [SerializeField] private Slider hpSlider;

    [Header("被ダメージ演出")]
    [SerializeField] private Image damageFlashImage;
    [SerializeField] private float damageFlashDuration = 0.3f;
    [SerializeField] private float damageFlashMaxAlpha = 0.4f;
    private System.Threading.CancellationTokenSource _damageFlashCts;

    [Header("操作異常")]
    [SerializeField] private AudioClip confuseSE;
    [SerializeField] private SpriteRenderer _spriteRenderer;
    [SerializeField] private Color confuseColor = Color.magenta; // プレイヤーに毒や混乱などの状態異常を直感的に伝達するための色指定
    [SerializeField] private float blinkInterval = 0.15f;

    [Header("死亡エフェクト")]
    [Tooltip("死亡エフェクトに使用する色の参照元SpriteRenderer。\n未設定の場合は上の _spriteRenderer を使用する。\n親オブジェクトではなく実際のキャラクター本体（一つ下の階層）のSpriteRendererをアサインする。")]
    [SerializeField] private SpriteRenderer _deathColorRenderer;
    public bool IsInputReversed { get; private set; } = false;
    private System.Threading.CancellationTokenSource _reverseInputCts;
    private Color _originalColor = Color.white;

    public int CurrentLife { get; private set; }
    public CharacterDataSO Data => _data;
    public bool IsInvincible { get; private set; }
    [SerializeField] bool useInvincible = false;
    public Vector2 externalVelocity = Vector2.zero;


    public float SpeedModifier { get; private set; } = 1.0f;
    private System.Threading.CancellationTokenSource _speedModCts;

    private int _normalLayer;
    private int _invincibleLayer;

    private void Awake()
    {
        _normalLayer = LayerMask.NameToLayer("Player");
        _invincibleLayer = LayerMask.NameToLayer("Invincible");
    }

    private void Start()
    {
        if (_spriteRenderer != null)
        {
            _originalColor = _spriteRenderer.color;
        }

        if (damageFlashImage != null)
        {
            Color c = damageFlashImage.color;
            c.a = 0f;
            damageFlashImage.color = c;
        }

        if (_data != null)
        {
            CurrentLife = _data.maxLife;

            if (hpSlider != null)
            {
                hpSlider.maxValue = _data.maxLife;
                hpSlider.value = CurrentLife;
            }
        }
        else
        {
            Debug.LogError("CharacterDataSOがセットされていません！");
        }
    }

    public void TakeDamage(int damage)
    {
        if (IsInvincible || CurrentLife <= 0) return;

        CurrentLife -= damage;

        if (hpSlider != null)
            hpSlider.value = CurrentLife;

        if (CameraShake.Instance != null)
            CameraShake.Instance.Shake(0.1f, 0.1f);

        if (damageFlashImage != null)
        {
            _damageFlashCts?.Cancel();
            _damageFlashCts?.Dispose();
            _damageFlashCts = new System.Threading.CancellationTokenSource();
            PlayDamageFlash(_damageFlashCts.Token).Forget();
        }

        if (CurrentLife <= 0)
        {
            Die();
        }
        else if (_data.invincibilityDuration > 0f)
        {
            // 初心者救済措置として、連続被弾による理不尽な即死を防ぐため、Easy時のみ無敵時間を付与する
            bool isEasy = DifficultyManager.Instance == null || DifficultyManager.Instance.CurrentDifficulty == DifficultyManager.DifficultyLevel.Easy;
            if (isEasy || useInvincible)
            {

                InvincibilityCoroutine(_data.invincibilityDuration).Forget();
            }
        }
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || CurrentLife <= 0) return;

        CurrentLife = Mathf.Min(CurrentLife + amount, _data.maxLife);
        Debug.Log($"{gameObject.name} healed {amount} HP. Current HP: {CurrentLife}");

        if (hpSlider != null)
            hpSlider.value = CurrentLife;
    }

    public System.Action OnDeath;

    private void Die()
    {
        OnDeath?.Invoke();

        if (BattleManager.Instance != null)
        {
            // 時間停止中にオブジェクトが破棄・非表示化されても、エフェクト再生に必要な座標や色状態をクロージャに保持させるためのキャプチャ
            Vector3 pos = transform.position;
            // _deathColorRenderer が設定されていればそちらを優先（子階層の実キャラ色）、未設定なら _spriteRenderer にフォールバック
            SpriteRenderer colorSource = (_deathColorRenderer != null) ? _deathColorRenderer : _spriteRenderer;
            Color color = (colorSource != null) ? colorSource.color : Color.white;

            Action playEffect = () =>
            {
                var effectObj = EffectManager.Instance.PlayEffect(
                    BattleManager.Instance.PlayerDeathEffect, pos);
                if (effectObj != null)
                {
                    var ctrl = effectObj.GetComponent<DeathEffectController>();
                    if (ctrl != null)
                    {
                        ctrl.PlayEffect(color, false); // プレイヤの死亡演出は標準の赤いエフェクトに統一し、敵エリート用の特殊演出と差別化するため
                    }
                }
            };

            BattleManager.Instance.OnPlayerDied(playEffect);
        }
    }

    public void SetInvincible(float duration)
    {
        if (duration <= 0) return;
        InvincibilityCoroutine(duration).Forget();
    }

    public void SetInvincible(bool isInvincible)
    {
        IsInvincible = isInvincible;
        gameObject.layer = isInvincible ? _invincibleLayer : _normalLayer;
    }


    private async UniTask InvincibilityCoroutine(float duration)
    {
        IsInvincible = true;
        gameObject.layer = _invincibleLayer;

        var ct = this.GetCancellationTokenOnDestroy();
        BlinkInvincibleRoutine(ct).Forget();

        bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: ct).SuppressCancellationThrow();
        if (isCanceled) return;
        IsInvincible = false;
        gameObject.layer = _normalLayer;
    }

    private async UniTaskVoid BlinkInvincibleRoutine(System.Threading.CancellationToken ct)
    {
        if (_spriteRenderer == null) return;

        try
        {
            bool isDark = false;
            // HDRマテリアルの仕様上、RGB値を下げることでブルーム（発光）効果を抑え、点滅時の視覚的なメリハリをつけるため
            Color darkColor = new Color(_originalColor.r * 0.2f, _originalColor.g * 0.2f, _originalColor.b * 0.2f, _originalColor.a * 0.5f);

            while (IsInvincible && !ct.IsCancellationRequested)
            {
                _spriteRenderer.color = isDark ? darkColor : _originalColor;
                isDark = !isDark;

                await UniTask.Delay(TimeSpan.FromSeconds(blinkInterval), cancellationToken: ct);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _originalColor;
            }
        }
    }

    public void SetSpeedModifier(float modifier)
    {
        _speedModCts?.Cancel();
        _speedModCts?.Dispose();
        _speedModCts = null;
        SpeedModifier = modifier;
    }

    public void ApplyExternalVelocity(Vector2 velocity)
    {
        externalVelocity = velocity;
    }
    public void ApplyInputReverse(float duration)
    {
        _reverseInputCts?.Cancel();
        _reverseInputCts?.Dispose();
        _reverseInputCts = null;

        IsInputReversed = true;

        AudioManager.Instance.PlaySE(confuseSE);

        if (duration <= 0f) return;

        _reverseInputCts = new System.Threading.CancellationTokenSource();
        InputReverseTimer(duration, _reverseInputCts.Token).Forget();
        BlinkRoutine(_reverseInputCts.Token).Forget();
    }


    private async UniTaskVoid BlinkRoutine(System.Threading.CancellationToken ct)
    {
        if (_spriteRenderer == null) return;

        try
        {
            bool isColored = false;
            while (IsInputReversed && !ct.IsCancellationRequested)
            {
                _spriteRenderer.color = isColored ? _originalColor : confuseColor;
                isColored = !isColored;

                await UniTask.Delay(System.TimeSpan.FromSeconds(blinkInterval), cancellationToken: ct);
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _originalColor;
            }
        }
    }

    private async UniTaskVoid InputReverseTimer(float duration, System.Threading.CancellationToken ct)
    {
        try
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(duration), cancellationToken: ct);
            IsInputReversed = false;
        }
        catch (System.OperationCanceledException) { }
    }

    private System.Threading.CancellationTokenSource _knockbackCts;

    public void ApplyKnockback(Vector2 force, float duration)
    {
        _knockbackCts?.Cancel();
        _knockbackCts?.Dispose();
        _knockbackCts = null;

        if (duration <= 0f)
        {
            externalVelocity = force;
            return;
        }

        _knockbackCts = new System.Threading.CancellationTokenSource();
        KnockbackRoutine(force, duration, _knockbackCts.Token).Forget();
    }

    private async UniTaskVoid KnockbackRoutine(Vector2 initialForce, float duration, System.Threading.CancellationToken ct)
    {
        try
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                // ノックバックの挙動を自然にするため、初速が大きく徐々に減速するEase-out quadを採用
                t = 1f - (1f - t) * (1f - t);
                externalVelocity = Vector2.Lerp(initialForce, Vector2.zero, t);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: ct);
            }
            externalVelocity = Vector2.zero;
        }
        catch (System.OperationCanceledException) { }
    }

    public void ApplySpeedModifier(float modifier, float duration)
    {
        _speedModCts?.Cancel();
        _speedModCts?.Dispose();
        _speedModCts = null;

        SpeedModifier = modifier;

        if (duration <= 0f) return;


        _speedModCts = new System.Threading.CancellationTokenSource();
        SpeedModifierTimer(duration, _speedModCts.Token).Forget();
    }

    private async UniTaskVoid SpeedModifierTimer(float duration, System.Threading.CancellationToken ct)
    {
        try
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(duration), cancellationToken: ct);
            SpeedModifier = 1.0f;
        }
        catch (System.OperationCanceledException) { // 別要因で上書きされた場合、古いタイマーによる状態復元を防ぐため
        }
    }

    private async UniTaskVoid PlayDamageFlash(System.Threading.CancellationToken ct)
    {
        if (damageFlashImage == null) return;
        try
        {
            Color c = damageFlashImage.color;
            float elapsed = 0f;
            while (elapsed < damageFlashDuration)
            {
                elapsed += Time.deltaTime;
                c.a = Mathf.Lerp(damageFlashMaxAlpha, 0f, elapsed / damageFlashDuration);
                damageFlashImage.color = c;
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: ct);
            }
            c.a = 0f;
            damageFlashImage.color = c;
        }
        catch (System.OperationCanceledException) { }
    }
}

