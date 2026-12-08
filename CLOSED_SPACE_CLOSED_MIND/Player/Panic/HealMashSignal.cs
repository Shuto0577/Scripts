using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 指標8: 回復の連打
    /// 交戦中、HP がもう満タンなのに回復の食べ物のキー（1/2/3）を押した回数を、直近の時間幅で数える。
    /// HP が減って回復ばかり意識し、何回押せば足りるかを考えずに押す「必要量を超えた回復の押下」を測る。
    /// 食べた瞬間に回復するので、足りる回数より多く押した分は、必ず満タンの時の押下になる。
    /// 押下そのものは PanicDetector が <see cref="RecordPress"/> で記録する。
    ///
    /// 押した回数ではなく必要量を超えた分を数えるのは、ストレス下では必要以上に守りへ力をかけるという研究
    /// （Pavlíčková et al., 2024）に合わせるため。減ったHPを戻すための押下は、何回続けても数えない。
    /// </summary>
    [Serializable]
    public class HealMashSignal : PanicSignal
    {
        // 裏付けの確信度は中の段（狙いと同じ種類の失敗が増える研究はあるが：Pavlíčková et al., 2024、
        // ボタンで防ぐ課題では差が出なかった：Lemmens et al., 2021）。1つでは「焦り」に届かない高さにする
        private const float DefaultWeight = 0.45f;

        [Tooltip("押下を数える直近の時間幅（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _window = 3f;

        [Tooltip("直近の時間幅で、満タンの時の押下がこの回数以上なら満点")]
        [SerializeField]
        [Min(1)]
        private int _maxExcessCount = 3;

        // 判定ウィンドウ内の、満タンの時の押下時刻（古い順）
        private readonly Queue<float> _excessPressTimes = new Queue<float>();

        public HealMashSignal()
            : base(DefaultWeight) { }

        public override PanicCategory Category => PanicCategory.DefenseBreakdown;

        public override string DisplayName => "回復連打";

        public override float Score =>
            Mathf.Clamp01((float)_excessPressTimes.Count / _maxExcessCount);

        public override float RawValue => _excessPressTimes.Count;

        public override string RawValueUnit => "直近満タン押下数";

        /// <summary>交戦中に回復の食べ物のキーが押された時に呼ぶ。</summary>
        /// <param name="wasHpFull">押す直前に HP が満タンだったか（食べた結果ではなく、押す前の状態）</param>
        public void RecordPress(bool wasHpFull)
        {
            if (!wasHpFull)
                return;

            _excessPressTimes.Enqueue(Time.time);
            RaiseDetected();
        }

        public override void Tick(PanicContext context, float deltaTime)
        {
            while (_excessPressTimes.Count > 0 && Time.time - _excessPressTimes.Peek() > _window)
            {
                _excessPressTimes.Dequeue();
            }
        }
    }
}
