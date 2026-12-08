using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 餌袋を傾けている間、袋の口から餌を流し落とす演出。餌袋のプレハブに付ける。
    ///
    /// TrailRenderer ではなく ParticleSystem を使っている。Trailは1本のリボンが
    /// 1つのTransformを追う表現なので、粒が降り注ぐ見た目にはならないため。
    ///
    /// 「押している間だけtrue」のフラグを持たせず、最後に要求された時刻で判定している。
    /// ボタンを離した通知が届かなくても必ず止まるため、出しっぱなしで固まることがない
    /// （PlayerHands の傾け要求と同じ考え方）。
    /// </summary>
    public class FoodPourEffect : MonoBehaviour
    {
        [Tooltip("袋の口に置く、餌の粒を出す ParticleSystem。" +
                 "Shape=Cone、Gravity Modifier=1、Looping=ON、Play On Awake=OFF で設定する")]
        [SerializeField] private ParticleSystem _particles;

        [Tooltip("流し込み要求が途切れてから粒の放出を止めるまでの猶予（秒）。" +
                 "長押し中の1フレームの取りこぼしで途切れて見えないよう、わずかに持たせる")]
        [SerializeField] private float _stopDelay = 0.1f;

        /// <summary>最後に流し込みを要求された時刻。放出していない間は負の値</summary>
        private float _pourHoldUntil = -1f;

        private void Awake()
        {
            Assert.IsNotNull(_particles, "[FoodPourEffect] 餌の粒の ParticleSystem が未設定のため、" +
                                         "流し込みの演出が出ない。");
        }

        /// <summary>
        /// 流し込み中であることを伝える。盛り付けが成立したフレームに毎回呼ぶ。
        /// </summary>
        /// <param name="landingPoint">餌が落ちる先（容器の盛り付け位置）</param>
        public void NotifyPouring(Vector3 landingPoint)
        {
            _pourHoldUntil = Time.time + _stopDelay;

            // 粒は ParticleSystem のローカル+Z方向へ出るため、落下先へ向けて傾ける。
            // 距離が短く重力もかかるので、厳密な弾道計算までは要らない。
            Vector3 toLanding = landingPoint - _particles.transform.position;
            if (toLanding.sqrMagnitude > 0.0001f)
                _particles.transform.rotation = Quaternion.LookRotation(toLanding);

            if (!_particles.isPlaying) _particles.Play();
        }

        /// <summary>
        /// 放出の開始は NotifyPouring が行い、停止はここだけが行う。
        /// 止める判定を呼び出し側に持たせると、視線を外した・満杯になった・袋が空になった等の
        /// 経路ごとに止め忘れが発生するため。
        /// </summary>
        private void LateUpdate()
        {
            if (_pourHoldUntil < 0f) return; // 放出していない
            if (Time.time <= _pourHoldUntil) return;

            _pourHoldUntil = -1f;
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
