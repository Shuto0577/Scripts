using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 指標2: スパム
    /// 狙ったタイミング（防御が効く瞬間）に対する無駄な入力を数える。
    /// 剣の防御ボタンを押し直した時、前の押下から何も防いでいなければ（ガードもパリィも成立していなければ）、
    /// 前の押下を「無駄な押下」とし、直近の時間幅の中の無駄な押下の数を測る。
    /// 押下そのものは PanicDetector が <see cref="RecordPress"/> で記録する。
    ///
    /// 押す回数や速さではなく「防げなかった押下」を数えるのは、脅威の下で「押してはいけない時に押してしまう」
    /// 誤りが増えるという研究（Hashemi et al., 2019）に合わせるため。
    /// 早すぎる押下・攻撃が来ていない時の押下の両方が数えられ、攻撃に合わせて押した防御・パリィは数えない。
    /// </summary>
    [Serializable]
    public class GuardSpamSignal : PanicSignal
    {
        // 押し直しが続いて無駄な押下が1回出た時点で兆候として通知する
        private const int SignalWastedCount = 1;

        // 押し直しの間隔がこれより長い時は、焦った押し直しではなく別々の防御とみなして数えない
        private const float MaxRepressInterval = 1.5f;

        // 裏付けの確信度は下の段（狙いに合う研究はあるが、同じ型の課題で逆の結果もあり割れている）。
        // 他の指標と重なった時に効く低い信頼度にする
        private const float DefaultWeight = 0.3f;

        [Tooltip("直近の時間幅で、何も防がなかった押下がこの回数以上なら満点")]
        [SerializeField]
        [Min(1)]
        private int _maxWastedCount = 3;

        [Tooltip("無駄な押下を数える直近の時間幅（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _windowDuration = 1.5f;

        // 判定ウィンドウ内で無駄と分かった時刻（押し直した時刻、古い順）
        private readonly Queue<float> _wastedTimes = new Queue<float>();

        // まだ結果の分からない直前の押下
        private bool _hasPendingPress;
        private float _pendingPressTime;
        private int _pendingBlockedCount;

        private bool _isSignalActive;

        public GuardSpamSignal()
            : base(DefaultWeight) { }

        public override PanicCategory Category => PanicCategory.DefenseBreakdown;

        public override string DisplayName => "スパム";

        public override float Score => Mathf.Clamp01((float)_wastedTimes.Count / _maxWastedCount);

        public override float RawValue => _wastedTimes.Count;

        public override string RawValueUnit => "直近無駄押し数";

        /// <summary>直近の判定ウィンドウ内の、何も防がなかった押下の数</summary>
        public int WastedCount => _wastedTimes.Count;

        /// <summary>
        /// 交戦中に剣の防御ボタンが押された時に呼ぶ。
        /// </summary>
        /// <param name="blockedAttackCount">押した時点の <see cref="SwordController.BlockedAttackCount"/></param>
        public void RecordPress(int blockedAttackCount)
        {
            float now = Time.time;
            if (
                _hasPendingPress
                && now - _pendingPressTime <= MaxRepressInterval
                && blockedAttackCount == _pendingBlockedCount
            )
            {
                _wastedTimes.Enqueue(now);
            }

            _hasPendingPress = true;
            _pendingPressTime = now;
            _pendingBlockedCount = blockedAttackCount;
        }

        public override void Tick(PanicContext context, float deltaTime)
        {
            while (_wastedTimes.Count > 0 && Time.time - _wastedTimes.Peek() > _windowDuration)
            {
                _wastedTimes.Dequeue();
            }

            UpdateActiveState(ref _isSignalActive, _wastedTimes.Count >= SignalWastedCount);
        }
    }
}
