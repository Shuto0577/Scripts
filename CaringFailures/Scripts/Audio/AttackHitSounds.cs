using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の攻撃がプレイヤーに当たったときの音を、攻撃の種類ごとに鳴らす。AttackHitResolver と同じ物に付ける。
    /// 振った瞬間ではなく当たった瞬間に鳴らす（アニメーションイベントで鳴らすと空振りでも鳴ってしまうため）。
    /// </summary>
    [RequireComponent(typeof(AttackHitResolver))]
    public class AttackHitSounds : MonoBehaviour
    {
        [SerializeField] private SoundCue _punchHit;
        [SerializeField] private SoundCue _stabHit;
        [SerializeField] private SoundCue _sweepHit;
        [SerializeField] private SoundCue _nudgeHit;

        private AttackHitResolver _resolver;

        private void Awake()
        {
            _resolver = GetComponent<AttackHitResolver>();
        }

        private void OnEnable() => _resolver.PlayerHit += OnPlayerHit;

        private void OnDisable() => _resolver.PlayerHit -= OnPlayerHit;

        private void OnPlayerHit(HitInfo info)
        {
            SoundCue cue = _resolver.CurrentAttack switch
            {
                AttackKind.Punch => _punchHit,
                AttackKind.Stab => _stabHit,
                AttackKind.Sweep => _sweepHit,
                AttackKind.Nudge => _nudgeHit,
                _ => null,
            };
            WorldSoundPlayer.Play(cue, info.HitPoint, this);
        }
    }
}
