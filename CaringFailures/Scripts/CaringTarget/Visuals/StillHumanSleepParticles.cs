using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 実際に眠っている間（StillHumanBehaviour.IsAsleep）だけ、このオブジェクトと子のパーティクル（zzZ・泡）を放出させる。
    /// 起きたら放出だけを止め、出ているものはそのまま上がって消えるに任せる。
    ///
    /// Sleeping のクリップで放出量をキーにし、ステートを抜けたら Write Defaults で 0 に戻す方式では、
    /// 起きた後も放出が止まらなかったため、Animator に頼らず眠っているかどうかから直接決める。
    /// 起き方（自然・怒り覚醒・ジャンプスケアやゲームオーバーでの中断）に関係なく止まる。
    ///
    /// 放出量そのものは各 Particle System の Emission の Rate over Time に設定しておく（ここではオン・オフだけ切り替える）。
    /// </summary>
    public class StillHumanSleepParticles : MonoBehaviour
    {
        private StillHumanBehaviour _behaviour;
        private ParticleSystem[] _particles;
        private bool _isEmitting;

        private void Awake()
        {
            _behaviour = GetComponentInParent<StillHumanBehaviour>();
            _particles = GetComponentsInChildren<ParticleSystem>(true);

            Assert.IsNotNull(_behaviour, $"[{name}] StillHuman の子に置かないと、眠っているかが分からない。");
            if (_particles.Length == 0) Debug.LogError($"[{name}] 自分にも子にも Particle System が無いため、何も出せない。", this);

            SetEmitting(false);
        }

        private void Update()
        {
            bool isAsleep = _behaviour.IsAsleep;
            if (isAsleep != _isEmitting) SetEmitting(isAsleep);
        }

        private void SetEmitting(bool emitting)
        {
            _isEmitting = emitting;
            foreach (ParticleSystem particle in _particles)
            {
                ParticleSystem.EmissionModule emission = particle.emission;
                emission.enabled = emitting;
            }
        }
    }
}
