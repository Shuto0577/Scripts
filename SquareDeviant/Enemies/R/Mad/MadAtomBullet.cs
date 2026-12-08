using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using Random = UnityEngine.Random;

namespace SquareWar
{

    public class MadAtomBullet : BulletExploder
    {
        [Header("原子カプセル固有設定")]
        [SerializeField] private float brakeTime = 2.0f;
        [SerializeField] private int chainCount = 3;
        [SerializeField] private float chainBulletSpeed = 12f;
        private GameObject _neutronBulletPrefab;
        private EnemyStatus _sourceStatus;

        public void InitializeAtom(GameObject neutronPrefab, EnemyStatus srcStatus)
        {
            _neutronBulletPrefab = neutronPrefab;
            _sourceStatus = srcStatus;
            BrakeRoutine().Forget();
        }

        protected override void ApplyDifficultySettings()
        {
            explosionRadius = baseExplosionRadius;
            explosionDamage = baseExplosionDamage;

            switch (DifficultyManager.Instance.CurrentDifficulty)
            {
                case DifficultyManager.DifficultyLevel.Easy:
                    explosionRadius = 2.5f;
                    explosionDamage = (int)(baseExplosionDamage * 0.5f);
                    break;
                case DifficultyManager.DifficultyLevel.Normal:
                    // baseに従う
                    break;
                case DifficultyManager.DifficultyLevel.Hard:
                    explosionRadius = 3.5f;
                    explosionDamage = (int)(baseExplosionDamage * 1.5f);
                    break;
            }
        }

        private async UniTaskVoid BrakeRoutine()
        {
            var token = this.GetCancellationTokenOnDestroy();
            float elapsed = 0f;
            Vector2 initialVelocity = rb.linearVelocity;

            while (elapsed < brakeTime)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / brakeTime;
                rb.linearVelocity = Vector2.Lerp(initialVelocity, Vector2.zero, t);
                await UniTask.Yield(token);
            }

            rb.linearVelocity = Vector2.zero;
        }

        protected override void OnTriggerEnter2D(Collider2D other)
        {
            if (!HasExploded && other.GetComponent<MadNeutronBullet>() != null)
            {
                Explode();
                return;
            }

            base.OnTriggerEnter2D(other);
        }


        public override void Explode()
        {
            if (HasExploded) return;
            ExplodeAsync().Forget();
        }

        private async UniTaskVoid ExplodeAsync()
        {
            HasExploded = true;

            if (rb != null) rb.linearVelocity = Vector2.zero;

            if (useExplodeDamage)
            {
                if (warningEffect != null)
                {
                    EffectManager.Instance.PlayWarning(warningEffect, transform.position, warningDuration, explosionRadius, transform);
                }
            }


            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                // 親クラスの起爆タイミングと同期させることで、予告から爆発までの時間を正確に合わせる
                float blinkEndTime = Time.time + warningDuration;
                bool isRed = false;
                Color originalColor = sr.color;

                while (Time.time < blinkEndTime)
                {
                    isRed = !isRed;
                    sr.color = isRed ? Color.red : originalColor;


                    bool isCanceled = await UniTask.Delay(100, cancellationToken: this.GetCancellationTokenOnDestroy()).SuppressCancellationThrow();
                    if (isCanceled) return;
                }
                sr.color = originalColor;
            }
            else
            {
                bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(warningDuration), cancellationToken: this.GetCancellationTokenOnDestroy()).SuppressCancellationThrow();
                if (isCanceled) return;
            }



            if (useExplodeDamage)
            {
                ExecuteExplosionDamageAndEffect();
            }

            // 爆発後に二次攻撃を発生させ、回避をより困難にする
            if (_neutronBulletPrefab != null && _sourceStatus != null)
            {
                for (int i = 0; i < chainCount; i++)
                {
                    float angle = Random.Range(0f, 360f);
                    Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

                    BulletPattern.FireLine(
                        _neutronBulletPrefab, transform.position, 1, dir, chainBulletSpeed, 0, _sourceStatus.Data.attackPower,
                        onSpawn: (obj) =>
                        {
                            var neutron = obj.GetComponent<MadNeutronBullet>();
                            if (neutron != null) neutron.InitializeNeutron(_neutronBulletPrefab, _sourceStatus);
                            var b = obj.GetComponent<BulletBase>();
                            if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                        }
                    );
                }
            }

            Deactivate();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
        }
    }
}
