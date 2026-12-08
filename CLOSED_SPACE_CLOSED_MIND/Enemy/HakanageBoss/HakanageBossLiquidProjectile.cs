using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 液体攻撃の球形弾（コライダーは isTrigger）。水平投射＋重力落下で飛び、プレイヤー直撃で直接ダメージ＋毒、地面・障害物への着弾で毒エリアを生成する。
    /// 中ボスのプールで使い回すので、消える時は破棄せず中ボスへ返す。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class HakanageBossLiquidProjectile : MonoBehaviour
    {
        private Rigidbody _rb;
        private HakanageBossController _owner;
        private float _damageAreaDuration;
        private float _damageAreaInterval;
        private float _directDamage;
        private float _poisonDuration;
        private float _poisonDamagePerTick;
        private float _poisonTickInterval;
        private bool _hasLanded;

        // 着弾しないまま消えるまでの最大生存時間（秒）
        private const float MaxLifetime = 8f;
        private float _lifetime;

        [SerializeField]
        [Tooltip(
            "プレイヤーのレイヤー。ここで指定したレイヤーに衝突するとプレイヤーへの直接ダメージ＋毒付与を行う。"
        )]
        private LayerMask _playerLayer = ~0;

        [SerializeField]
        [Tooltip("ここで指定したレイヤーに衝突すると毒付与エリアを生成する。")]
        private LayerMask _obstacleLayer = ~0;

        [SerializeField]
        [Tooltip("プレイヤーに直撃したときに生成するヒットエフェクト。")]
        private GameObject _playerHitEffect;

        [SerializeField]
        [Tooltip("地面・障害物に着弾したときに落下点で生成する衝突エフェクト。")]
        private GameObject _landEffect;

        /// <summary>
        /// 液体弾を初期化して発射する。水平初速は spawnPos → targetPos（地面上の点）の落下時間から逆算する。
        /// damageArea* は着弾後の毒エリア、poison* は毒の設定（時間系はいずれも秒）。
        /// </summary>
        /// <param name="owner">撃った中ボス。消える時の戻し先と、毒エリアの出し元</param>
        public void Initialize(
            HakanageBossController owner,
            Vector3 spawnPos,
            Vector3 targetPos,
            float directDamage,
            float damageAreaDuration,
            float damageAreaInterval,
            float poisonDuration,
            float poisonDamagePerTick,
            float poisonTickInterval
        )
        {
            _owner = owner;
            _damageAreaDuration = damageAreaDuration;
            _damageAreaInterval = damageAreaInterval;
            _directDamage = directDamage;
            _poisonDuration = poisonDuration;
            _poisonDamagePerTick = poisonDamagePerTick;
            _poisonTickInterval = poisonTickInterval;
            _hasLanded = false;
            _lifetime = 0f;

            transform.position = spawnPos;

            if (_rb == null)
                _rb = GetComponent<Rigidbody>();
            _rb.useGravity = true;
            _rb.isKinematic = false;
            _rb.angularVelocity = Vector3.zero;

            // 水平投射の初速計算
            // 高低差 h = 発射位置.y - 着弾位置.y（ボスのほうが高い前提）
            float h = spawnPos.y - targetPos.y;
            float g = Mathf.Abs(Physics.gravity.y);

            Vector3 horizontalDiff = targetPos - spawnPos;
            horizontalDiff.y = 0f;
            float horizontalDist = horizontalDiff.magnitude;

            // h <= 0（発射位置が着弾点より低い）の場合はデフォルト速度で投げる
            float horizontalSpeed;
            if (h > 0.01f)
            {
                float fallTime = Mathf.Sqrt(2f * h / g);
                horizontalSpeed = fallTime > 0.001f ? horizontalDist / fallTime : 5f;
            }
            else
            {
                // 発射位置が低い場合は放物線投射（斜め45度相当）
                horizontalSpeed = Mathf.Sqrt(g * horizontalDist * 0.5f);
            }

            Vector3 horizontalDir =
                horizontalDiff.sqrMagnitude > 0.001f ? horizontalDiff.normalized : Vector3.forward;

            _rb.linearVelocity = horizontalDir * horizontalSpeed;
        }

        private void Update()
        {
            if (_hasLanded)
                return;

            _lifetime += Time.deltaTime;
            if (_lifetime >= MaxLifetime)
            {
                Finish();
            }
        }

        /// <summary>
        /// isTrigger = true のコライダーが他のコライダーに侵入したときに呼ばれる。
        /// </summary>
        private void OnTriggerEnter(Collider other)
        {
            if (_hasLanded)
                return;

            int hitLayer = 1 << other.gameObject.layer;

            if ((hitLayer & _playerLayer.value) != 0)
            {
                // プレイヤー直撃：直接ダメージ＋ヒットエフェクト＋毒付与
                // 毒付与エリアは生成しない
                if (other.TryGetComponent(out IDamageable damageable))
                {
                    damageable.TakeDamage(_directDamage, false);
                }
                else
                {
                    // コライダーが子オブジェクトにある場合も考慮
                    var damageableInParent = other.GetComponentInParent<IDamageable>();
                    if (damageableInParent != null)
                    {
                        damageableInParent.TakeDamage(_directDamage, false);
                    }
                }

                if (_playerHitEffect != null)
                {
                    // OnTriggerEnter では接触点が取れないため transform.position で代替
                    EffectPool.Play(_playerHitEffect, transform.position, Quaternion.identity);
                }

                var effectHandler = other.GetComponentInParent<PlayerStatusEffectHandler>();
                if (effectHandler != null)
                {
                    effectHandler.ApplyPoison(
                        _poisonDuration,
                        _poisonDamagePerTick,
                        _poisonTickInterval
                    );
                }

                Finish();
            }
            else if ((hitLayer & _obstacleLayer.value) != 0)
            {
                // 地面・障害物に着弾したら毒付与エリアを生成
                _hasLanded = true;

                // Triggerでは法線が取れないため、移動方向にRaycastを飛ばして着弾面の法線を取得する
                Vector3 moveDir = _rb.linearVelocity.normalized;
                Vector3 normal = Vector3.up; // デフォルトは上向き（床）
                Vector3 spawnPos = transform.position;

                // 念のため少し後ろからRayを飛ばす
                if (
                    Physics.Raycast(
                        transform.position - moveDir * 0.5f,
                        moveDir,
                        out RaycastHit hit,
                        2f,
                        _obstacleLayer
                    )
                )
                {
                    normal = hit.normal;
                    spawnPos = hit.point;
                }

                if (_landEffect != null)
                {
                    // エフェクトは上(+Y)を面の外向きとして作ってあるので、着弾した床や壁の向きに合わせる
                    EffectPool.Play(
                        _landEffect,
                        spawnPos,
                        Quaternion.FromToRotation(Vector3.up, normal)
                    );
                }

                SpawnPoisonArea(spawnPos, normal);
                Finish();
            }
        }

        private void Finish()
        {
            _hasLanded = true;
            // 撃った中ボスが消えた後は返す先が無いので破棄する
            if (_owner != null)
                _owner.ReleaseLiquid(this);
            else
                Destroy(gameObject);
        }

        private void SpawnPoisonArea(Vector3 position, Vector3 normal)
        {
            if (_owner == null)
                return;

            // 地面（上向き）を基準に作られたプレハブを、着弾した壁や床の角度（法線）に合わせる
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal);

            // 壁の中や床下に埋まらないよう、法線方向にわずかに浮かせて生成
            Vector3 spawnPos = position + normal * 0.05f;
            HakanageBossPoisonArea area = _owner.SpawnPoisonArea(spawnPos, rotation);
            if (area == null)
                return;

            area.Initialize(
                _owner,
                _damageAreaDuration,
                _damageAreaInterval,
                _poisonDuration,
                _poisonDamagePerTick,
                _poisonTickInterval,
                _playerLayer
            );
        }
    }
}
