using UnityEngine;
using UnityEngine.Assertions;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace CaringFailures
{
    /// <summary>
    /// 同じ物の ParticleSystem の粒を、シールドのレンズ面（ShieldLensShape の球面）に貼り付けて流す。
    /// 毎フレーム、粒の位置を球面へ戻し、速度を面に沿う向きへ曲げる（速さは変えない）。
    /// 着弾点から面に沿って打ち出すと、レンズの曲面をなぞって縁へ広がっていく。
    /// レンズの縁を越えた粒は消す（レンズの外へ回り込んで裏側に出ないように）。
    ///
    /// 粒の見た目・数・速さ・揺らぎ（Noise）などは ParticleSystem 側でそのまま調整する。
    /// 編集中のプレビューでも貼り付くよう、編集中はエディタの更新ごとに処理する。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(ParticleSystem))]
    public class ParticlesOnSphereSurface : MonoBehaviour
    {
        [Tooltip("貼り付ける先のレンズ")]
        [SerializeField] private ShieldLensShape _lens;
        [Tooltip("レンズの縁からどれだけ（度）はみ出したら消すか")]
        [SerializeField, Min(0f)] private float _edgeMargin = 3f;

        private ParticleSystem _system;
        private ParticleSystem.Particle[] _buffer;

        private void OnEnable()
        {
            _system = GetComponent<ParticleSystem>();
            Assert.IsNotNull(_lens, $"[シールド] {name} の貼り付け先レンズが未設定。");
#if UNITY_EDITOR
            // 編集中の Update はシーンが変わったときしか呼ばれず、パーティクルのプレビューに付いていけないため
            if (!Application.isPlaying) EditorApplication.update += Constrain;
#endif
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            EditorApplication.update -= Constrain;
#endif
        }

        private void LateUpdate()
        {
            if (Application.isPlaying) Constrain();
        }

        private void Constrain()
        {
            if (_lens == null || _system == null) return;

            int max = _system.main.maxParticles;
            if (_buffer == null || _buffer.Length < max) _buffer = new ParticleSystem.Particle[max];

            int count = _system.GetParticles(_buffer);
            if (count == 0) return;

            bool local = _system.main.simulationSpace == ParticleSystemSimulationSpace.Local;
            Transform lensTransform = _lens.transform;
            Vector3 center = lensTransform.position;
            Vector3 axis = lensTransform.forward;
            float radius = _lens.Radius;
            float maxAngle = _lens.CoverAngle + _edgeMargin;

            for (int i = 0; i < count; i++)
            {
                Vector3 position = local ? transform.TransformPoint(_buffer[i].position) : _buffer[i].position;
                Vector3 offset = position - center;
                float distance = offset.magnitude;
                if (distance < 0.0001f) continue;

                Vector3 normal = offset / distance;
                if (Vector3.Angle(axis, normal) > maxAngle)
                {
                    _buffer[i].remainingLifetime = 0f;
                    continue;
                }

                Vector3 velocity = local ? transform.TransformVector(_buffer[i].velocity) : _buffer[i].velocity;
                float speed = velocity.magnitude;
                Vector3 tangent = velocity - Vector3.Dot(velocity, normal) * normal;
                if (tangent.sqrMagnitude > 0.000001f) velocity = tangent.normalized * speed;

                position = center + normal * radius;
                _buffer[i].position = local ? transform.InverseTransformPoint(position) : position;
                _buffer[i].velocity = local ? transform.InverseTransformVector(velocity) : velocity;
            }

            _system.SetParticles(_buffer, count);
        }
    }
}
