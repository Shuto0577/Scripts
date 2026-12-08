using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 照明をときどきちらつかせるホラー演出。ちらつかせたい Light と同じオブジェクトに付ける。
    ///
    /// 触るのは明るさ（intensity）だけで、Light.enabled には手を出さない。
    /// 点いているか消えているかは RoomLight が持つ状態であり、ここで奪うと
    /// スイッチの状態と実際の明るさが食い違う。
    ///
    /// ジャンプスケア中は JumpscareRoomLighting が同じ intensity を握る（演出用の激しいちらつき、
    /// またはディスコの色替え）ため、その間はここでは触らない。
    /// 両方が書き込むと、演出が終わっても元の明るさへ戻らなくなる。
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FlickeringLight : MonoBehaviour
    {
        [Header("ちらつきが起きる間隔（秒）")]
        [Tooltip("短くすると落ち着かない部屋になる。普段は安定していてたまに乱れる方が不気味になる")]
        [SerializeField] private float _intervalMin = 5f;
        [SerializeField] private float _intervalMax = 16f;

        [Header("1回のちらつきが続く長さ（秒）")]
        [SerializeField] private float _burstDurationMin = 0.15f;
        [SerializeField] private float _burstDurationMax = 1.2f;

        [Header("明滅の細かさ（秒）")]
        [Tooltip("明るい／暗いを切り替える間隔。短いほど蛍光灯の不良らしくなる")]
        [SerializeField] private float _blinkIntervalMin = 0.03f;
        [SerializeField] private float _blinkIntervalMax = 0.13f;

        [Header("暗くなる深さ")]
        [Tooltip("暗い側の明るさの倍率。0で完全に消える")]
        [SerializeField, Range(0f, 1f)] private float _dimMultiplier = 0.05f;

        [Header("音")]
        [Tooltip("ちらつき始めたときに鳴らす音（蛍光灯のジジッという音など）")]
        [SerializeField] private SoundCue _flickerSound;

        private Light _light;

        /// <summary>演出していないときの明るさ。Awake で読み取り、常にここへ戻す。</summary>
        private float _baseIntensity;

        private CancellationTokenSource _cts;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
        }

        private void OnEnable()
        {
            _cts = new CancellationTokenSource();
            RunAsync(_cts.Token).Forget();
        }

        private void OnDisable()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            // 暗くした途中で止まると、その明るさのまま固定されてしまう
            _light.intensity = _baseIntensity;
        }

        private async UniTaskVoid RunAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                float wait = Random.Range(_intervalMin, _intervalMax);
                await UniTask.Delay(TimeSpan.FromSeconds(wait), cancellationToken: ct);

                if (!CanFlicker()) continue;
                await FlickerBurstAsync(ct);
            }
        }

        /// <summary>
        /// 消灯中は何も見えないので動かさない。
        /// ジャンプスケア中は明るさを別の担当が握っているため触らない。
        /// </summary>
        private bool CanFlicker() => _light.enabled && !GameStateMachine.IsCaringSuspended;

        private async UniTask FlickerBurstAsync(CancellationToken ct)
        {
            float endTime = Time.time + Random.Range(_burstDurationMin, _burstDurationMax);
            bool isDim = true;
            WorldSoundPlayer.Play(_flickerSound, transform.position, this);

            while (Time.time < endTime && !ct.IsCancellationRequested)
            {
                if (!CanFlicker()) break;

                _light.intensity = isDim ? _baseIntensity * _dimMultiplier : _baseIntensity;
                isDim = !isDim;

                float blink = Random.Range(_blinkIntervalMin, _blinkIntervalMax);
                await UniTask.Delay(TimeSpan.FromSeconds(blink), cancellationToken: ct);
            }

            _light.intensity = _baseIntensity;
        }
    }
}
