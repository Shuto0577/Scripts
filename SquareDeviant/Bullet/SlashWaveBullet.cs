using UnityEngine;
using Cysharp.Threading.Tasks;

public class SlashWaveBullet : BulletBase
{
    [Header("波動設定")]
    public float homingDuration = 1.0f;
    public float homingStrength = 5.0f;
    public float straightDurationBeforeSplit = 0.5f;
    public int splitCount = 4;
    public float reduceScaleAmount = 0.7f;
    public float speedMultiplierAfterSplit = 1.5f;
    public float speed = 10.0f;
    [Header("生成設定")]
    public int generation = 0;
    public int maxGenerations = 2;

    private Transform _target;
    private float _timer;
    private bool _hasSplit = false;

    private enum WaveState { Homing, Straight, Splitting }

    [Header("ビジュアル")]
    public GameObject splitEffectPrefab;
    public EffectDataSO deactivateEffect;

    protected override void OnDisable()
    {
        base.OnDisable();
        if (deactivateEffect != null && EffectManager.Instance != null && gameObject.scene.isLoaded)
        {
            EffectManager.Instance.PlayEffect(deactivateEffect, transform.position, 1f);
        }
    }

    public void Initialize(Transform target, int currentGeneration, int maxGen)
    {
        _target = target;
        generation = currentGeneration;
        maxGenerations = maxGen;
        _hasSplit = false;

        // 分裂を繰り返すごとに視覚的な威圧感と当たり判定を縮小し、画面全体の視認性低下（弾幕の飽和）を防ぐ。
        if (generation > 0)
        {
            float scale = Mathf.Pow(reduceScaleAmount, generation);
            transform.localScale = Vector3.one * scale;
        }

        FireSequence().Forget();
    }

    private async UniTaskVoid FireSequence()
    {
        var token = this.GetCancellationTokenOnDestroy();

        // 生成直後にいきなりホーミングを開始すると自機に即座に当たる理不尽な軌道になりやすいため、一定時間の直進フェーズを挟む。
        _timer = 0f;
        while (_timer < straightDurationBeforeSplit)
        {
            if (this == null || !gameObject.activeSelf) return;

            _timer += Time.deltaTime;
            rb.linearVelocity = transform.right * speed;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        
        _timer = 0f;
        while (_timer < homingDuration)
        {
            if (this == null || !gameObject.activeSelf) return;

            _timer += Time.deltaTime;
            
            if (_target != null)
            {
                Vector2 targetDir = (_target.position - transform.position).normalized;
                float angle = Mathf.Atan2(targetDir.y, targetDir.x) * Mathf.Rad2Deg;
                Quaternion targetRot = Quaternion.Euler(0, 0, angle);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, homingStrength * Time.deltaTime);
            }
            
            rb.linearVelocity = transform.right * speed;

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        _timer = 0f;
        while (_timer < straightDurationBeforeSplit)
        {
            if (this == null || !gameObject.activeSelf) return;

            _timer += Time.deltaTime;
            rb.linearVelocity = transform.right * speed;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        if (this != null && gameObject.activeSelf && generation < maxGenerations)
        {
            Split();
        }
    }

    private void Split()
    {
        if (_hasSplit) return;
        _hasSplit = true;

        if (splitEffectPrefab != null)
        {
            ObjectPoolManager.Instance.GetObject(splitEffectPrefab, transform.position, Quaternion.identity);
        }

        for (int i = 0; i < splitCount; i++)
        {
            float angleOffset = (i == 0) ? 90f : -90f; 
            Quaternion rot = transform.rotation * Quaternion.Euler(0, 0, angleOffset);
            
            GameObject clone = Instantiate(gameObject, transform.position, rot);
            SlashWaveBullet wave = clone.GetComponent<SlashWaveBullet>();
            if (wave != null)
            {
                wave.speed = speed * speedMultiplierAfterSplit;
                wave.Initialize(_target, generation + 1, maxGenerations);
            }
        }

        Destroy(gameObject);
    }
}
