using UnityEngine;
using Random = UnityEngine.Random;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;
using System;

// TODO : リファクタリング対象。必殺の種類ごとにスクリプトを分けるようにする。
public class PlayerSpecialSystem : MonoBehaviour
{
    public enum SpecialType
    {
        SlashFlash,
        HyperBeam
    }

    [Header("ゲージ設定")]
    public SpecialType type = SpecialType.SlashFlash;
    public float maxGauge = 100f;
    public float currentGauge = 0f;
    [Tooltip("攻撃を当てた時の増加量")]
    public float gainOnHit = 5f;
    [Tooltip("ダメージを受けた時の増加量（多めに設定）")]
    public float gainOnDamage = 15f;

    [Header("UI")]
    [SerializeField] private Image gaugeImage;
    [SerializeField] private SkillGlowEffect specialGlowEffect;
    [SerializeField] private EffectDataSO specialChargedEffect;
    [SerializeField] private float chargedEffectRadius = 5f;
    private bool _isSpecialReady = false;
    public bool CanUseSpecial => currentGauge >= maxGauge;

    [Header("必殺技発動演出")]
    [SerializeField] private EffectDataSO specialStartEffect;
    [Tooltip("発動時に時間を止める（ヒットストップ）か")]
    [SerializeField] private bool useTimeStop = true;
    [Tooltip("演出の待機時間（秒）")]
    [SerializeField] private float startEffectWaitTime = 0.5f;
    [SerializeField] private float effectRadius = 7.5f;

    [Tooltip("画面を暗くするためのオブジェクト（SpriteRenderer等）")]
    [SerializeField] private GameObject darkOverlayObject;

    [Header("ビーム設定")]
    public GameObject beamPrefab;
    public Transform firePoint;
    public float beamDuration = 3.0f;

    [Header("スラッシュ設定")]
    public GameObject slashPrefab;
    public float dashSpeed = 30f;
    public float dashDuration = 0.3f;
    public int waves = 5;
    public int countPerWave = 3;
    public float intervalBetweenWaves = 0.15f;
    public float slashAttackRadius = 10f;
    public float returnDuration = 0.5f;
    [SerializeField] private AudioClip slashSound;


    public bool IsSpecialActive { get; private set; }

    private SharpController _controller;
    private Rigidbody2D _rb;
    private SpriteRenderer _sprite;
    private Collider2D _playerCol;
    private SpriteRenderer[] _allRenderers;


    private float _screenDiagonal;

    void Start()
    {
        TryGetComponent(out _controller);
        _sprite = GetComponentInChildren<SpriteRenderer>();
        _rb = GetComponent<Rigidbody2D>();
        _allRenderers = GetComponentsInChildren<SpriteRenderer>();
        _playerCol = GetComponent<Collider2D>();

        UpdateUI();


        Camera cam = Camera.main;
        if (cam != null)
        {
            _screenDiagonal = 10f;
        }
        else
        {
            _screenDiagonal = 20f;
        }

        if (specialGlowEffect != null) specialGlowEffect.SetReadyStatus(false);

        // 意図しない暗転を防ぐため、初期状態で暗転用オブジェクトを非表示化
        if (darkOverlayObject != null) darkOverlayObject.SetActive(false);
    }


    public void AddGauge(float amount)
    {
        if (IsSpecialActive) return;

        currentGauge = Mathf.Clamp(currentGauge + amount, 0, maxGauge);


        if (currentGauge >= maxGauge && !_isSpecialReady)
        {
            _isSpecialReady = true;
            if (specialGlowEffect != null) specialGlowEffect.PlayReadyEffect();
            if (specialChargedEffect != null) EffectManager.Instance.PlayEffect(specialChargedEffect, gaugeImage.gameObject.transform.position, chargedEffectRadius);
        }

        UpdateUI();
    }

    private void UpdateUI()
    {
        if (gaugeImage != null)
        {
            gaugeImage.fillAmount = currentGauge / maxGauge;
            gaugeImage.SetAllDirty();
        }
    }


    public async UniTask ExecuteSpecialAttack()
    {
        if (IsSpecialActive) return;

        try
        {
            IsSpecialActive = true;
            currentGauge = 0f;
            _isSpecialReady = false;
            if (specialGlowEffect != null) specialGlowEffect.SetReadyStatus(false);

            UpdateUI();

            Debug.Log($"[{gameObject.name}] ゲージリセット後: {currentGauge} / UI更新完了");


            if (specialStartEffect != null)
            {
                EffectManager.Instance.PlayEffect(specialStartEffect, transform.position, effectRadius);
            }

            if (startEffectWaitTime > 0f)
            {
                if (useTimeStop)
                {

                    if (darkOverlayObject != null) darkOverlayObject.SetActive(true);


                    float originalTimeScale = Time.timeScale;
                    Time.timeScale = 0f;

                    try
                    {
                        // 演出中はTimeScaleが0になるため、実時間ベースで待機時間を計測する
                        await UniTask.Delay(TimeSpan.FromSeconds(startEffectWaitTime), ignoreTimeScale: true, cancellationToken: this.GetCancellationTokenOnDestroy());
                    }
                    finally
                    {

                        Time.timeScale = originalTimeScale;


                        if (darkOverlayObject != null) darkOverlayObject.SetActive(false);
                    }
                }
                else
                {

                    await UniTask.Delay(TimeSpan.FromSeconds(startEffectWaitTime), cancellationToken: this.GetCancellationTokenOnDestroy());
                }
            }


            if (type == SpecialType.SlashFlash)
            {
                await SlashRoutine();
            }
            else if (type == SpecialType.HyperBeam)
            {
                await BeamRoutine();
            }
        }
        catch (OperationCanceledException)
        {

        }
        finally
        {
            IsSpecialActive = false;
        }
    }


    private async UniTask SlashRoutine()
    {
        if (_controller == null)
        {
            Debug.LogError("SlashFlashはSharpController専用です！");
            return;
        }

        Vector3 startPos = transform.position;
        SetInvincible(true);

        float timer = 0f;
        Vector2 dashDir = _controller.InputVector.sqrMagnitude > 0.01f
            ? _controller.InputVector.normalized
            : _controller.GetFacingVector();

        FadeAlpha(1f, 0f, dashDuration).Forget();

        while (timer < dashDuration)
        {
            _controller.Rb.linearVelocity = dashDir * dashSpeed;
            timer += Time.deltaTime;
            await UniTask.Yield(this.GetCancellationTokenOnDestroy());
        }

        _controller.Rb.linearVelocity = Vector2.zero;
        SetAlpha(0f);

        await UniTask.Delay(TimeSpan.FromSeconds(1.0f), cancellationToken: this.GetCancellationTokenOnDestroy());

        for (int w = 0; w < waves; w++)
        {
            AudioManager.Instance.Pitch(Random.Range(1.0f, 1.3f));
            AudioManager.Instance.PlaySE(slashSound, 0.6f);

            for (int i = 0; i < countPerWave; i++) SpawnSlash();
            await UniTask.Delay(TimeSpan.FromSeconds(intervalBetweenWaves), cancellationToken: this.GetCancellationTokenOnDestroy());
        }
        await UniTask.Delay(TimeSpan.FromSeconds(0.5f), cancellationToken: this.GetCancellationTokenOnDestroy());

        FadeAlpha(0f, 1f, returnDuration).Forget();

        Vector3 currentPos = transform.position;
        float moveTimer = 0f;

        while (moveTimer < returnDuration)
        {
            float t = moveTimer / returnDuration;
            t = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(currentPos, startPos, t);
            moveTimer += Time.deltaTime;
            await UniTask.Yield(this.GetCancellationTokenOnDestroy());
        }
        transform.position = startPos;

        SetAlpha(1f);
        SetInvincible(false);
    }


    private async UniTask BeamRoutine()
    {
        Vector3 spawnPos = (firePoint != null) ? firePoint.position : transform.position;
        Quaternion beamRot = (firePoint != null) ? firePoint.rotation : transform.rotation;

        GameObject beamObj = Instantiate(beamPrefab, spawnPos, beamRot, this.transform);

        HyperBeam hyperBeam = beamObj.GetComponent<HyperBeam>();
        if (hyperBeam != null)
        {
            var shakeCts = new System.Threading.CancellationTokenSource();
            ShakeCameraTask(beamDuration, shakeCts.Token).Forget();

            try
            {
                await hyperBeam.ExecuteBeam(beamDuration);
            }
            finally
            {
                shakeCts.Cancel();
                shakeCts.Dispose();
            }
        }
        else
        {
            Destroy(beamObj);
        }
    }

    private async UniTaskVoid ShakeCameraTask(float duration, System.Threading.CancellationToken token)
    {
        float elapsed = 0f;
        while (elapsed < duration && !token.IsCancellationRequested)
        {
            if (CameraShake.Instance != null && Time.frameCount % 5 == 0)
            {
                CameraShake.Instance.Shake(0.1f, 0.1f);
            }
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
    }


    private void SpawnSlash()
    {
        Vector3 center = Camera.main.transform.position; center.z = 0;
        Vector3 randomPos = center + (Vector3)Random.insideUnitCircle * slashAttackRadius;
        Quaternion randomRot = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        Vector3 randomScale = new Vector3(Random.Range(1f, 3.5f), _screenDiagonal, 1f);

        GameObject slash = ObjectPoolManager.Instance.GetObject(slashPrefab, randomPos, randomRot);
        slash.transform.localScale = randomScale;
    }

    private void SetInvincible(bool isInvincible)
    {
        if (_playerCol != null) _playerCol.enabled = !isInvincible;
    }

    private async UniTask FadeAlpha(float startAlpha, float endAlpha, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float currentAlpha = Mathf.Lerp(startAlpha, endAlpha, t);
            SetAlpha(currentAlpha);
            elapsed += Time.deltaTime;
            await UniTask.Yield(this.GetCancellationTokenOnDestroy());
        }
        SetAlpha(endAlpha);
    }

    private void SetAlpha(float alpha)
    {
        if (_allRenderers != null)
        {
            foreach (var sr in _allRenderers)
            {
                if (sr != null)
                {
                    Color c = sr.color;
                    c.a = alpha;
                    sr.color = c;
                }
            }
        }
    }
}
