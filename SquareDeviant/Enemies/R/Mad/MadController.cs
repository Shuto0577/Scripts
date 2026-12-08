using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
using System;
using Random = UnityEngine.Random;

namespace SquareWar
{
    public class MadController : EnemyBaseController
    {
        [Header("バリアパターン設定")]
        [SerializeField] private BaseBarrierPatternSO n2BarrierPattern;
        [SerializeField] private BaseBarrierPatternSO specialBarrierPattern;
        [SerializeField] private BarrierSettings n2BarrierSettings;
        [SerializeField] private BarrierSettings specialBarrierSettings;

        [Header("バリア設定")]
        [SerializeField] private List<GameObject> normalBarriers;
        [SerializeField] private List<GameObject> specialBarriers;

        [Header("N1設定 (フラスコ)")]
        [SerializeField] private GameObject flaskPrefab;
        [SerializeField] private int minFlaskCount = 2;
        [SerializeField] private int maxFlaskCount = 4;
        [SerializeField] private float baseFlaskThrowInterval = 2.0f;
        private float flaskThrowInterval;
        [SerializeField] private float n1MoveDuration = 1.0f;
        [SerializeField] private AudioClip throwSE;

        [Header("N2設定 (Pulsar)")]
        [SerializeField] private GameObject pulsarPrefab;
        [SerializeField] private AudioClip generatePulsarSE;

        [Header("N3設定 (ブラウン運動)")]
        [SerializeField] private GameObject heaterPrefab;
        [SerializeField] private GameObject brownianBulletPrefab;
        [SerializeField] private SpriteRenderer heatOverlayRenderer;
        [SerializeField] private float temperatureChangeRate = 5f;
        [SerializeField] private int heaterCount = 3;
        [SerializeField] private int baseBrownianBulletCount = 20;
        private int brownianBulletCount;
        [SerializeField] private AudioClip generateHeaterSE;
        [SerializeField] private AudioClip generateBrownianBulletSE;

        [Header("N4設定 (クリスタル)")]
        [SerializeField] private GameObject crystalPrefab;
        [SerializeField] private int baseCrystalCount = 7;
        private int crystalCount;
        [SerializeField] private GameObject spectralBulletPrefab;
        [SerializeField] private float crystalSpawnDelay = 0.5f;
        [SerializeField] private float spectralChargeTime = 1.75f;
        [SerializeField] private float spectralBulletSpeed = 20f;
        [SerializeField] private float splitBulletSpeed = 20f;
        [SerializeField] private float minCrystalDistance = 2.0f;
        [SerializeField] private EffectDataSO generateCrystalEffect;
        [SerializeField] private AudioClip spectralBulletSE;

        [Header("N5設定 (DNAらせん)")]
        [SerializeField] private GameObject dnaHelixPrefab;
        [SerializeField] private GameObject dnaBridgeBulletPrefab;
        [SerializeField] private AudioClip dnaHelixSE;
        [SerializeField] private float baseSpawnInterval = 2.0f;
        private float spawnInterval;

        [Header("S1設定 (ブラックホール)")]
        [SerializeField] private GameObject blackHolePrefab;
        [SerializeField] private GameObject blackHoleSuckBulletPrefab;
        [SerializeField] private GameObject universeDomainPrefab;
        [SerializeField] private float baseSuckBulletSpawnInterval = 0.05f;
        private float suckBulletSpawnInterval;
        [Tooltip("透明化させるMad本体のスプライト")]
        [SerializeField] private SpriteRenderer madSpriteRenderer;
        [SerializeField] private AudioClip expandUniverseSE;
        [SerializeField] private AudioClip generateBlackHoleSE;

        [Header("S2設定 (核連鎖反応)")]
        [SerializeField] private GameObject atomBulletPrefab;
        [SerializeField] private GameObject neutronBulletPrefab;
        [SerializeField] private int baseAtomBulletCount = 20;
        private int atomBulletCount;
        [SerializeField] private float atomBulletSpeedMin = 3f;
        [SerializeField] private float atomBulletSpeedMax = 12f;
        [SerializeField] private float neutronBulletSpeed = 12f;
        [SerializeField] private float atomStopWaitTime = 3f;
        [SerializeField] private AudioClip atomBulletSE;
        [SerializeField] private AudioClip neutronBulletSE;

        [Header("S3設定 (デーモンコア)")]
        [SerializeField] private GameObject demonCorePrefab;
        [SerializeField] private float escapeSpeed = 12f;
        [SerializeField] private float escapeDuration = 5f;
        [SerializeField] private float demonCoreDuration = 10f;
        [SerializeField] private SpriteRenderer greenOverlayRenderer;
        [SerializeField] private AudioClip demonCoreSE;

        protected override void Start()
        {
            normalPatternMax = 5;
            specialPatternMax = 3;
            base.Start();
        }

        protected override void ApplyDifficultyVariables()
        {
            flaskThrowInterval = baseFlaskThrowInterval;
            brownianBulletCount = baseBrownianBulletCount;
            crystalCount = baseCrystalCount;
            spawnInterval = baseSpawnInterval;
            suckBulletSpawnInterval = baseSuckBulletSpawnInterval;
            atomBulletCount = baseAtomBulletCount;

            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    flaskThrowInterval = 3.0f;
                    brownianBulletCount = 10;
                    crystalCount = 5;
                    spawnInterval = 4.0f;
                    suckBulletSpawnInterval = 0.05f;
                    atomBulletCount = 10;
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    flaskThrowInterval = 2.0f;
                    brownianBulletCount = 20;
                    crystalCount = 7;
                    spawnInterval = 3.0f;
                    suckBulletSpawnInterval = 0.025f;
                    atomBulletCount = 20;
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    flaskThrowInterval = 1.75f;
                    brownianBulletCount = 25;
                    crystalCount = 9;
                    spawnInterval = 2f;
                    suckBulletSpawnInterval = 0.01f;
                    atomBulletCount = 25;
                    break;
            }
        }

        private List<MadHeater> _activeHeaters = new List<MadHeater>();

        protected override Vector3 GetNormalAttackStartPosition(int pattern)
        {
            switch (pattern)
            {
                case 0:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                    );
                case 1:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height / 2, Camera.main.nearClipPlane)
                    );
                case 2:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                    );
                case 3:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height / 2, Camera.main.nearClipPlane)
                    );
                case 4:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height / 2, Camera.main.nearClipPlane)
                    );
                default:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                    );
            }
        }

        protected override Vector3 GetSpecialAttackStartPosition(int pattern)
        {
            switch (pattern)
            {
                case 0:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height / 2, Camera.main.nearClipPlane)
                    );
                case 1:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height / 2, Camera.main.nearClipPlane)
                    );
                default:
                    return Camera.main.ScreenToWorldPoint(
                        new Vector3(Screen.width / 2, Screen.height - Screen.height / 4, Camera.main.nearClipPlane)
                    );
            }
        }

        protected override List<GameObject> GetBarrierPrefabs(int pattern, bool isSpecial)
        {
            return isSpecial ? specialBarriers : normalBarriers;
        }

        protected override IBarrierPattern GetBarrierPattern(int pattern, bool isSpecial)
        {
            return isSpecial ? specialBarrierPattern : n2BarrierPattern;
        }

        protected override BarrierSettings GetBarrierSettings(int pattern, bool isSpecial)
        {
            return isSpecial ? specialBarrierSettings : n2BarrierSettings;
        }

        protected override Vector3 GetBarrierSpawnPosition(int pattern, bool isSpecial)
        {
            return transform.position;
        }

        protected override Quaternion GetBarrierSpawnRotation(int pattern, bool isSpecial)
        {
            return Quaternion.identity;
        }

        protected override async UniTask ExecuteNormalAttack(int pattern)
        {
            var token = this.LoopToken;

            switch (pattern)
            {
                case 0:
                    await ExecuteN1Flasks(token);
                    break;
                case 1:
                    await ExecuteN2Pulsar(token);
                    break;
                case 2:
                    await ExecuteN3Brownian(token);
                    break;
                case 3:
                    await ExecuteN4Crystal(token);
                    break;
                case 4:
                    await ExecuteN5DNA(token);
                    break;
            }
            await UniTask.Yield(token);
        }

        protected override int GetNormalAttackInterval(int pattern)
        {
            switch (pattern)
            {
                case 0: return 2000;
                case 1: return 2000;
                case 2: return 2000;
                case 3: return 2000;
                case 4: return 2000;
                default: return 2000;
            }
        }

        protected override async UniTask ExecuteSpecialAttack(int pattern)
        {
            var token = this.LoopToken;
            switch (pattern)
            {
                case 0:
                    await ExecuteS1BlackHole(token);
                    break;
                case 1:
                    await ExecuteS2ChainReaction(token);
                    break;
                case 2:
                    await ExecuteS3DemonCore(token);
                    break;
                default:
                    await UniTask.Yield(token);
                    break;
            }
        }

        private async UniTask ExecuteN1Flasks(CancellationToken token)
        {
            float duration = normalPhaseDuration / 2f;

            await UniTask.WhenAll(
                MoveRoutine(duration, token),
                n1ThrowFlaskRoutine(duration, token)
            );
        }

        private async UniTask n1ThrowFlaskRoutine(float totalDuration, CancellationToken token)
        {
            float elapsed = 0f;

            while (elapsed < totalDuration && !token.IsCancellationRequested)
            {
                int throwCount = Random.Range(minFlaskCount, maxFlaskCount + 1);

                for (int i = 0; i < throwCount; i++)
                {
                    if (flaskPrefab != null)
                    {
                        Vector3 spawnPos = transform.position;
                        Vector3 targetPos = new Vector3(Random.Range(minScreenX + 1f, maxScreenX - 1f), Random.Range(minScreenY + 1f, maxScreenY - 3f), 0);

                        var obj = ObjectPoolManager.Instance.GetObject(flaskPrefab, spawnPos, Quaternion.identity);
                        var flask = obj.GetComponent<MadFlask>();
                        if (flask != null)
                        {
                            var color = (ChemicalColor)Random.Range(0, 4);
                            Vector2 dir = (targetPos - spawnPos).normalized;
                            flask.Initialize(color, dir, 10f);
                        }
                    }
                }

                if (throwSE != null) AudioManager.Instance.PlaySE(throwSE);

                await UniTask.Delay(TimeSpan.FromSeconds(flaskThrowInterval), cancellationToken: token);
                elapsed += flaskThrowInterval;
            }
        }

        private async UniTask MoveRoutine(float totalDuration, CancellationToken token)
        {
            float boundMinX = minScreenX + 1f;
            float boundMaxX = maxScreenX - 1f;
            float boundMinY = minScreenY + (maxScreenY - minScreenY) * 0.4f;
            float boundMaxY = maxScreenY - 1f;

            float timer = 0f;
            while (timer < totalDuration && !token.IsCancellationRequested)
            {
                Vector3 targetPos = GetRandomPosition(boundMinX, boundMaxX, boundMinY, boundMaxY);

                await LerpMoveToPosition(targetPos, token, n1MoveDuration);
                timer += n1MoveDuration;
            }
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
        }

        private Vector3 GetRandomPosition(float boundMinX, float boundMaxX, float boundMinY, float boundMaxY)
        {
            Vector3 pos;
            float difference;
            do
            {
                pos = new Vector3(
                    Random.Range(boundMinX, boundMaxX),
                    Random.Range(boundMinY, boundMaxY),
                    transform.position.z
                );
                difference = Mathf.Abs(transform.position.x - pos.x);
            } while (difference < (boundMaxX - boundMinX) * 0.2f);

            return pos;
        }

        private async UniTask ExecuteN2Pulsar(CancellationToken token)
        {
            float pulsarActiveDuration = normalPhaseDuration / 2f;

            if (pulsarPrefab != null)
            {
                var obj = ObjectPoolManager.Instance.GetObject(pulsarPrefab, transform.position, Quaternion.identity);
                var pulsar = obj.GetComponent<MadPulsar>();
                if (pulsar != null)
                {
                    if (generatePulsarSE != null) AudioManager.Instance.PlaySE(generatePulsarSE);
                    pulsar.Initialize(status, pulsarActiveDuration);
                }
            }

            await UniTask.Delay(TimeSpan.FromSeconds(pulsarActiveDuration), cancellationToken: token);
        }

        private async UniTask ExecuteN3Brownian(CancellationToken token)
        {
            _activeHeaters.Clear();
            MadHeater.GlobalTemperature = 0f;
            MadHeater.MaxGlobalTemperature = 0f;

            float duration = normalPhaseDuration / 2f;

            SpawnN3BrownianBullets(duration, token).Forget();
            SpawnN3Heaters(duration, token).Forget();
            UpdateHeatOverlay(token).Forget();
            MoveRoutine(duration, token).Forget();

            await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: token);

            foreach (var h in _activeHeaters)
            {
                if (h != null && h.gameObject.activeSelf)
                    ObjectPoolManager.Instance.Release(h.gameObject, 0f);
            }
            _activeHeaters.Clear();

            await CoolDownTemperature(token);
        }

        private async UniTaskVoid UpdateHeatOverlay(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                if (heatOverlayRenderer != null)
                {
                    float alpha = Mathf.Clamp01(MadHeater.GlobalTemperature / 100f) * 0.5f;
                    Color c = heatOverlayRenderer.color;
                    c.a = alpha;
                    heatOverlayRenderer.color = c;
                }

                if (MadHeater.GlobalTemperature > MadHeater.MaxGlobalTemperature)
                {
                    MadHeater.GlobalTemperature -= Time.deltaTime * temperatureChangeRate;
                    MadHeater.GlobalTemperature = Mathf.Max(MadHeater.GlobalTemperature, MadHeater.MaxGlobalTemperature);
                }

                await UniTask.Yield(token);
            }
        }

        private async UniTask CoolDownTemperature(CancellationToken token)
        {
            MadHeater.MaxGlobalTemperature = 0f;
            float coolRate = temperatureChangeRate * 2f;

            while (MadHeater.GlobalTemperature > 0f)
            {
                MadHeater.GlobalTemperature -= Time.deltaTime * coolRate;
                MadHeater.GlobalTemperature = Mathf.Max(0f, MadHeater.GlobalTemperature);

                if (heatOverlayRenderer != null)
                {
                    float alpha = Mathf.Clamp01(MadHeater.GlobalTemperature / 100f) * 0.5f;
                    Color c = heatOverlayRenderer.color;
                    c.a = alpha;
                    heatOverlayRenderer.color = c;
                }

                await UniTask.Yield(token);
            }
        }

        private async UniTaskVoid SpawnN3Heaters(float duration, CancellationToken token)
        {
            float elapsed = 0f;
            float respawnInterval = normalPhaseDuration / 4f;

            SpawnHeaters();

            while (elapsed < duration)
            {
                await UniTask.Delay((int)(respawnInterval * 1000), cancellationToken: token);
                elapsed += respawnInterval;
                if (elapsed >= duration) break;

                SpawnHeaters();
            }
        }

        private void SpawnHeaters()
        {
            if (heaterPrefab != null)
            {
                AudioManager.Instance.PlaySE(generateHeaterSE);

                for (int i = 0; i < heaterCount; i++)
                {
                    Vector3 pos = new Vector3(Random.Range(minScreenX + 1f, maxScreenX - 1f), Random.Range(minScreenY + 2f, maxScreenY - 4f), 0);
                    var obj = ObjectPoolManager.Instance.GetObject(heaterPrefab, pos, Quaternion.identity);
                    var heater = obj.GetComponent<MadHeater>();
                    if (heater != null)
                    {
                        heater.Initialize(20f);
                        _activeHeaters.Add(heater);
                    }
                }
            }
        }

        private async UniTaskVoid SpawnN3BrownianBullets(float duration, CancellationToken token)
        {
            float elapsed = 0f;
            float fireInterval = 3f;
            var spawnedBullets = new List<GameObject>();

            while (elapsed < duration)
            {
                if (brownianBulletPrefab != null && status != null)
                {
                    AudioManager.Instance.PlaySE(generateBrownianBulletSE);

                    BulletPattern.FireCircle(
                        brownianBulletPrefab,
                        transform.position,
                        brownianBulletCount,
                        0f,
                        status.Data.attackPower,
                        onSpawn: (obj) =>
                        {
                            var mb = obj.GetComponent<MadBrownianBullet>();
                            if (mb != null) mb.Initialize();
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null)
                            {
                                b.useReflection = true;
                                b.ApplyPhysicsSetting();
                            }
                            spawnedBullets.Add(obj);
                        }
                    );
                }

                await UniTask.Delay(TimeSpan.FromSeconds(fireInterval), cancellationToken: token);
                elapsed += fireInterval;
            }

            FadeBullets(spawnedBullets).Forget();
        }

        private async UniTaskVoid FadeBullets(List<GameObject> bullets)
        {
            using var cts = new CancellationTokenSource();
            float fadeDuration = 1.0f;
            float elapsed = 0f;

            var entries = new List<(GameObject obj, SpriteRenderer sr, Color startColor, float startGlowAlpha, float startIntensity)>();
            foreach (var obj in bullets)
            {
                if (obj == null || !obj.activeInHierarchy) continue;

                var col = obj.GetComponent<Collider2D>();
                if (col != null) col.enabled = false;

                var sr = obj.GetComponentInChildren<SpriteRenderer>();
                if (sr == null) continue;
                float glowAlpha = 1f;
                float intensity = 1f;
                if (sr.material.HasProperty("_GlowColor"))
                    glowAlpha = sr.material.GetColor("_GlowColor").a;
                if (sr.material.HasProperty("_Intensity"))
                    intensity = sr.material.GetFloat("_Intensity");
                entries.Add((obj, sr, sr.color, glowAlpha, intensity));
            }

            try
            {
                while (elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / fadeDuration;

                    for (int i = 0; i < entries.Count; i++)
                    {
                        var (obj, sr, startColor, startGlowAlpha, startIntensity) = entries[i];
                        if (sr == null || !sr.gameObject.activeInHierarchy) continue;

                        Color c = startColor;
                        c.a = Mathf.Lerp(1f, 0f, t);
                        sr.color = c;

                        if (sr.material.HasProperty("_GlowColor"))
                        {
                            Color glow = sr.material.GetColor("_GlowColor");
                            glow.a = Mathf.Lerp(startGlowAlpha, 0f, t);
                            sr.material.SetColor("_GlowColor", glow);
                        }

                        if (sr.material.HasProperty("_Intensity"))
                        {
                            sr.material.SetFloat("_Intensity", Mathf.Lerp(startIntensity, 0f, t));
                        }
                    }

                    await UniTask.Yield(cts.Token);
                }
            }
            catch (System.OperationCanceledException) { }

            for (int i = 0; i < entries.Count; i++)
            {
                var (obj, sr, startColor, startGlowAlpha, startIntensity) = entries[i];
                if (obj != null)
                {
                    var col = obj.GetComponent<Collider2D>();
                    if (col != null) col.enabled = true;
                }

                if (sr != null)
                {
                    sr.color = startColor;
                    if (sr.material.HasProperty("_GlowColor"))
                    {
                        Color glow = sr.material.GetColor("_GlowColor");
                        glow.a = startGlowAlpha;
                        sr.material.SetColor("_GlowColor", glow);
                    }
                    if (sr.material.HasProperty("_Intensity"))
                    {
                        sr.material.SetFloat("_Intensity", startIntensity);
                    }
                }
            }

            foreach (var obj in bullets)
            {
                if (obj != null && obj.activeInHierarchy)
                    ObjectPoolManager.Instance.Release(obj);
            }
        }

        private async UniTask ExecuteN4Crystal(CancellationToken token)
        {
            if (crystalPrefab == null) return;

            float totalDuration = normalPhaseDuration / 2f;
            float elapsed = 0f;

            MoveRoutine(totalDuration, token).Forget();

            while (elapsed < totalDuration && !token.IsCancellationRequested)
            {
                List<MadCrystal> activeCrystals = new List<MadCrystal>();
                List<Vector3> spawnPositions = new List<Vector3>();

                for (int i = 0; i < crystalCount; i++)
                {
                    Vector3 pos = Vector3.zero;
                    int maxRetries = 10;

                    for (int retry = 0; retry < maxRetries; retry++)
                    {
                        int edge = Random.Range(0, 4);
                        switch (edge)
                        {
                            case 0: pos = new Vector3(minScreenX + 2f, Random.Range(minScreenY + 1f, maxScreenY - 1f), 0); break;
                            case 1: pos = new Vector3(maxScreenX - 2f, Random.Range(minScreenY + 1f, maxScreenY - 1f), 0); break;
                            case 2: pos = new Vector3(Random.Range(minScreenX + 2f, maxScreenX - 2f), maxScreenY - 1f, 0); break;
                            case 3: pos = new Vector3(Random.Range(minScreenX + 2f, maxScreenX - 2f), minScreenY + 1f, 0); break;
                        }

                        // Crystal同士が近すぎて重なるのを防ぐ処理
                        bool tooClose = false;
                        foreach (var existingPos in spawnPositions)
                        {
                            if (Vector3.Distance(pos, existingPos) < minCrystalDistance)
                            {
                                tooClose = true;
                                break;
                            }
                        }

                        if (!tooClose)
                        {
                            break;
                        }
                    }

                    spawnPositions.Add(pos);

                    if (generateCrystalEffect != null)
                    {
                        EffectManager.Instance.PlayEffect(generateCrystalEffect, pos);
                    }
                }

                await UniTask.Delay(TimeSpan.FromSeconds(crystalSpawnDelay), cancellationToken: token);
                elapsed += crystalSpawnDelay;
                if (elapsed >= totalDuration || token.IsCancellationRequested) break;

                foreach (var pos in spawnPositions)
                {
                    var crystalObj = ObjectPoolManager.Instance.GetObject(crystalPrefab, pos, Quaternion.identity);
                    var crystal = crystalObj.GetComponent<MadCrystal>();
                    if (crystal != null)
                    {
                        crystal.Initialize(status, splitBulletSpeed);
                        activeCrystals.Add(crystal);
                    }
                }

                await UniTask.Delay(TimeSpan.FromSeconds(spectralChargeTime), cancellationToken: token);
                elapsed += spectralChargeTime;
                if (elapsed >= totalDuration || token.IsCancellationRequested) break;

                if (spectralBulletPrefab != null && status != null)
                {
                    AudioManager.Instance.PlaySE(spectralBulletSE);
                    foreach (var crystal in activeCrystals)
                    {
                        if (crystal == null) continue;

                        Vector3 pos = transform.position;
                        Vector3 targetPos = crystal.transform.position;
                        Vector2 dir = (targetPos - pos).normalized;

                        BulletPattern.FireLine(
                            spectralBulletPrefab, pos, 1, dir, spectralBulletSpeed, 0,
                            status.Data.attackPower,
                            onSpawn: (obj) =>
                            {
                                var b = obj.GetComponent<BulletBase>();
                                if (b != null) { b.useGravity = false; b.usePenetration = true; b.ApplyPhysicsSetting(); }
                                var marker = obj.GetComponent<MadSpectralBulletMarker>();
                                if (marker != null) Destroy(marker);
                                var sr = obj.GetComponentInChildren<SpriteRenderer>();
                                if (sr != null) sr.color = Color.white;
                            }
                        );
                    }
                }

                float waitTime = 3f;
                await UniTask.Delay(TimeSpan.FromSeconds(waitTime), cancellationToken: token);
                elapsed += waitTime;

                foreach (var crystal in activeCrystals)
                {
                    if (crystal != null && crystal.gameObject.activeSelf)
                        ObjectPoolManager.Instance.Release(crystal.gameObject);
                }
            }
        }

        private async UniTask ExecuteN5DNA(CancellationToken token)
        {
            if (dnaHelixPrefab == null || dnaBridgeBulletPrefab == null) return;

            Vector2 center = new Vector2((minScreenX + maxScreenX) / 2f, (minScreenY + maxScreenY) / 2f);
            var playerObj = GameObject.FindGameObjectWithTag("Player");

            float totalDuration = normalPhaseDuration / 2f;
            float elapsed = 0f;

            MoveRoutine(totalDuration, token).Forget();

            // 本数制限から、duration間一定間隔で生成する方式に変更
            while (elapsed < totalDuration && !token.IsCancellationRequested)
            {
                playerObj = playerObj != null ? playerObj : GameObject.FindGameObjectWithTag("Player");
                Vector2 playerPos = playerObj != null ? (Vector2)playerObj.transform.position : center;

                List<int> candidateEdges = new List<int>();
                if (playerPos.x > center.x) candidateEdges.Add(2);
                else candidateEdges.Add(3);
                if (playerPos.y > center.y) candidateEdges.Add(0);
                else candidateEdges.Add(1);

                int chosenEdge = candidateEdges[Random.Range(0, candidateEdges.Count)];
                Vector3 spawnPos = Vector3.zero;
                switch (chosenEdge)
                {
                    case 0: spawnPos = new Vector3(Random.Range(minScreenX, maxScreenX), minScreenY - 1f, 0); break;
                    case 1: spawnPos = new Vector3(Random.Range(minScreenX, maxScreenX), maxScreenY + 1f, 0); break;
                    case 2: spawnPos = new Vector3(minScreenX - 1f, Random.Range(minScreenY, maxScreenY), 0); break;
                    case 3: spawnPos = new Vector3(maxScreenX + 1f, Random.Range(minScreenY, maxScreenY), 0); break;
                }

                Vector3 targetPos = (Vector3)playerPos + (Vector3)(Random.insideUnitCircle * 2f);

                GameObject obj = ObjectPoolManager.Instance.GetObject(dnaHelixPrefab, Vector3.zero, Quaternion.identity);
                AudioManager.Instance.PlaySE(dnaHelixSE);
                var helix = obj.GetComponent<MadDNAHelix>();
                if (helix != null)
                {
                    helix.Initialize(spawnPos, targetPos, dnaBridgeBulletPrefab, status.Data.attackPower);
                }

                await UniTask.Delay(TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
                elapsed += spawnInterval;
            }
        }

        private async UniTask ExecuteS1BlackHole(System.Threading.CancellationToken token)
        {
            if (blackHolePrefab == null) return;

            float duration = specialPhaseDuration;
            Vector3 center = Camera.main.ScreenToWorldPoint(
                new Vector3(Screen.width / 2f, Screen.height / 2f, Camera.main.nearClipPlane));
            center.z = 0;

            GameObject domainObj = null;
            Transform maskTransform = null;
            if (universeDomainPrefab != null)
            {
                domainObj = Instantiate(universeDomainPrefab, center, Quaternion.identity);
                AudioManager.Instance.PlaySE(expandUniverseSE);

                if (domainObj.transform.childCount > 0)
                {
                    maskTransform = domainObj.transform.GetChild(0);
                    maskTransform.localScale = Vector3.zero;

                    await AnimateDomainScale(maskTransform, Vector3.zero, Vector3.one * 10f, 0.4f, token);

                    await UniTask.Delay(System.TimeSpan.FromSeconds(0.2f), cancellationToken: token);

                    await AnimateDomainScale(maskTransform, Vector3.one * 15f, Vector3.one * 100f, 1f, token);
                }
            }

            if (madSpriteRenderer != null)
            {
                FadeMadSprite(madSpriteRenderer, 1f, 0f, 0.5f, token).Forget();
            }

            // 背景が完全に宇宙になってから、ブラックホールを生成する
            AudioManager.Instance.PlaySE(generateBlackHoleSE);

            var obj = ObjectPoolManager.Instance.GetObject(blackHolePrefab, center, Quaternion.identity);
            var bh = obj.GetComponent<MadBlackHole>();
            if (bh != null) bh.Initialize(duration);

            SpawnEdgeBulletsForBlackHole(duration, center, token).Forget();

            await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: token);

            if (madSpriteRenderer != null)
            {
                await FadeMadSprite(madSpriteRenderer, 0f, 1f, 0.5f, token);
            }

            if (maskTransform != null)
            {
                await AnimateDomainScale(maskTransform, maskTransform.localScale, Vector3.zero, 1f, token);
                Destroy(domainObj);
            }

            await UniTask.Delay(TimeSpan.FromSeconds(0.5f), cancellationToken: token);
        }

        private async UniTask AnimateDomainScale(Transform target, Vector3 startScale, Vector3 endScale, float duration, CancellationToken token)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                target.localScale = Vector3.Lerp(startScale, endScale, elapsed / duration);
                await UniTask.Yield(token);
            }
            target.localScale = endScale;
        }

        private async UniTask FadeMadSprite(SpriteRenderer sr, float startAlpha, float endAlpha, float duration, System.Threading.CancellationToken token)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;

                // 毎フレーム現在の色を読み取る（被弾の赤色をかき消さないため）
                Color c = sr.color;
                c.a = Mathf.Lerp(startAlpha, endAlpha, elapsed / duration);
                sr.color = c;

                await UniTask.Yield(token);
            }

            Color finalColor = sr.color;
            finalColor.a = endAlpha;
            sr.color = finalColor;
        }

        private async UniTaskVoid SpawnEdgeBulletsForBlackHole(float duration, Vector3 center, CancellationToken token)
        {
            if (blackHoleSuckBulletPrefab == null) return;

            float startTime = Time.time;
            var suckBullets = new System.Collections.Generic.List<GameObject>();

            while (Time.time - startTime < duration)
            {
                // 画面四辺の一つからランダムにスポーン
                int edge = Random.Range(0, 4);
                float edgeX, edgeY;
                switch (edge)
                {
                    case 0: edgeX = Random.Range(minScreenX, maxScreenX); edgeY = maxScreenY + 1f; break;
                    case 1: edgeX = Random.Range(minScreenX, maxScreenX); edgeY = minScreenY - 1f; break;
                    case 2: edgeX = minScreenX - 1f; edgeY = Random.Range(minScreenY, maxScreenY); break;
                    default: edgeX = maxScreenX + 1f; edgeY = Random.Range(minScreenY, maxScreenY); break;
                }

                Vector3 spawnPos = new Vector3(edgeX, edgeY, 0);
                Vector2 dir = ((Vector2)center - (Vector2)spawnPos).normalized;

                BulletPattern.FireLine(
                    blackHoleSuckBulletPrefab,
                    spawnPos,
                    1,
                    dir,
                    0f,
                    0,
                    status.Data.attackPower,
                    onSpawn: (obj) => { suckBullets.Add(obj); }
                );

                await UniTask.Delay(TimeSpan.FromSeconds(suckBulletSpawnInterval), cancellationToken: token);
            }

            suckBullets.RemoveAll(b => b == null || !b.activeInHierarchy);
            if (suckBullets.Count > 0)
            {
                FadeBullets(suckBullets).Forget();
            }
        }

        private async UniTask ExecuteS2ChainReaction(CancellationToken token)
        {
            if (atomBulletPrefab == null) return;

            float totalDuration = specialPhaseDuration;
            float elapsed = 0f;
            float fireCooldown = atomStopWaitTime + 3f;
            var spawnedBullets = new System.Collections.Generic.List<GameObject>();

            MoveRoutine(totalDuration, token).Forget();

            while (elapsed < totalDuration && !token.IsCancellationRequested)
            {
                for (int i = 0; i < atomBulletCount; i++)
                {
                    if (i == 0) AudioManager.Instance.PlaySE(atomBulletSE);

                    float angle = (360f / atomBulletCount) * i;
                    Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                    float randomSpeed = Random.Range(atomBulletSpeedMin, atomBulletSpeedMax);

                    BulletPattern.FireLine(
                        atomBulletPrefab, transform.position, 1, dir, randomSpeed, 0,
                        status.Data.attackPower,
                        onSpawn: (obj) =>
                        {
                            var atom = obj.GetComponent<MadAtomBullet>();
                            if (atom != null) atom.InitializeAtom(neutronBulletPrefab, status);
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null) { b.useReflection = true; b.usePenetration = true; b.ApplyPhysicsSetting(); }
                            spawnedBullets.Add(obj);
                        }
                    );
                }

                await UniTask.Delay(TimeSpan.FromSeconds(atomStopWaitTime), cancellationToken: token);
                elapsed += atomStopWaitTime;
                if (elapsed >= totalDuration || token.IsCancellationRequested) break;

                if (neutronBulletPrefab != null)
                {
                    Vector2 neutronDir = Vector2.down;
                    var atoms = FindObjectsByType<MadAtomBullet>(FindObjectsSortMode.None);
                    float minDist = float.MaxValue;
                    foreach (var a in atoms)
                    {
                        if (!a.gameObject.activeSelf) continue;
                        float d = Vector2.Distance(transform.position, a.transform.position);
                        if (d < minDist) { minDist = d; neutronDir = ((Vector2)a.transform.position - (Vector2)transform.position).normalized; }
                    }

                    AudioManager.Instance.PlaySE(neutronBulletSE);

                    BulletPattern.FireLine(
                        neutronBulletPrefab, transform.position, 1, neutronDir, neutronBulletSpeed, 0,
                        status.Data.attackPower,
                        onSpawn: (obj) =>
                        {
                            var neutron = obj.GetComponent<MadNeutronBullet>();
                            if (neutron != null) neutron.InitializeNeutron(neutronBulletPrefab, status);
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null) { b.useReflection = true; b.usePenetration = true; b.ApplyPhysicsSetting(); }
                        }
                    );
                }

                float waitTime = 3f;
                await UniTask.Delay(TimeSpan.FromSeconds(waitTime), cancellationToken: token);
                elapsed += waitTime;
            }

            FadeBullets(spawnedBullets).Forget();
        }

        private async UniTask ExecuteS3DemonCore(CancellationToken token)
        {
            if (demonCorePrefab == null) return;

            float totalDuration = specialPhaseDuration;
            float totalElapsed = 0f;

            bool alive = true;
            while (alive && totalElapsed < totalDuration && !token.IsCancellationRequested)
            {
                float remainingDuration = totalDuration - totalElapsed;
                using var phaseCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                phaseCts.CancelAfter(TimeSpan.FromSeconds(remainingDuration));
                var phaseToken = phaseCts.Token;

                try
                {
                    await EscapePhase(escapeDuration, phaseToken);
                    totalElapsed += escapeDuration;
                }
                catch (System.OperationCanceledException) { break; }

                if (phaseToken.IsCancellationRequested) break;

                try
                {
                    float safeMarginX = (maxScreenX - minScreenX) * 0.25f;
                    float safeMarginY = (maxScreenY - minScreenY) * 0.25f;
                    float clampedX = Mathf.Clamp(transform.position.x, minScreenX + safeMarginX, maxScreenX - safeMarginX);
                    float clampedY = Mathf.Clamp(transform.position.y, minScreenY + safeMarginY, maxScreenY - safeMarginY);

                    float moveTime = 0.5f;
                    float t2 = 0f;
                    Vector3 startPos = transform.position;
                    Vector3 targetPos = new Vector3(clampedX, clampedY, 0);
                    while (t2 < moveTime && !phaseToken.IsCancellationRequested)
                    {
                        t2 += Time.deltaTime;
                        transform.position = Vector3.Lerp(startPos, targetPos, t2 / moveTime);
                        await UniTask.Yield(phaseToken);
                    }
                    totalElapsed += moveTime;
                }
                catch (System.OperationCanceledException) { break; }

                if (phaseToken.IsCancellationRequested) break;

                bool resetRequested = false;
                bool killTriggered = false;

                var coreObj = ObjectPoolManager.Instance.GetObject(
                    demonCorePrefab, transform.position + transform.up * 1.5f, Quaternion.identity);
                var core = coreObj.GetComponent<MadDemonCore>();

                if (core != null)
                {
                    var playerObj = GameObject.FindGameObjectWithTag("Player");
                    core.Initialize(this.transform, playerObj != null ? playerObj.transform : null, greenOverlayRenderer, demonCoreSE, demonCoreDuration);
                    core.OnResetRequested = () => resetRequested = true;
                    core.OnKillTriggered = () => { killTriggered = true; alive = false; };
                }

                float coreElapsed = 0f;
                bool timeUp = false;

                // ランダム移動のための初期方向とタイマー
                float slowEscapeSpeed = escapeSpeed * 0.5f;
                float dirChangeInterval = 2.0f;
                float dirTimer = dirChangeInterval;
                Vector2 slowEscapeDir = Random.insideUnitCircle.normalized;

                while (!resetRequested && !killTriggered && !token.IsCancellationRequested)
                {
                    float dt = Time.deltaTime;
                    coreElapsed += dt;
                    dirTimer += dt;

                    if (core != null && core.IsBroken)
                    {
                        await UniTask.Yield(token);
                        continue;
                    }

                    if (dirTimer >= dirChangeInterval)
                    {
                        dirTimer = 0f;
                        slowEscapeDir = Random.insideUnitCircle.normalized;
                    }

                    float wallMargin = 2f;
                    if (transform.position.x < minScreenX + wallMargin && slowEscapeDir.x < 0f)
                        slowEscapeDir.x = Mathf.Abs(slowEscapeDir.x);
                    else if (transform.position.x > maxScreenX - wallMargin && slowEscapeDir.x > 0f)
                        slowEscapeDir.x = -Mathf.Abs(slowEscapeDir.x);

                    if (transform.position.y < minScreenY + wallMargin && slowEscapeDir.y < 0f)
                        slowEscapeDir.y = Mathf.Abs(slowEscapeDir.y);
                    else if (transform.position.y > maxScreenY - wallMargin && slowEscapeDir.y > 0f)
                        slowEscapeDir.y = -Mathf.Abs(slowEscapeDir.y);

                    Vector3 nextPos = transform.position + (Vector3)(slowEscapeDir.normalized * slowEscapeSpeed * dt);
                    nextPos.x = Mathf.Clamp(nextPos.x, minScreenX + 0.2f, maxScreenX - 0.2f);
                    nextPos.y = Mathf.Clamp(nextPos.y, minScreenY + 0.2f, maxScreenY - 0.2f);

                    transform.position = nextPos;

                    bool coreFinished = coreElapsed >= demonCoreDuration;
                    if (totalElapsed + coreElapsed >= totalDuration && !coreFinished)
                    {
                        break;
                    }

                    await UniTask.Yield(token);
                }
                totalElapsed += coreElapsed;

                if (!killTriggered && totalElapsed >= totalDuration)
                    timeUp = true;

                if (coreObj.activeSelf && !killTriggered)
                    ObjectPoolManager.Instance.Release(coreObj, 0f);

                if (greenOverlayRenderer != null)
                {
                    Color c = greenOverlayRenderer.color;
                    c.a = 0f;
                    greenOverlayRenderer.color = c;
                }

                if (timeUp || token.IsCancellationRequested) break;

                // 壊された（リセット要求）場合は、数秒立ち止まってから再展開へ（逃げフェーズへ戻る）
                if (resetRequested)
                {
                    float standStillDuration = 2.0f;
                    float standStillElapsed = 0f;
                    while (standStillElapsed < standStillDuration && totalElapsed < totalDuration && !token.IsCancellationRequested)
                    {
                        float dt = Time.deltaTime;
                        standStillElapsed += dt;
                        totalElapsed += dt;
                        await UniTask.Yield(token);
                    }
                }
            }
        }

        private async UniTask EscapePhase(float duration, CancellationToken token)
        {
            float elapsed = 0f;
            float dirChangeInterval = 0.6f;
            float dirTimer = 0f;
            Vector2 escapeDir = Random.insideUnitCircle.normalized;

            Rigidbody2D rb = GetComponent<Rigidbody2D>();

            while (elapsed < duration && !token.IsCancellationRequested)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                dirTimer += dt;

                if (dirTimer >= dirChangeInterval)
                {
                    dirTimer = 0f;
                    escapeDir = Random.insideUnitCircle.normalized;
                }

                float wallMargin = 2f;
                if (transform.position.x < minScreenX + wallMargin && escapeDir.x < 0f)
                    escapeDir.x = Mathf.Abs(escapeDir.x);
                else if (transform.position.x > maxScreenX - wallMargin && escapeDir.x > 0f)
                    escapeDir.x = -Mathf.Abs(escapeDir.x);
                if (transform.position.y < minScreenY + wallMargin && escapeDir.y < 0f)
                    escapeDir.y = Mathf.Abs(escapeDir.y);
                else if (transform.position.y > maxScreenY - wallMargin && escapeDir.y > 0f)
                    escapeDir.y = -Mathf.Abs(escapeDir.y);

                Vector3 nextPos = transform.position + (Vector3)(escapeDir.normalized * escapeSpeed * dt);
                // 万が一すり抜け防止のための最終クランプ
                nextPos.x = Mathf.Clamp(nextPos.x, minScreenX + 0.2f, maxScreenX - 0.2f);
                nextPos.y = Mathf.Clamp(nextPos.y, minScreenY + 0.2f, maxScreenY - 0.2f);


                transform.position = nextPos;

                await UniTask.Yield(token);
            }

            if (rb != null) rb.linearVelocity = Vector2.zero;
        }
    }
}
