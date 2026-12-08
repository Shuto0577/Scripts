using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 化け物のアニメーションの決まったコマで音を鳴らす、AnimationEvent の受け口。
    /// Animator と同じ GameObject に付ける（AnimationEvent はそこにしか届かないため）。
    ///
    /// イベントの設定は Function を選ぶだけ（PlayFootstep・PlayNeckCrack・PlayEat・PlayVoice・StompImpact・ExcrementDrop）。
    /// 鳴らす音と鳴らし方の設定は MonsterSoundSet（データ）が持つ。
    /// </summary>
    public class AnimationSoundEvents : MonoBehaviour
    {
        [Tooltip("この化け物の音のデータ")]
        [SerializeField] private MonsterSoundSet _soundSet;

        [Tooltip("音を鳴らす位置。空ならこの GameObject の位置（足元など別の場所から鳴らしたいときだけ入れる）")]
        [SerializeField] private Transform _soundOrigin;

        private void Awake()
        {
            if (_soundSet == null)
                Debug.LogError($"[音] {name} の AnimationSoundEvents に MonsterSoundSet が未設定のため、アニメーションの音が鳴らない。", this);
        }

        public void PlayFootstep(AnimationEvent animationEvent) => Play(animationEvent, set => set.Footstep);

        public void PlayNeckCrack(AnimationEvent animationEvent) => Play(animationEvent, set => set.NeckCrack);

        public void PlayEat(AnimationEvent animationEvent) => Play(animationEvent, set => set.Eat);

        public void PlayVoice(AnimationEvent animationEvent) => Play(animationEvent, set => set.Voice);

        public void PlayAttackVoice(AnimationEvent animationEvent) => Play(animationEvent, set => set.AttackVoice);
        
        public void PlayScream(AnimationEvent animationEvent) => Play(animationEvent, set => set.Scream);

        /// <summary>
        /// 地団太で床を叩く音。破片を飛ばす CaringTargetMessEmitter.StompImpact と同じ名前にして、
        /// 1つのイベントで音と破片の両方が出るようにしている（AnimationEvent は同じ GameObject の同名メソッドすべてに届く）。
        /// </summary>
        public void StompImpact(AnimationEvent animationEvent) => Play(animationEvent, set => set.Stomp);

        /// <summary>
        /// 排せつ音。排泄物を生成する StillHumanBehaviour.ExcrementDrop と同じ名前にして、
        /// 1つのイベントで音と排泄物の両方が出るようにしている（StompImpact と同じ仕組み）。
        /// </summary>
        public void ExcrementDrop(AnimationEvent animationEvent) => Play(animationEvent, set => set.Excrete);

        private void Play(AnimationEvent animationEvent, System.Func<MonsterSoundSet, SoundCue> pick)
        {
            if (_soundSet == null) return; // Awake でエラーを出している

            // Blend Tree で混ぜている弱い方のクリップから届いたイベントは鳴らさない（足音の重なり防止）
            if (animationEvent.isFiredByAnimator && animationEvent.animatorClipInfo.weight < _soundSet.MinClipWeight) return;

            Vector3 position = _soundOrigin != null ? _soundOrigin.position : transform.position;
            WorldSoundPlayer.Play(pick(_soundSet), position, this);
        }
    }
}
