using UnityEngine;
using Cysharp.Threading.Tasks;

namespace SquareWar
{
    public class MadBrownianBullet : BulletBase
    {
        private Vector2 _currentVelocity;
        private float _timeSinceLastChange = 0f;

        [Header("ブラウン運動設定")]
        [SerializeField] private float baseSpeed = 1f;
        [SerializeField] private float maxSpeedMultiplier = 5f;
        [SerializeField] private float directionChangeIntervalBase = 0.01f;

        // Dynamic + 重力0 で速度を直接制御するためオーバーライドする。
        public override void ApplyPhysicsSetting()
        {
            if (rb == null) return;
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            if (coll != null) coll.isTrigger = true;
            rb.freezeRotation = true;
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            // オブジェクトプールでの再利用時にフェードアウト等で透明化されたままになるのを防ぐ
            var srs = GetComponentsInChildren<SpriteRenderer>();
            foreach (var sr in srs)
            {
                Color c = sr.color;
                c.a = 1f;
                sr.color = c;
            }

            Initialize();
        }

        public void Initialize()
        {
            float angle = Random.Range(0f, 360f);
            _currentVelocity = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            _timeSinceLastChange = 0f;

            BrownianRoutine().Forget();
        }

        protected override void OnTriggerEnter2D(Collider2D other)
        {
            bool wasEdgeWall = other.CompareTag("EdgeWall");
            float speedBefore = rb != null ? rb.linearVelocity.magnitude : 0f;

            base.OnTriggerEnter2D(other);

            // EdgeWall反射後に速度を維持するため同期する。
            if (wasEdgeWall && useReflection && rb != null && rb.linearVelocity.magnitude > 0.01f)
            {
                _currentVelocity = rb.linearVelocity.normalized;
            }
        }

        private async UniTaskVoid BrownianRoutine()
        {
            var token = this.GetCancellationTokenOnDestroy();
            while (gameObject != null && gameObject.activeSelf)
            {
                float dt = Time.deltaTime;
                _timeSinceLastChange += dt;

                float tempRatio = MadHeater.GlobalTemperature / 100f;
                float currentSpeed = baseSpeed * (1f + (maxSpeedMultiplier - 1f) * tempRatio);

                // 動きをより激しく・不規則にするため、温度が高いほど方向転換の間隔を短くする。
                float currentChangeInterval = Mathf.Max(0.05f, directionChangeIntervalBase * (1f - tempRatio * 0.8f));

                if (_timeSinceLastChange >= currentChangeInterval)
                {
                    _timeSinceLastChange = 0f;
                    // ブルブル震えるように見せるため、ランダムに方向を少し変える。
                    float deviateAngle = Random.Range(-30f, 30f);
                    _currentVelocity = Quaternion.Euler(0, 0, deviateAngle) * _currentVelocity;
                }

                if (rb != null)
                {
                    rb.linearVelocity = _currentVelocity * currentSpeed;

                    float angleDeg = Mathf.Atan2(_currentVelocity.y, _currentVelocity.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.AngleAxis(angleDeg - 90f, Vector3.forward);
                }

                await UniTask.Yield(token);
            }
        }
    }
}
