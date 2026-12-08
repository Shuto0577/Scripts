using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 指標7: 武器の空回し
    /// 交戦中、狙った武器にうまく切り替えられず、余分に切り替えた回数を数える。
    ///
    /// 切り替えてから一定時間変えなかったら「その武器を選び終えた」とみなし、そこまでの切替回数から、
    /// 選び始めた武器から選び終えた武器までの最短の回数を引いた分を「余分な切替」とする。
    /// 押した回数そのものを数えると、遠い武器へ冷静に送る操作まで上がってしまうため。
    /// 切替そのものは PanicDetector が <see cref="RecordSwitch"/> で記録する（入力による切替だけ）。
    /// </summary>
    [Serializable]
    public class WeaponThrashSignal : PanicSignal
    {
        // 裏付けの確信度は中の段（脅威で選択肢を行き来しやすくなるが、1研究で一部だけ合う：Laycock et al., 2024）。
        // 1つでは「焦り」に届かない高さにする
        private const float DefaultWeight = 0.45f;

        [Tooltip("最後の切替からこの秒数変えなかったら、その武器を選び終えたとみなす")]
        [SerializeField]
        [Min(0.1f)]
        private float _settleSeconds = 2f;

        [Tooltip("余分な切替を数える直近の時間幅（秒）。選び終えた時刻で数える")]
        [SerializeField]
        [Min(0.1f)]
        private float _window = 10f;

        [Tooltip("直近の時間幅で余分な切替がこの回数以上なら満点")]
        [SerializeField]
        [Min(1)]
        private int _maxExtraSwitches = 3;

        // 選び終えた時刻と、その時の余分な切替回数（古い順）
        private readonly Queue<(float time, int extra)> _settled =
            new Queue<(float time, int extra)>();

        // Time.time は EditMode で進まないため、経過時間は Tick の deltaTime で数える
        private float _clock;
        private float _sinceLastSwitch;

        // 選んでいる途中の切替（選び始めてからの回数と、選び始めた武器から何本進んだか）
        private int _pendingSwitches;
        private int _pendingNetSteps;
        private int _pendingOwnedCount;

        private int _extraInWindow;

        public WeaponThrashSignal()
            : base(DefaultWeight) { }

        public override PanicCategory Category => PanicCategory.Indecision;

        // デバッグUIの名前欄に収まるよう、ほかの指標と同じ4文字にしている（指標としての呼び名は「武器の空回し」）
        public override string DisplayName => "武器切替";

        public override float Score => Mathf.Clamp01((float)_extraInWindow / _maxExtraSwitches);

        public override float RawValue => _extraInWindow;

        public override string RawValueUnit => "直近の余分な切替数";

        /// <summary>
        /// 交戦中にプレイヤーの入力で武器が切り替わった時に呼ぶ。
        /// </summary>
        /// <param name="direction">次の武器へ送ったら +1、前の武器へ戻したら -1</param>
        /// <param name="ownedWeaponCount">切り替えの輪に並んでいる（入手済みの）武器の本数</param>
        public void RecordSwitch(int direction, int ownedWeaponCount)
        {
            _pendingSwitches++;
            _pendingNetSteps += direction;
            _pendingOwnedCount = ownedWeaponCount;
            _sinceLastSwitch = 0f;
        }

        public override void Tick(PanicContext context, float deltaTime)
        {
            _clock += deltaTime;

            if (_pendingSwitches > 0)
            {
                _sinceLastSwitch += deltaTime;
                if (_sinceLastSwitch >= _settleSeconds)
                {
                    SettleSelection();
                }
            }

            while (_settled.Count > 0 && _clock - _settled.Peek().time > _window)
            {
                _extraInWindow -= _settled.Dequeue().extra;
            }
        }

        /// <summary>
        /// 武器の輪の上で、選び始めた武器から選び終えた武器まで行くのに要る最短の切替回数。
        /// 次へ送っても前へ戻しても1本ずつ進むので、近いほうの向きの本数になる。
        /// </summary>
        public static int MinimumSwitches(int netSteps, int ownedWeaponCount)
        {
            if (ownedWeaponCount <= 1)
                return 0;

            int forward = ((netSteps % ownedWeaponCount) + ownedWeaponCount) % ownedWeaponCount;
            return Mathf.Min(forward, ownedWeaponCount - forward);
        }

        private void SettleSelection()
        {
            int extra = _pendingSwitches - MinimumSwitches(_pendingNetSteps, _pendingOwnedCount);
            ClearPending();
            if (extra <= 0)
                return;

            _settled.Enqueue((_clock, extra));
            _extraInWindow += extra;
            RaiseDetected();
        }

        private void ClearPending()
        {
            _pendingSwitches = 0;
            _pendingNetSteps = 0;
            _pendingOwnedCount = 0;
        }
    }
}
