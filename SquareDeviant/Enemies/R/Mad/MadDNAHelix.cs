using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;

[RequireComponent(typeof(Collider2D))]
public class MadDNAHelix : MonoBehaviour
{
    [Header("DNA外枠（らせん）の設定")]
    public LineRenderer lineA;
    public LineRenderer lineB;
    public EdgeCollider2D edgeA;
    public EdgeCollider2D edgeB;
    [SerializeField] private float speed = 15f;
    [SerializeField] private float baseAmplitude = 1f;
    private float amplitude;
    [SerializeField] private float frequency = 0.5f;
    [SerializeField] private int contactDamage = 15;
    [SerializeField] private float sprayDelay = 0.1f;
    [SerializeField] private float maxDistance = 25f;
    [SerializeField] private EffectDataSO hitEff;

    [Header("塩基対（橋の弾）の設定")]
    [SerializeField] private float bridgeInterval = 0.1f;
    [SerializeField] private int bridgeBulletCount = 5;
    [SerializeField] private float scatterMinSpeed = 2f;
    [SerializeField] private float scatterMaxSpeed = 4f;

    private List<Vector3> _pointsA = new List<Vector3>();
    private List<Vector3> _pointsB = new List<Vector3>();
    private List<GameObject> _bridgeBullets = new List<GameObject>();
    private float _lastHitTime = 0f;

    // シェーダーのエフェクトをフェードアウトさせるために、初期の色や発光強度をキャッシュして基準値とする
    private float _lineAStartIntensity = 1f;
    private float _lineBStartIntensity = 1f;
    private Color _lineAStartGlowColor = Color.white;
    private Color _lineBStartGlowColor = Color.white;

    private void Start()
    {
        ApplyDifficultyVariables();
    }

    private void ApplyDifficultyVariables()
    {
        amplitude = baseAmplitude;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                amplitude = 1f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                amplitude = 1.5f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                amplitude = 2f;
                break;
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player") && Time.time > _lastHitTime + 0.5f)
        {
            _lastHitTime = Time.time;
            other.GetComponent<IDamageable>()?.TakeDamage(contactDamage);
            EffectManager.Instance.PlayEffect(hitEff, transform.position);
        }
    }

    public void Initialize(Vector3 startPos, Vector3 targetPos, GameObject bulletPrefab, int bulletDamage)
    {
        // ローカル座標とワールド座標の変換ズレを防ぐため、基準点を原点に固定して直感的に描画する
        transform.position = Vector3.zero;

        _pointsA.Clear();
        _pointsB.Clear();
        _bridgeBullets.Clear();

        lineA.positionCount = 0;
        lineB.positionCount = 0;

        CacheLineMaterialValues();
        SetLineAlpha(1f);
        edgeA.enabled = true;
        edgeB.enabled = true;

        ExecuteSequence(startPos, targetPos, bulletPrefab, bulletDamage).Forget();
    }

    private void CacheLineMaterialValues()
    {
        CacheLineRenderer(lineA, ref _lineAStartIntensity, ref _lineAStartGlowColor);
        CacheLineRenderer(lineB, ref _lineBStartIntensity, ref _lineBStartGlowColor);
    }

    private void CacheLineRenderer(LineRenderer lr, ref float intensity, ref Color glowColor)
    {
        if (lr == null || lr.material == null) return;
        intensity = lr.material.HasProperty("_Intensity") ? lr.material.GetFloat("_Intensity") : 1f;
        glowColor = lr.material.HasProperty("_GlowColor") ? lr.material.GetColor("_GlowColor") : Color.white;
    }

    private async UniTaskVoid ExecuteSequence(Vector3 startPos, Vector3 targetPos, GameObject bulletPrefab, int bulletDamage)
    {
        var token = this.GetCancellationTokenOnDestroy();


        Vector2 dir = (targetPos - startPos).normalized;
        Vector2 right = new Vector2(dir.y, -dir.x).normalized;

        float progress = 0f;
        float bridgeTimer = 0f;

        while (progress < maxDistance && !token.IsCancellationRequested)
        {
            float dt = Time.deltaTime;
            progress += speed * dt;
            bridgeTimer += dt;

            // DNAらせん構造の描画
            float wave = Mathf.Sin(progress * frequency) * amplitude;
            Vector3 corePos = startPos + (Vector3)(dir * progress);
            Vector3 posA = corePos + (Vector3)(right * wave);
            Vector3 posB = corePos - (Vector3)(right * wave);

            _pointsA.Add(posA);
            _pointsB.Add(posB);

            lineA.positionCount = _pointsA.Count;
            lineA.SetPosition(_pointsA.Count - 1, posA);
            lineB.positionCount = _pointsB.Count;
            lineB.SetPosition(_pointsB.Count - 1, posB);

            if (_pointsA.Count >= 2) edgeA.SetPoints(ConvertList(_pointsA));
            if (_pointsB.Count >= 2) edgeB.SetPoints(ConvertList(_pointsB));

            // 弾の出現を唐突にせず、視覚的な予告として機能させるためにフェードインを用いる
            if (bridgeTimer >= bridgeInterval)
            {
                bridgeTimer = 0f;
                CreateBridge(posA, posB, bulletPrefab, bulletDamage, token).Forget();
            }

            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        // プレイヤーの緊張感を高めるため、散開直前に一瞬のタメ（静寂）を作る
        await UniTask.Delay(System.TimeSpan.FromSeconds(sprayDelay), cancellationToken: token);

        ScatterBridges(bulletDamage);
        await FadeOutLines(1.0f, token);

        ObjectPoolManager.Instance.Release(gameObject);
    }

    private async UniTaskVoid CreateBridge(Vector3 posA, Vector3 posB, GameObject prefab, int damage, System.Threading.CancellationToken token)
    {
        List<GameObject> currentBridge = new List<GameObject>();
        var entries = new List<(SpriteRenderer sr, Color targetColor, Color targetGlowColor, float targetIntensity)>();

        for (int i = 0; i < bridgeBulletCount; i++)
        {
            float t = (i + 1f) / (bridgeBulletCount + 1f);
            Vector3 spawnPos = Vector3.Lerp(posA, posB, t);

            GameObject bullet = ObjectPoolManager.Instance.GetObject(prefab, spawnPos, Quaternion.identity);
            if (bullet == null) continue;

            var bBase = bullet.GetComponent<BulletBase>();
            if (bBase != null) bBase.Initialize(Vector2.zero, 0f, 0);

            // フェードイン中の理不尽な接触ダメージを防ぐため、完全に実体化するまで判定を消す
            var col = bullet.GetComponent<Collider2D>();
            if (col != null) col.enabled = false;

            // 透明からフェードインさせる
            var sr = bullet.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                Color targetColor = sr.color;
                Color targetGlowColor = Color.clear;
                float targetIntensity = 1f;

                if (sr.material.HasProperty("_GlowColor"))
                    targetGlowColor = sr.material.GetColor("_GlowColor");
                if (sr.material.HasProperty("_Intensity"))
                    targetIntensity = sr.material.GetFloat("_Intensity");

                entries.Add((sr, targetColor, targetGlowColor, targetIntensity));

                Color c = targetColor;
                c.a = 0f;
                sr.color = c;

                if (sr.material.HasProperty("_GlowColor"))
                {
                    Color glow = targetGlowColor;
                    glow.a = 0f;
                    sr.material.SetColor("_GlowColor", glow);
                }
                if (sr.material.HasProperty("_Intensity"))
                {
                    sr.material.SetFloat("_Intensity", 0f);
                }
            }

            _bridgeBullets.Add(bullet);
            currentBridge.Add(bullet);
        }

        float elapsed = 0f;
        float fadeTime = 0.5f;
        while (elapsed < fadeTime && !token.IsCancellationRequested)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(0f, 1f, elapsed / fadeTime);

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.sr != null && entry.sr.gameObject.activeInHierarchy)
                {
                    Color c = entry.targetColor;
                    c.a = Mathf.Lerp(0f, entry.targetColor.a, alpha);
                    entry.sr.color = c;

                    if (entry.sr.material.HasProperty("_GlowColor"))
                    {
                        Color glow = entry.targetGlowColor;
                        glow.a = Mathf.Lerp(0f, entry.targetGlowColor.a, alpha);
                        entry.sr.material.SetColor("_GlowColor", glow);
                    }
                    if (entry.sr.material.HasProperty("_Intensity"))
                    {
                        entry.sr.material.SetFloat("_Intensity", Mathf.Lerp(0f, entry.targetIntensity, alpha));
                    }
                }
            }
            await UniTask.Yield(token);
        }
    }

    private void ScatterBridges(int damage)
    {
        foreach (var b in _bridgeBullets)
        {
            if (b != null && b.activeInHierarchy)
            {
                var col = b.GetComponent<Collider2D>();
                if (col != null) col.enabled = true;

                // パターン化を避けてプレイヤーの回避能力を試すため、弾を全方位へランダムに飛散させる
                Vector2 randomDir = Random.insideUnitCircle.normalized;
                float randomSpeed = Random.Range(scatterMinSpeed, scatterMaxSpeed);

                var bBase = b.GetComponent<BulletBase>();
                if (bBase != null)
                {
                    bBase.Initialize(randomDir, randomSpeed, damage);
                }
            }
        }
    }

    private async UniTask FadeOutLines(float fadeTime, System.Threading.CancellationToken token)
    {
        // エフェクトのフェードアウト中に意図しないダメージが発生するのを防ぐ
        edgeA.enabled = false;
        edgeB.enabled = false;

        float elapsed = 0f;
        while (elapsed < fadeTime && !token.IsCancellationRequested)
        {
            elapsed += Time.deltaTime;
            SetLineAlpha(Mathf.Lerp(1f, 0f, elapsed / fadeTime));
            await UniTask.Yield(token);
        }
    }

    private void SetLineAlpha(float alpha)
    {
        SetLineRendererAlpha(lineA, alpha, _lineAStartIntensity, _lineAStartGlowColor);
        SetLineRendererAlpha(lineB, alpha, _lineBStartIntensity, _lineBStartGlowColor);
    }

    private void SetLineRendererAlpha(LineRenderer lr, float alpha, float startIntensity, Color startGlowColor)
    {
        if (lr == null) return;

        Color s = lr.startColor; s.a = alpha; lr.startColor = s;
        Color e = lr.endColor; e.a = alpha; lr.endColor = e;

        if (lr.material == null) return;

        if (lr.material.HasProperty("_GlowColor"))
        {
            Color glow = startGlowColor;
            glow.a = Mathf.Lerp(0f, startGlowColor.a, alpha);
            lr.material.SetColor("_GlowColor", glow);
        }

        // HDR加算シェーダーでは _Intensity が発光の強さを直接制御するため、これを0に下げるのが本命
        if (lr.material.HasProperty("_Intensity"))
        {
            lr.material.SetFloat("_Intensity", startIntensity * alpha);
        }
    }

    private List<Vector2> ConvertList(List<Vector3> v3List)
    {
        var v2List = new List<Vector2>(v3List.Count);
        foreach (var v3 in v3List) v2List.Add(new Vector2(v3.x, v3.y));
        return v2List;
    }
}
