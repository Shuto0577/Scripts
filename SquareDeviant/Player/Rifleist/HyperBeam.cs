using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(LineRenderer), typeof(BoxCollider2D))]
public class HyperBeam : MonoBehaviour
{
    [Header("ビーム演出設定")]
    [SerializeField] private float initialWidth = 0.5f;
    [SerializeField] private float initialKeepTime = 0.4f;
    [SerializeField] private float maxWidth = 3.0f;
    [SerializeField] private float maxLength = 30f;
    [SerializeField] private float growTime = 0.15f;      // 細い状態から一気に太くなる時間
    [SerializeField] private float shrinkTime = 0.5f;

    [Header("ダメージ設定")]
    [SerializeField] private int damagePerTick = 10;
    [SerializeField] private float damageInterval = 0.1f;

    [Header("エフェクト（任意）")]
    [SerializeField] private ParticleSystem muzzleGlow;
    [SerializeField] private ParticleSystem muzzleSparks;
    [SerializeField] private ParticleSystem orbitEffect;
    [SerializeField] private EffectDataSO hitEffect;

    [Header("SE")]
    [SerializeField] private AudioSource beamAudioSource;
    [SerializeField] private AudioClip beamStartSound;
    [SerializeField] private AudioClip beamSound;
    [SerializeField] private AudioClip beamLoopSound;

    private LineRenderer _lr;
    private BoxCollider2D _col;
    private List<IDamageable> _targetsInside = new List<IDamageable>();
    public bool isEnemy = false;
    private float _timer = 0f;
    private bool _isActive = false;

    public void SetOwner(bool isEnemy)
    {
        this.isEnemy = isEnemy;
    }

    private float _initialGlowSize;
    private float _initialSparksSize;
    private Vector3 _initialOrbitScale;

    private System.Threading.CancellationTokenSource _beamCts;

    private void Awake()
    {
        _lr = GetComponent<LineRenderer>();
        _lr.useWorldSpace = false;

        _col = GetComponent<BoxCollider2D>();
        _col.isTrigger = true;

        if (muzzleGlow != null) _initialGlowSize = muzzleGlow.main.startSizeMultiplier;
        if (muzzleSparks != null) _initialSparksSize = muzzleSparks.main.startSizeMultiplier;
        if (orbitEffect != null)
        {
            _initialOrbitScale = orbitEffect.transform.localScale;
        }

        UpdateBeamState(0f);
    }

    private void OnEnable()
    {
        _beamCts?.Cancel();
        _beamCts?.Dispose();
        _beamCts = new System.Threading.CancellationTokenSource();
    }

    private void OnDisable()
    {
        _beamCts?.Cancel();
        _beamCts?.Dispose();
        _beamCts = null;
    }

    public async UniTask ExecuteBeam(float duration)
    {
        var token = _beamCts != null ? _beamCts.Token : this.GetCancellationTokenOnDestroy();

        _isActive = true;
        _targetsInside.Clear();

        _lr.positionCount = 2;
        _lr.SetPosition(0, new Vector3(0f, 4f, 0f));
        _lr.SetPosition(1, Vector3.up * maxLength);

        float elapsed = 0f;
        float thinGrowTime = 0.1f;
        if (beamAudioSource != null && beamStartSound != null)
        {
            beamAudioSource.volume = 1f;
            beamAudioSource.PlayOneShot(beamStartSound);
        }
        while (elapsed < thinGrowTime)
        {
            elapsed += Time.deltaTime;
            float w = Mathf.Lerp(0f, initialWidth, elapsed / thinGrowTime);
            UpdateBeamState(w);
            await UniTask.Yield(token);
        }
        UpdateBeamState(initialWidth);

        elapsed = 0f;
        while (elapsed < initialKeepTime)
        {
            elapsed += Time.deltaTime;
            await UniTask.Yield(token);
        }

        elapsed = 0f;
        if (beamAudioSource != null && beamLoopSound != null)
        {
            beamAudioSource.clip = beamLoopSound;
            beamAudioSource.loop = true;
            beamAudioSource.Play();
        }
        if (beamAudioSource != null)
        {
            if (beamSound != null) beamAudioSource.PlayOneShot(beamSound);
        }
        while (elapsed < growTime)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / growTime;
            float w = Mathf.Lerp(initialWidth, maxWidth, t * t);
            UpdateBeamState(w);
            ProcessBeamLogic();
            await UniTask.Yield(token);
        }
        UpdateBeamState(maxWidth);

        float remainDuration = duration - (thinGrowTime + initialKeepTime + growTime);
        if (remainDuration < 0f) remainDuration = 0f;

        elapsed = 0f;
        while (elapsed < remainDuration)
        {
            elapsed += Time.deltaTime;
            ProcessBeamLogic();
            await UniTask.Yield(token);
        }

        _isActive = false;

        elapsed = 0f;
        while (elapsed < shrinkTime)
        {
            elapsed += Time.deltaTime;
            float w = Mathf.Lerp(maxWidth, 0f, elapsed / shrinkTime);
            UpdateBeamState(w);
            await UniTask.Yield(token);
        }
        UpdateBeamState(0f);

        if (muzzleGlow != null) muzzleGlow.Stop();
        if (muzzleSparks != null) muzzleSparks.Stop();
        if (orbitEffect != null) orbitEffect.Stop();

        if (beamAudioSource != null)
        {
            beamAudioSource.Stop();
        }

        // 最後のDelayは例外抑制をしておく(破壊処理に移行するため)
        await UniTask.Delay(System.TimeSpan.FromSeconds(0.2f), cancellationToken: token).SuppressCancellationThrow();

        Destroy(gameObject);
    }

    private void UpdateBeamState(float w)
    {
        _lr.startWidth = w;
        _lr.endWidth = w;

        _col.size = new Vector2(w * 3f, maxLength);
        _col.offset = new Vector2(0, maxLength / 2f);

        if (w <= 0.001f)
        {
            if (muzzleGlow != null)
            {
                var mainGlow = muzzleGlow.main;
                mainGlow.startSizeMultiplier = 0f;
            }
            if (muzzleSparks != null)
            {
                var mainSparks = muzzleSparks.main;
                mainSparks.startSizeMultiplier = 0f;
            }
            if (orbitEffect != null)
            {
                // 見た目の破綻を防ぐため、進行方向(Y軸)のスケールは維持する
                orbitEffect.transform.localScale = new Vector3(0f, _initialOrbitScale.y, 0f);
            }
            return;
        }

        float widthRatio = w / maxWidth;

        if (muzzleGlow != null)
        {
            var main = muzzleGlow.main;
            main.startSizeMultiplier = _initialGlowSize * widthRatio;
            if (_isActive && !muzzleGlow.isPlaying) muzzleGlow.Play();
        }

        if (muzzleSparks != null)
        {
            var main = muzzleSparks.main;
            main.startSizeMultiplier = _initialSparksSize * widthRatio;
            if (_isActive && !muzzleSparks.isPlaying) muzzleSparks.Play();
        }

        if (orbitEffect != null)
        {
            orbitEffect.transform.localScale = new Vector3(
                _initialOrbitScale.x * widthRatio,
                _initialOrbitScale.y,
                _initialOrbitScale.z * widthRatio
            );

            if (_isActive && !orbitEffect.isPlaying) orbitEffect.Play();
        }
    }

    private void ProcessBeamLogic()
    {
        _timer += Time.deltaTime;
        if (_timer >= damageInterval)
        {
            DealDamage();
            _timer = 0f;
        }
        DestroyObstacles();
    }

    private void DealDamage()
    {
        for (int i = _targetsInside.Count - 1; i >= 0; i--)
        {
            var mb = _targetsInside[i] as MonoBehaviour;
            if (mb == null || !mb.gameObject.activeInHierarchy)
            {
                _targetsInside.RemoveAt(i);
                continue;
            }

            EffectManager.Instance.PlayEffect(hitEffect, mb.transform.position);
            _targetsInside[i].TakeDamage(damagePerTick);
        }
    }

    private void DestroyObstacles()
    {
        Vector2 centerPoint = transform.TransformPoint(_col.offset);
        Collider2D[] hits = Physics2D.OverlapBoxAll(
            centerPoint,
            _col.size,
            transform.eulerAngles.z,
            LayerMask.GetMask("EnemyBullet", "PlayerBullet", "Barrier", "Default")
        );

        foreach (var hit in hits)
        {
            if (isEnemy && hit.CompareTag("PlayerBullet"))
            {
                ObjectPoolManager.Instance.Release(hit.gameObject);
            }
            else if (!isEnemy && hit.CompareTag("EnemyBullet"))
            {
                ObjectPoolManager.Instance.Release(hit.gameObject);
            }
            else if (hit.CompareTag("Barrier") || hit.GetComponent<BarrierObject>() != null)
            {
                var barrier = hit.GetComponent<BarrierObject>();
                if (barrier != null) barrier.TakeDamage(9999);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!_isActive) return;

        if (isEnemy && other.CompareTag("Player"))
        {
            var target = other.GetComponent<IDamageable>();
            if (target != null && !_targetsInside.Contains(target))
            {
                _targetsInside.Add(target);
            }
        }
        else if (!isEnemy && other.CompareTag("Enemy"))
        {
            var target = other.GetComponent<IDamageable>();
            if (target != null && !_targetsInside.Contains(target))
            {
                _targetsInside.Add(target);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var target = other.GetComponent<IDamageable>();
        if (target != null) _targetsInside.Remove(target);
    }
}
