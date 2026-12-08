using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の攻撃がプレイヤーに当たったときのエフェクトを、攻撃の種類ごとに出す。AttackHitResolver と同じ物に付ける。
    /// 当たった瞬間に当たった位置へ出す（空振りでは出さない。AttackHitSounds と同じ）。
    /// </summary>
    [RequireComponent(typeof(AttackHitResolver))]
    public class AttackHitEffects : MonoBehaviour
    {
        [Tooltip("各エフェクトは、ParticleSystem の +Z（粒を出す向き）が化け物の側を向くように出す。" +
                 "Looping はオフにすること（1回で終わるエフェクト）")]
        [SerializeField] private ParticleSystem _punchHit;
        [SerializeField] private ParticleSystem _stabHit;
        [SerializeField] private ParticleSystem _sweepHit;
        [SerializeField] private ParticleSystem _nudgeHit;

        private AttackHitResolver _resolver;

        private void Awake()
        {
            _resolver = GetComponent<AttackHitResolver>();
        }

        private void OnEnable() => _resolver.PlayerHit += OnPlayerHit;

        private void OnDisable() => _resolver.PlayerHit -= OnPlayerHit;

        private void OnPlayerHit(HitInfo info)
        {
            ParticleSystem prefab = _resolver.CurrentAttack switch
            {
                AttackKind.Punch => _punchHit,
                AttackKind.Stab => _stabHit,
                AttackKind.Sweep => _sweepHit,
                AttackKind.Nudge => _nudgeHit,
                _ => null,
            };

            // 打撃の向きは化け物→プレイヤーなので、逆向き（当たった面から化け物の側）へ飛び散らせる
            Quaternion rotation = info.KnockbackDirection.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-info.KnockbackDirection)
                : Quaternion.identity;
            WorldEffectPlayer.Play(prefab, info.HitPoint, rotation, this);
        }
    }
}
