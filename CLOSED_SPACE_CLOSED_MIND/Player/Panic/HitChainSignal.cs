using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 指標6: 回避失敗
    /// 直近の一定時間に、被弾で失った HP の割合（最大 HP に対する割合の合計）を測る。
    /// 被弾そのものは PanicDetector が <see cref="RecordHit"/> で、失った HP の割合と一緒に記録する。
    ///
    /// 以前は「直近5秒の被弾回数」で数えていたが、TBoss は攻撃の間隔（約5.5秒）が時間幅とほぼ同じで続けて数えにくく、
    /// クラゲの触手は本体と別々に動くので「攻撃1回」と結び付けられなかった。失った HP なら攻撃の回数を数えずに済み、
    /// どのボスにも同じ形で使える（劣勢・被弾がストレスと結び付くことに基づく）。
    /// 1回分の被弾（TBoss の通常攻撃で約20%）は誰にでも起きるので、それを超えた分からスコアを上げる。
    /// 回復しても失った分は減らさない（避け損ねた量を測るため）。
    /// </summary>
    [Serializable]
    public class HitChainSignal : PanicSignal
    {
        // 裏付けの確信度は下の段（不安と成績の関係は弱く、測ったのはよける動作ではなく成績全体）。
        // ボスの攻撃の「結果」でもあり、高くすると「当たる→焦り度が上がる→さらに攻める」のハメになるので低く抑える
        private const float DefaultWeight = 0.3f;

        [Tooltip("失った HP を合計する直近の時間幅（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _window = 15f;

        [Tooltip(
            "この割合（最大 HP に対する、0〜1）までは数えない。1回の被弾は誰にでも起きるため。TBoss の通常攻撃1回が約0.2"
        )]
        [SerializeField]
        [Range(0f, 1f)]
        private float _ignoredLostRatio = 0.2f;

        [Tooltip("直近の時間幅でこの割合（0〜1）以上失ったら満点")]
        [SerializeField]
        [Range(0.01f, 1f)]
        private float _fullLostRatio = 0.45f;

        // 判定ウィンドウ内の被弾（時刻と失った HP の割合、古い順）
        private readonly Queue<(float Time, float LostRatio)> _hits =
            new Queue<(float Time, float LostRatio)>();
        private float _lostRatio;

        public HitChainSignal()
            : base(DefaultWeight) { }

        public override PanicCategory Category => PanicCategory.DefenseBreakdown;

        public override string DisplayName => "回避失敗";

        public override float Score =>
            Mathf.Clamp01(
                (_lostRatio - _ignoredLostRatio)
                    / Mathf.Max(_fullLostRatio - _ignoredLostRatio, 0.0001f)
            );

        public override float RawValue => _lostRatio * 100f;

        public override string RawValueUnit => "直近失ったHP%";

        /// <summary>直近の時間幅で失った HP の割合（0〜1）。</summary>
        public float LostRatio => _lostRatio;

        /// <summary>
        /// 避けられたはずの被弾をした時に、失った HP の割合（最大 HP に対する、0〜1）を渡して呼ぶ。
        /// 掴み中の継続ダメージなど、避けようのないダメージは呼ぶ側で除く。
        /// </summary>
        public void RecordHit(float lostRatio)
        {
            if (lostRatio <= 0f)
                return;

            bool wasCounting = Score > 0f;
            _hits.Enqueue((Time.time, lostRatio));
            _lostRatio += lostRatio;
            if (!wasCounting && Score > 0f)
            {
                RaiseDetected();
            }
        }

        /// <summary>判定ウィンドウより古い被弾を捨てる。</summary>
        public override void Tick(PanicContext context, float deltaTime)
        {
            while (_hits.Count > 0 && Time.time - _hits.Peek().Time > _window)
            {
                _lostRatio -= _hits.Dequeue().LostRatio;
            }
            if (_hits.Count == 0)
                _lostRatio = 0f;
        }
    }
}
