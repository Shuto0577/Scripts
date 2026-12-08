using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 手のアイテムを使い続けている間（モップ・スポンジでこすっている間など）だけ出るエフェクト。
    /// アイテムのプレハブの中で、エフェクトを出したい場所（モップの頭など）に置いた ParticleSystem の親に付ける。
    /// この下にある ParticleSystem（子の ParticleSystem も含む）をまとめてオン・オフする。
    ///
    /// 再生は止めずに Emission（粒を出すかどうか）だけを切り替える。止めた瞬間に出ていた粒は消えずに自然に消えていく。
    /// 「最後に使われた時刻」で止めるので、離した通知が届かなくても出しっぱなしで固まらない（FoodPourEffect と同じ考え方）。
    /// 使っていることの通知はプレイヤー側の ItemUseEffects が送る。
    /// </summary>
    public class ItemUsingParticles : MonoBehaviour
    {
        [Tooltip("使い続ける操作が途切れてから粒を止めるまでの猶予（秒）。" +
                 "長押し中の1フレームの取りこぼしで途切れて見えないよう、わずかに持たせる")]
        [SerializeField, Min(0f)] private float _stopDelay = 0.15f;

        private ParticleSystem[] _systems;

        /// <summary>最後に使われた時刻＋猶予。粒を出していない間は負の値</summary>
        private float _emitHoldUntil = -1f;

        private void Awake()
        {
            _systems = GetComponentsInChildren<ParticleSystem>(true);
            Assert.IsTrue(_systems.Length > 0,
                $"[{name}] ItemUsingParticles の下に ParticleSystem が無いため、使っている間のエフェクトが出ない。");

            foreach (var system in _systems)
            {
                // ループしないと再生が Duration で終わり、それ以降は Emission を入れても粒が出ない
                if (!system.main.loop)
                    Debug.LogError($"[{name}] 使っている間のエフェクト「{system.name}」の Looping がオフのため、" +
                                   "途中から出なくなる。Looping をオンにすること。", system);
            }
        }

        private void OnEnable()
        {
            // 粒を出さない状態で再生しておき、使っている間だけ Emission を入れる。
            // 持ち替えで非表示にされると再生が止まるため、表示されるたびに再生し直す。
            SetEmission(false);
            foreach (var system in _systems) system.Play(false);
        }

        private void OnDisable()
        {
            _emitHoldUntil = -1f;
            SetEmission(false);
        }

        /// <summary>使っている最中であることを伝える。使っているフレームに毎回呼ぶ。</summary>
        public void NotifyUsing()
        {
            if (_emitHoldUntil < 0f) SetEmission(true);
            _emitHoldUntil = Time.time + _stopDelay;
        }

        /// <summary>
        /// 粒を出し始めるのは NotifyUsing、止めるのはここだけが行う。
        /// 止める判定を呼び出し側に持たせると、視線を外した・持ち替えた等の経路ごとに止め忘れが起きるため。
        /// </summary>
        private void LateUpdate()
        {
            if (_emitHoldUntil < 0f || Time.time <= _emitHoldUntil) return;

            _emitHoldUntil = -1f;
            SetEmission(false);
        }

        private void SetEmission(bool enabled)
        {
            foreach (var system in _systems)
            {
                var emission = system.emission;
                emission.enabled = enabled;
            }
        }
    }
}
