using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Threading.Tasks;

public class MadDamageArea : MonoBehaviour
{
    [Header("混合反応エフェクトとプレハブ")]
    [SerializeField, Tooltip("Blue x Yellow: 爆風エフェクト等")] private GameObject mixExplosionDamageAreaPrefab;
    [SerializeField, Tooltip("Blue x Green: 漂うガス")] private GameObject driftingGasPrefab;
    [SerializeField, Tooltip("Blue x Red: 超発光フェード")] private GameObject screenFlashPrefab;
    [SerializeField, Tooltip("Red x Yellow: 衝撃波プレハブ")] private GameObject shockwavePrefab;
    [SerializeField, Tooltip("Red x Green: 沼")] private GameObject swampAreaPrefab;
    [SerializeField, Tooltip("Green x Yellow: 追走ガス")] private GameObject trackingGasPrefab;
    [SerializeField] private EffectDataSO mixEffect;

    [Header("各種パラメータ")]
    [SerializeField] private Sprite[] areaSprites;
    [SerializeField] private float mixDelay = 1.0f;

    [SerializeField] private float duration = 5.0f;
    [SerializeField] private float fadeDuration = 1.0f;
    [SerializeField] private float radius = 1.0f;
    [SerializeField] private int damagePerTick = 10;
    [SerializeField] private float tickInterval = 0.5f;


    public ChemicalColor ColorType { get; private set; }
    private bool _hasMixed = false;
    private bool _isFading = false;
    private HashSet<MadDamageArea> _collidedAreas = new HashSet<MadDamageArea>();

    public static List<MadDamageArea> ActiveAreas = new List<MadDamageArea>();
    private System.Threading.CancellationTokenSource _lifecycleCts;
    private SpriteRenderer _sr;

    private void Awake()
    {
        _sr = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        ActiveAreas.Add(this);
        _lifecycleCts?.Cancel();
        _lifecycleCts?.Dispose();
        _lifecycleCts = new System.Threading.CancellationTokenSource();
    }

    private void OnDisable()
    {
        ActiveAreas.Remove(this);
        _hasMixed = false;
        _isFading = false;
        _collidedAreas.Clear();
        _lifecycleCts?.Cancel();
        _lifecycleCts?.Dispose();
        _lifecycleCts = null;
    }

    public void Initialize(ChemicalColor color)
    {
        ColorType = color;

        if (_sr != null)
        {
            if (areaSprites != null && areaSprites.Length > 0)
            {
                _sr.sprite = areaSprites[Random.Range(0, areaSprites.Length)];
            }

            switch (color)
            {
                case ChemicalColor.Red: _sr.color = new Color(1, 0, 0, 0.5f); break;
                case ChemicalColor.Blue: _sr.color = new Color(0, 0, 1, 0.5f); break;
                case ChemicalColor.Green: _sr.color = new Color(0, 1, 0, 0.5f); break;
                case ChemicalColor.Yellow: _sr.color = new Color(1, 1, 0, 0.5f); break;
            }
        }

        LifespanRoutine(_lifecycleCts.Token).Forget();
        DamageTicks(_lifecycleCts.Token).Forget();
    }

    private async UniTaskVoid LifespanRoutine(System.Threading.CancellationToken token)
    {
        try
        {
            float waitTime = Mathf.Max(0, duration - fadeDuration);
            await UniTask.Delay(System.TimeSpan.FromSeconds(waitTime), cancellationToken: token);

            _isFading = true;

            if (_sr != null)
            {
                float elapsed = 0f;
                Color startColor = _sr.color;
                while (elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / fadeDuration;
                    _sr.color = new Color(startColor.r, startColor.g, startColor.b, Mathf.Lerp(startColor.a, 0f, t));
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
            else
            {
                await UniTask.Delay(System.TimeSpan.FromSeconds(fadeDuration), cancellationToken: token);
            }

            if (gameObject.activeInHierarchy)
            {
                ObjectPoolManager.Instance.Release(gameObject, 0f);
            }
        }
        catch (System.OperationCanceledException) { }
    }

    private async UniTaskVoid DamageTicks(System.Threading.CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (!_isFading && !_hasMixed)
                {
                    Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
                    foreach (var hit in hits)
                    {
                        if (hit.CompareTag("Player"))
                        {
                            var status = hit.GetComponent<CharacterStatus>() ?? hit.GetComponentInParent<CharacterStatus>();
                            if (status != null) status.TakeDamage(damagePerTick);
                        }
                    }
                }
                await UniTask.Delay(System.TimeSpan.FromSeconds(tickInterval), cancellationToken: token);
            }
        }
        catch (System.OperationCanceledException) { }
    }

    private void Update()
    {
        if (_hasMixed || _isFading) return;

        foreach (var other in ActiveAreas)
        {
            if (other == null || !other.gameObject.activeInHierarchy || other == this || other._hasMixed) continue;

            float dist = Vector2.Distance(transform.position, other.transform.position);
            if (dist < (this.radius + other.radius) * 0.9f)
            {
                if (other.ColorType != this.ColorType && !_collidedAreas.Contains(other))
                {
                    _collidedAreas.Add(other);
                    other._collidedAreas.Add(this);
                    MixChemicalsAsync(this, other).Forget();
                    break;
                }
            }
        }
    }

    private async UniTaskVoid MixChemicalsAsync(MadDamageArea areaA, MadDamageArea areaB)
    {
        areaA._hasMixed = true;
        areaB._hasMixed = true;

        try
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(mixDelay), cancellationToken: areaA.GetCancellationTokenOnDestroy());

            ChemicalColor c1 = areaA.ColorType;
            ChemicalColor c2 = areaB.ColorType;

            // 組み合わせ判定（順不同にするため、一旦ソート）
            if (c1 > c2)
            {
                ChemicalColor temp = c1;
                c1 = c2;
                c2 = temp;
            }

            Vector3 centerPos = (areaA.transform.position + areaB.transform.position) / 2f;

            if (mixEffect != null)
            {
                EffectManager.Instance.PlayEffect(mixEffect, centerPos);
            }

            if (c1 == ChemicalColor.Red && c2 == ChemicalColor.Blue)
            {
                if (screenFlashPrefab != null)
                {
                    var flash = ObjectPoolManager.Instance.GetObject(screenFlashPrefab, centerPos, Quaternion.identity);
                    var comp = flash.GetComponent<MadScreenFlash>();
                    if (comp != null) comp.Initialize();
                }
            }
            else if (c1 == ChemicalColor.Red && c2 == ChemicalColor.Green)
            {
                if (swampAreaPrefab != null)
                {
                    var swampObj = ObjectPoolManager.Instance.GetObject(swampAreaPrefab, centerPos, Quaternion.identity);
                    var swamp = swampObj.GetComponent<MadSwampArea>();
                    if (swamp != null) swamp.Initialize();
                }
            }
            else if (c1 == ChemicalColor.Red && c2 == ChemicalColor.Yellow)
            {
                if (shockwavePrefab != null)
                {
                    var shockwaveObj = ObjectPoolManager.Instance.GetObject(shockwavePrefab, centerPos, Quaternion.identity);
                    var shockwave = shockwaveObj.GetComponent<MadShockwave>();
                    if (shockwave != null) shockwave.Initialize();
                }
            }
            else if (c1 == ChemicalColor.Blue && c2 == ChemicalColor.Green)
            {
                if (driftingGasPrefab != null)
                {
                    var gasObj = ObjectPoolManager.Instance.GetObject(driftingGasPrefab, centerPos, Quaternion.identity);
                    var gas = gasObj.GetComponent<MadDriftingGas>();
                    if (gas != null) gas.Initialize();
                }
            }
            else if (c1 == ChemicalColor.Blue && c2 == ChemicalColor.Yellow)
            {
                TriggerExplosionReaction(centerPos);
            }
            else if (c1 == ChemicalColor.Green && c2 == ChemicalColor.Yellow)
            {
                if (trackingGasPrefab != null)
                {
                    var trackingObj = ObjectPoolManager.Instance.GetObject(trackingGasPrefab, centerPos, Quaternion.identity);
                    var tracking = trackingObj.GetComponent<MadTrackingGas>();
                    if (tracking != null) tracking.Initialize();
                }
            }

            ObjectPoolManager.Instance.Release(areaA.gameObject, 0f);
            ObjectPoolManager.Instance.Release(areaB.gameObject, 0f);
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private void TriggerExplosionReaction(Vector3 centerPos)
    {
        if (mixExplosionDamageAreaPrefab != null)
        {
            var explosion = ObjectPoolManager.Instance.GetObject(mixExplosionDamageAreaPrefab, centerPos, Quaternion.identity);
            ObjectPoolManager.Instance.Release(explosion, 1.5f);
        }
        else
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(centerPos, radius * 2f);
            foreach (var hit in hits)
            {
                if (hit.CompareTag("Player"))
                {
                    var status = hit.GetComponent<CharacterStatus>() ?? hit.GetComponentInParent<CharacterStatus>();
                    if (status != null) status.TakeDamage(damagePerTick * 3);
                }
            }
        }
    }
}
