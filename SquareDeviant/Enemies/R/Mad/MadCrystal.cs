using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;

namespace SquareWar
{
    [RequireComponent(typeof(DestructibleObject))]
    public class MadCrystal : MonoBehaviour
    {
        [SerializeField] private GameObject splitBulletPrefab;
        [SerializeField] private int splitCount = 7;
        [SerializeField] private EffectDataSO splitEffect;

        private EnemyStatus _sourceStatus;
        private float _splitSpeed;
        private DestructibleObject _destructible;
        private bool _isDestroyed = false;
        private HashSet<GameObject> _processedBullets = new HashSet<GameObject>();

        private void Awake()
        {
            _destructible = GetComponent<DestructibleObject>();
        }

        private void OnEnable()
        {
            _isDestroyed = false;
            // プール再利用時に以前の弾記録をリセットするため。
            _processedBullets.Clear();
            if (_destructible != null)
            {
                _destructible.OnDestroyed += HandleDestroyed;
            }
        }

        private void OnDisable()
        {
            if (_destructible != null)
            {
                _destructible.OnDestroyed -= HandleDestroyed;
            }
        }

        public void Initialize(EnemyStatus sourceStatus, float splitSpeed)
        {
            _sourceStatus = sourceStatus;
            _splitSpeed = splitSpeed;
        }

        private void HandleDestroyed()
        {
            _isDestroyed = true;
        }

        private void Update()
        {
            if (_isDestroyed) return;
            // 物理レイヤーによる無効化を避けるため手動で判定。
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 1.0f);
            foreach (var hit in hits)
            {
                if (hit.CompareTag("EnemyBullet")
                    && hit.GetComponent<MadSpectralBulletMarker>() == null
                    && !_processedBullets.Contains(hit.gameObject))
                {
                    _processedBullets.Add(hit.gameObject);

                    var rb = hit.GetComponent<Rigidbody2D>();
                    Vector2 incidentVelocity = rb != null ? rb.linearVelocity : Vector2.down;

                    hit.gameObject.SetActive(false);

                    DelayedSplit(incidentVelocity, hit.gameObject).Forget();

                    return;
                }
            }
        }

        private async UniTaskVoid DelayedSplit(Vector2 incidentVelocity, GameObject bulletObj)
        {
            EffectManager.Instance.PlayEffect(splitEffect, transform.position);
            await UniTask.Delay(500, cancellationToken: this.GetCancellationTokenOnDestroy());

            if (_isDestroyed) return;

            TriggerSpectralSplit(incidentVelocity);

            if (bulletObj != null)
            {
                ObjectPoolManager.Instance.Release(bulletObj, 0f);
            }

            // DestructibleObjectの持つBreak処理を走らせるため。
            if (_destructible != null)
            {
                _destructible.TakeDamage(999999);
            }
        }

        private void TriggerSpectralSplit(Vector2 incidentVelocity)
        {
            if (splitBulletPrefab != null && _sourceStatus != null)
            {
                Vector3 pos = transform.position;

                Vector2 baseDir = -incidentVelocity.normalized;
                if (baseDir == Vector2.zero) baseDir = Vector2.down;

                float angleStep = 15f;
                float startAngle = -((splitCount - 1) * angleStep) / 2f;

                for (int i = 0; i < splitCount; i++)
                {
                    float currentAngleOffset = startAngle + (i * angleStep);
                    Vector2 fireDir = Quaternion.Euler(0, 0, currentAngleOffset) * baseDir;

                    BulletPattern.FireLine(
                        splitBulletPrefab,
                        pos,
                        1,
                        fireDir,
                        _splitSpeed,
                        0,
                        _sourceStatus.Data.attackPower,
                        onSpawn: (obj) =>
                        {
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null)
                            {
                                b.useGravity = false;
                                b.usePenetration = true;
                                b.useReflection = true;
                                b.ApplyPhysicsSetting();
                            }

                            // クリスタルがこの弾に再度反応しないようにするためマーカーを付与する。
                            if (obj.GetComponent<MadSpectralBulletMarker>() == null)
                                obj.AddComponent<MadSpectralBulletMarker>();

                            // sr.colorはシェーダーのHDR発光色には効かないため、materialプロパティを直接操作する。
                            float hue = (float)i / splitCount;
                            Color baseColor = Color.HSVToRGB(hue, 1f, 1f);
                            Color hdrColor = baseColor * 3f;

                            var sr = obj.GetComponentInChildren<SpriteRenderer>();
                            if (sr != null)
                            {
                                sr.color = baseColor;
                                if (sr.material.HasProperty("_GlowColor"))
                                    sr.material.SetColor("_GlowColor", hdrColor);
                            }
                        }
                    );
                }
            }
        }
    }
}
