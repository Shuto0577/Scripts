using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;

namespace SquareWar
{
    public class MadBlackHole : MonoBehaviour
    {
        [Header("引力設定")]
        [SerializeField] private float pullStrength = 50f;
        [SerializeField] private float affectRadius = 30f;
        [SerializeField] private float minDistance = 0.5f;
        [SerializeField] private float instantKillRadius = 0.8f;

        [Header("演出設定")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private float rotationSpeed = 120f;

        [Header("アニメーション設定")]
        [Tooltip("最大まで膨らんだ時のシェーダーの Radius 値（歪みの強さ）")]
        [SerializeField] private float targetShaderRadius = 0.9f;

        [Tooltip("最大まで膨らんだ時のコアの大きさ（CoreRadius）")]
        [SerializeField] private float targetCoreRadius = 0.05f;

        [Tooltip("最大まで膨らんだ時の歪みの適用範囲（DistortionRange）")]
        [SerializeField] private float targetDistortionRange = 0.5f;

        [Header("SE設定")]
        [SerializeField] private AudioClip blackHoleLoopSE;

        private Material _material;

        private static readonly int RadiusProp = Shader.PropertyToID("_Radius");
        private static readonly int CoreRadiusProp = Shader.PropertyToID("_CoreRadius");
        private static readonly int DistortionRangeProp = Shader.PropertyToID("_DistortionRange");

        private float _duration;
        private bool _isActive = false;

        private static LayerMask _targetMask;
        private CharacterStatus _caughtPlayer;

        private AudioSource _audioSource;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            _targetMask = LayerMask.GetMask("Player", "EnemyBullet");

            if (spriteRenderer != null) _material = spriteRenderer.material;

            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = true;
            _audioSource.spatialBlend = 0;
        }

        public void Initialize(float duration)
        {
            _duration = duration;
            _isActive = true;

            SpawnAnimationRoutine().Forget();

            if (blackHoleLoopSE != null && _audioSource != null)
            {
                _audioSource.clip = blackHoleLoopSE;
                _audioSource.Play();
            }
            BlackHoleRoutine().Forget();
        }

        private void FixedUpdate()
        {
            if (!_isActive) return;

            transform.Rotate(0, 0, rotationSpeed * Time.fixedDeltaTime);
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, affectRadius, _targetMask);
            bool playerFoundThisFrame = false;

            foreach (var hit in hits)
            {
                if (hit == null) continue;

                bool isPlayer = hit.CompareTag("Player");
                Rigidbody2D rb = hit.GetComponent<Rigidbody2D>();
                if (rb == null) rb = hit.GetComponentInParent<Rigidbody2D>();
                if (rb == null) continue;

                Vector2 toCenter = (Vector2)transform.position - rb.position;
                float distance = Mathf.Max(toCenter.magnitude, minDistance);
                Vector2 tangentDir = new Vector2(-toCenter.y, toCenter.x).normalized;

                float distanceRatio = Mathf.Clamp(distance / 10f, 0.1f, 1.5f);
                float tangentWeight = distanceRatio * 2.0f;
                float inwardWeight = 1.0f / distanceRatio;

                if (isPlayer)
                {
                    playerFoundThisFrame = true;
                    _caughtPlayer = hit.GetComponent<CharacterStatus>();
                    if (_caughtPlayer == null) _caughtPlayer = hit.GetComponentInParent<CharacterStatus>();

                    if (_caughtPlayer != null)
                    {
                        Vector2 pullDir = (tangentDir * tangentWeight + toCenter.normalized * inwardWeight).normalized;
                        float suctionSpeed = Mathf.Clamp(pullStrength / distance, 2.0f, 12.0f);
                        _caughtPlayer.ApplyExternalVelocity(pullDir * suctionSpeed);

                        if (distance <= instantKillRadius) _caughtPlayer.TakeDamage(int.MaxValue);
                    }
                }
                else
                {
                    Vector2 swirlDir = (tangentDir * tangentWeight + toCenter.normalized * inwardWeight).normalized;
                    Vector2 currentDir = rb.linearVelocity.normalized;
                    if (currentDir == Vector2.zero) currentDir = toCenter.normalized;

                    Vector2 newDir = Vector3.Slerp(currentDir, swirlDir, Time.fixedDeltaTime * 6f).normalized;
                    float currentSpeed = rb.linearVelocity.magnitude;
                    float accel = (pullStrength / distance) * Time.fixedDeltaTime;

                    float dynamicMaxSpeed = Mathf.Clamp(15f / distanceRatio, 8f, 30f);
                    currentSpeed = Mathf.Min(currentSpeed + accel, dynamicMaxSpeed);

                    rb.linearVelocity = newDir * currentSpeed;

                    if (distance <= instantKillRadius) ObjectPoolManager.Instance.Release(hit.gameObject);
                }
            }

            if (!playerFoundThisFrame && _caughtPlayer != null)
            {
                _caughtPlayer.ApplyExternalVelocity(Vector2.zero);
                _caughtPlayer = null;
            }
        }

        private async UniTaskVoid SpawnAnimationRoutine()
        {
            var token = this.GetCancellationTokenOnDestroy();

            float startRadius = 100f;
            if (_material != null)
            {
                if (_material.HasProperty(RadiusProp)) _material.SetFloat(RadiusProp, startRadius);
                if (_material.HasProperty(CoreRadiusProp)) _material.SetFloat(CoreRadiusProp, 0f);
                if (_material.HasProperty(DistortionRangeProp)) _material.SetFloat(DistortionRangeProp, 0f);
            }

            float spawnDuration = 1.5f;
            float elapsed = 0f;

            while (elapsed < spawnDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / spawnDuration;

                float curve = Mathf.Sin(t * Mathf.PI * 0.5f);

                if (_material != null)
                {
                    if (_material.HasProperty(RadiusProp))
                    {
                        float currentRadius = Mathf.Lerp(startRadius, targetShaderRadius, curve);
                        _material.SetFloat(RadiusProp, currentRadius);
                    }

                    if (_material.HasProperty(CoreRadiusProp))
                    {
                        float currentCore = Mathf.Lerp(0f, targetCoreRadius, curve);
                        _material.SetFloat(CoreRadiusProp, currentCore);
                    }

                    if (_material.HasProperty(DistortionRangeProp))
                    {
                        float currentRange = Mathf.Lerp(0f, targetDistortionRange, curve);
                        _material.SetFloat(DistortionRangeProp, currentRange);
                    }
                }

                await UniTask.Yield(token);
            }

            if (_material != null)
            {
                if (_material.HasProperty(RadiusProp)) _material.SetFloat(RadiusProp, targetShaderRadius);
                if (_material.HasProperty(CoreRadiusProp)) _material.SetFloat(CoreRadiusProp, targetCoreRadius);
                if (_material.HasProperty(DistortionRangeProp)) _material.SetFloat(DistortionRangeProp, targetDistortionRange);
            }
        }

        private async UniTaskVoid BlackHoleRoutine()
        {
            var token = this.GetCancellationTokenOnDestroy();
            await UniTask.Delay(System.TimeSpan.FromSeconds(_duration), cancellationToken: token);

            _isActive = false;

            if (_caughtPlayer != null)
            {
                _caughtPlayer.ApplyExternalVelocity(Vector2.zero);
                _caughtPlayer = null;
            }

            // フェード中に親が消されるなどのキャンセルに対応するため。
            using var fadeCts = new System.Threading.CancellationTokenSource();
            await DespawnAnimationRoutine(fadeCts.Token);

            ObjectPoolManager.Instance.Release(gameObject, 0f);
        }

        private async UniTask DespawnAnimationRoutine(System.Threading.CancellationToken token)
        {
            float elapsed = 0f;
            float fadeTime = 0.5f;

            float startRadius = 100f;
            float startVol = _audioSource != null ? _audioSource.volume : 1f;
            Color startColor = spriteRenderer != null ? spriteRenderer.color : Color.white;

            try
            {
                while (elapsed < fadeTime && !token.IsCancellationRequested)
                {
                    elapsed += Time.deltaTime;
                    float t = elapsed / fadeTime;
                    float curve = Mathf.Sin(t * Mathf.PI * 0.5f);

                    if (_material != null)
                    {
                        if (_material.HasProperty(RadiusProp))
                            _material.SetFloat(RadiusProp, Mathf.Lerp(targetShaderRadius, startRadius, curve));

                        if (_material.HasProperty(CoreRadiusProp))
                            _material.SetFloat(CoreRadiusProp, Mathf.Lerp(targetCoreRadius, 0f, curve));

                        if (_material.HasProperty(DistortionRangeProp))
                            _material.SetFloat(DistortionRangeProp, Mathf.Lerp(targetDistortionRange, 0f, curve));
                    }

                    if (spriteRenderer != null)
                    {
                        Color c = startColor;
                        c.a = Mathf.Lerp(1f, 0f, curve);
                        spriteRenderer.color = c;
                    }

                    if (_audioSource != null && _audioSource.isPlaying)
                    {
                        _audioSource.volume = Mathf.Lerp(startVol, 0f, curve);
                    }

                    await UniTask.Yield(token);
                }
            }
            catch (System.OperationCanceledException) { }
            finally
            {
                if (_audioSource != null)
                {
                    _audioSource.Stop();
                    _audioSource.volume = startVol;
                }
            }
        }

        private void OnDisable()
        {
            _isActive = false;

            if (_caughtPlayer != null)
            {
                _caughtPlayer.ApplyExternalVelocity(Vector2.zero);
                _caughtPlayer = null;
            }

            if (spriteRenderer != null)
            {
                Color c = spriteRenderer.color;
                c.a = 1f;
                spriteRenderer.color = c;
            }
        }
    }
}
