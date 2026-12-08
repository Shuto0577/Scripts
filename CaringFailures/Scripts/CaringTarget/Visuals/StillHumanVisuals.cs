using UnityEngine;

namespace CaringFailures
{
    [RequireComponent(typeof(Animator))]
    public class StillHumanVisuals : CaringTargetVisuals
    {
        /// <summary>体のアニメーションを持つレイヤー。顔だけの Face Layer と分かれている</summary>
        private const int BaseLayerIndex = 0;

        /// <summary>待機へ引き戻すときのブレンド時間（秒）。瞬時に切り替えると姿勢が飛んで見える</summary>
        private const float BaseIdleBlendDuration = 0.1f;

        /// <summary>顔だけのレイヤー（Face Layer）。Animator のレイヤー順で Base Layer の次</summary>
        private const int FaceLayerIndex = 1;

        /// <summary>居眠りの出入りで顔のレイヤーを消す・戻す時間（秒）。瞬時だと表情が飛んで見える</summary>
        private const float FaceLayerFadeDuration = 0.25f;

        [SerializeField] private Animator _animator;

        protected override void Awake()
        {
            base.Awake();
            if (_animator == null) _animator = GetComponent<Animator>();
        }

        /// <summary>
        /// 居眠り中は顔のレイヤーの重みを0にし、眠りの全身アニメーション（白目）に顔を専有させる。
        /// 表情のフラグを1つずつ下ろす方式だと、ルンルン・噴火・撫でた時の気持ちいい顔・顔の仕草など
        /// 顔のレイヤーに入るものを増やすたびに漏れが出るため、レイヤーごと止める。
        /// ジャンプスケア等の演出中は演出が顔のレイヤーを使う（NoEye）ので止めない。
        /// </summary>
        private void Update()
        {
            bool isNapping = StatusController.HasStatus(StatusType.Napping) && !IsPerformanceLocked;
            float current = _animator.GetLayerWeight(FaceLayerIndex);
            float step = Time.deltaTime / FaceLayerFadeDuration;
            _animator.SetLayerWeight(FaceLayerIndex, Mathf.MoveTowards(current, isNapping ? 0f : 1f, step));
        }

        protected override void ApplyFloat(int hash, float value) => _animator.SetFloat(hash, value);
        protected override void ApplyBool(int hash, bool value) => _animator.SetBool(hash, value);
        protected override void ApplyTrigger(int hash) => _animator.SetTrigger(hash);

        /// <summary>
        /// 共通の表情フラグに加え、StillHuman 独自の座り込み（IsSitting）も下ろす。
        /// 演出のロックは前の行動の終了処理より先に掛かることがあり、そのときは終了処理の「立ち上がる」が書けないため、
        /// ここで下ろさないと座ったまま叫ぶ・追いかけることになる。
        /// </summary>
        protected override void ClearStatusFlags()
        {
            base.ClearStatusFlags();
            ApplyBool(StillHumanAnimHashes.IsSitting, false);
        }

        protected override void ApplyResetTriggers()
        {
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger) _animator.ResetTrigger(parameter.nameHash);
            }
        }

        protected override void ApplyBaseIdle()
        {
            _animator.CrossFade(StillHumanAnimHashes.State_BaseIdle, BaseIdleBlendDuration, BaseLayerIndex);
        }

        public override bool IsBaseLayerPlaying(int stateHash, out float normalizedTime)
        {
            AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);
            if (current.shortNameHash == stateHash)
            {
                normalizedTime = current.normalizedTime;
                return true;
            }

            normalizedTime = 0f;
            return _animator.IsInTransition(BaseLayerIndex)
                   && _animator.GetNextAnimatorStateInfo(BaseLayerIndex).shortNameHash == stateHash;
        }

        /// <summary>
        /// 体のレイヤーで再生中の指定ステートのクリップから、指定した名前のアニメーションイベントの位置（再生位置 0〜1）を読み取る。
        /// 行動の区切り（壁を殴って割る瞬間など）を、クリップに置いたイベントを唯一の定義元として決めるために使う。
        /// 指定ステートに入りきっていない、またはクリップにそのイベントが無ければ false。
        /// </summary>
        public bool TryGetPlayingEventTime(int stateHash, string functionName, out float normalizedTime)
        {
            normalizedTime = 0f;
            if (_animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).shortNameHash != stateHash) return false;

            AnimatorClipInfo[] clips = _animator.GetCurrentAnimatorClipInfo(BaseLayerIndex);
            if (clips.Length == 0) return false;

            AnimationClip clip = clips[0].clip;
            foreach (AnimationEvent clipEvent in clip.events)
            {
                if (clipEvent.functionName != functionName) continue;

                normalizedTime = clipEvent.time / clip.length;
                return true;
            }

            return false;
        }

        // ---------------- 時間で駆動する演出（ゲームオーバー）用 ----------------

        /// <summary>
        /// Animator が持っているクリップのうち、指定した名前のアニメーションイベントを含むものを探す。
        /// 演出の区切りの時刻は、クリップに置いたイベントを唯一の定義元として読み取るために使う。
        /// </summary>
        public AnimationClip FindClipWithEvent(string functionName)
        {
            var controller = _animator.runtimeAnimatorController;
            if (controller == null) return null;

            foreach (AnimationClip clip in controller.animationClips)
            {
                foreach (AnimationEvent clipEvent in clip.events)
                {
                    if (clipEvent.functionName == functionName) return clip;
                }
            }

            return null;
        }

        /// <summary>
        /// 体のステートを、指定した時刻の姿勢で止めて表示する。
        /// Animator 自体の再生は止め（speed 0）、時刻はこちらが毎フレーム指定する。
        /// 演出をコマ送り・巻き戻しして確認できるようにするため。
        /// </summary>
        public void PosePerformanceStateAt(int stateHash, float normalizedTime)
        {
            _animator.speed = 0f;
            _animator.Play(stateHash, BaseLayerIndex, normalizedTime);
        }

        /// <summary>
        /// 体のステートを、Animator を止めずに頭から普通に再生する。
        /// 時間で駆動する演出（PosePerformanceStateAt）へ入る前に、ステートの再生速度を読み取るために使う。
        /// </summary>
        public void PlayPerformanceState(int stateHash)
        {
            _animator.speed = 1f;
            _animator.Play(stateHash, BaseLayerIndex, 0f);
        }

        /// <summary>
        /// 指定ステートに Animator ウィンドウで設定された再生速度（Speed × Multiplier）を読み取る。
        /// 指定ステートがまだ再生されていなければ false。
        /// Animator を止めている間（PosePerformanceStateAt）に読むと、止めた速さが混ざるかどうかを確かめられないため、
        /// PlayPerformanceState で普通に再生している間に読むこと。
        /// </summary>
        public bool TryGetPlayingStateSpeed(int stateHash, out float speed)
        {
            AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);
            speed = info.speed * info.speedMultiplier;
            return info.shortNameHash == stateHash;
        }
    }
}
