using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プロテクターを所持している間にダメージを受けたとき、シールドの演出（ProtectorShieldImpact プレハブ）を出す。
    ///
    /// 当たった瞬間のプレイヤーの目の位置を中心に、攻撃してきた側へレンズを向けて置く。
    /// その場に置くだけでプレイヤーには追従させない（吹き飛ばされてもシールドは当たった場所に残って消える）。
    /// 見た目（レンズのフェード・エネルギーの分散）はすべてプレハブ側で調整する。
    /// </summary>
    [RequireComponent(typeof(PlayerStats))]
    public class ProtectorShieldEffect : MonoBehaviour
    {
        [Tooltip("_Caring Failures/Prefabs/Effect/ProtectorShieldImpact（ルートの ParticleSystem）")]
        [SerializeField] private ParticleSystem _impactEffect;

        [Header("SE")]
        [Tooltip("Protectorが発動したときに再生するSE")]
        [SerializeField] private SoundCue _protectorSound;

        private PlayerStats _stats;
        private Transform _eye;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _eye = PlayerEyePoint.Find(this);
            if (_eye == null)
                Debug.LogError($"[ProtectorShield] 視点基準（タグ {PlayerEyePoint.Tag}）が子に見つからないため、プレイヤーの原点に出す。", this);
        }

        private void OnEnable() => _stats.OnDamageTaken += HandleDamageTaken;

        private void OnDisable() => _stats.OnDamageTaken -= HandleDamageTaken;

        private void HandleDamageTaken(Vector3? incomingDirection)
        {
            // プロテクター（インベントリに入れている間だけ効く軽減）が効いているときだけ出す
            if (_stats.EquipmentDamageReductionRate <= 0f) return;
            Play(incomingDirection);
        }

        [ContextMenu("確認：正面からの攻撃でシールド演出を出す（再生中のみ）")]
        private void PlayFromFrontForCheck()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[ProtectorShield] 確認用の再生はプレイ中だけ使える。");
                return;
            }
            Play(-transform.forward);
        }

        /// <param name="incomingDirection">攻撃が進んできた向き（攻撃した側→プレイヤー）。null ならプレイヤーの正面から来たことにする</param>
        private void Play(Vector3? incomingDirection)
        {
            Vector3 center = _eye != null ? _eye.position : transform.position;
            WorldEffectPlayer.Play(_impactEffect, center, FacingAttacker(incomingDirection), this);
            WorldSoundPlayer.Play(_protectorSound, transform.position, this);
        }

        /// <summary>
        /// レンズ（+Z）を攻撃してきた側へ向ける。
        /// 水平方向だけで向ける：当たり判定の中心から接触点への向きは上下に大きく傾くことがあり、
        /// そのまま向けるとレンズが空や床を向いてしまうため。
        /// </summary>
        private Quaternion FacingAttacker(Vector3? incomingDirection)
        {
            Vector3 toAttacker = incomingDirection.HasValue ? -incomingDirection.Value : transform.forward;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude < 0.0001f) toAttacker = transform.forward;
            return Quaternion.LookRotation(toAttacker.normalized, Vector3.up);
        }
    }
}
