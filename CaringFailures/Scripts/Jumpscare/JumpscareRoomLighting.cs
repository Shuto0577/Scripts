using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア演出中の、お世話部屋の照明を担当する。
    /// 通常の演出では照明を激しくちらつかせ、ディスコ演出では色を巡回させる。
    /// 演出が終われば元の色・明るさへ戻す。
    ///
    /// 画面を赤く染める処理はここには無い。ColorAdjustments の Color Filter
    /// （JumpscareColorGrading）が受け持つ。照明の色と明るさを演出ごとに奪い合わないようにするため。
    ///
    /// 元の値は演出開始時に読み取って覚える。Inspector に演出前の値を書いておく方式にすると、
    /// 電気のオン・オフや他の演出で照明を触ったときに、戻した瞬間だけ値が食い違う。
    /// 演出ごとに照明コンポーネントを分けないのも同じ理由で、
    /// 元の値を持つ担当が2つあると、戻す順番によって元に戻らなくなる。
    /// </summary>
    public class JumpscareRoomLighting : MonoBehaviour
    {
        [Header("対象")]
        [Tooltip("この下にある Light をすべて演出の対象にする。全部屋を変えたいなら全体の親（例: RoomRoot）を入れる")]
        [SerializeField] private GameObject _lightRoot;

        [Header("共通")]
        [Tooltip("色・明るさを切り替える時間（秒）")]
        [SerializeField] private float _transitionDuration = 0.25f;

        [Header("ちらつき（ディスコ以外の演出で使う）")]
        [Tooltip("暗い側の明るさの倍率。元の明るさに対する割合")]
        [SerializeField, Range(0f, 1f)] private float _flickerMinMultiplier = 0.08f;

        [Tooltip("明るい側の明るさの倍率。1を超えると元より一瞬明るくなり、放電のように見える")]
        [SerializeField, Range(0f, 3f)] private float _flickerMaxMultiplier = 1.3f;

        [Tooltip("明るさを打ち直す間隔の最小値（秒）。短いほど細かくチカチカする")]
        [SerializeField] private float _flickerIntervalMin = 0.02f;

        [Tooltip("明るさを打ち直す間隔の最大値（秒）。最小値との差が大きいほど不規則になる")]
        [SerializeField] private float _flickerIntervalMax = 0.10f;

        [Tooltip("完全に消える確率。0で消えず、上げるほど落ちる回数が増える")]
        [SerializeField, Range(0f, 1f)] private float _blackoutChance = 0.18f;

        [Tooltip("照明ごとに開始をずらす。全灯が同時に明滅すると作り物に見える")]
        [SerializeField] private bool _desyncLights = true;

        /// <summary>Light Root の下から集めた、実際に操作する照明。</summary>
        private Light[] _lights;

        private Color[] _originalColors;
        private float[] _originalIntensities;
        private bool _isApplied;

        private CancellationTokenSource _flickerCts;

        private void Awake()
        {
            if (_lightRoot == null)
            {
                Debug.LogError($"[{name}] Light Root が未設定のため、ジャンプスケア中に照明が変化しない。", this);
                _lights = new Light[0];
            }
            else
            {
                _lights = _lightRoot.GetComponentsInChildren<Light>(true);
            }

            _originalColors = new Color[_lights.Length];
            _originalIntensities = new float[_lights.Length];
        }

        /// <summary>
        /// 部屋の照明を激しくちらつかせます。
        /// 明るさを毎回ばらつかせ、ときどき完全に落とすことで、
        /// 点いたり消えたりの往復ではなく不安定な電灯のように見せます。
        /// </summary>
        public void ApplyFlickerLighting()
        {
            if (!TryBeginOverride()) return;

            _flickerCts = new CancellationTokenSource();

            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i] == null) continue;
                FlickerAsync(i, _flickerCts.Token).Forget();
            }
        }

        private async UniTaskVoid FlickerAsync(int index, CancellationToken ct)
        {
            Light light = _lights[index];
            float baseIntensity = _originalIntensities[index];

            if (_desyncLights)
            {
                float offset = Random.Range(0f, _flickerIntervalMax);
                await UniTask.Delay(TimeSpan.FromSeconds(offset), cancellationToken: ct);
            }

            while (!ct.IsCancellationRequested)
            {
                float multiplier = Random.value < _blackoutChance
                    ? 0f
                    : Random.Range(_flickerMinMultiplier, _flickerMaxMultiplier);

                light.intensity = baseIntensity * multiplier;

                float wait = Random.Range(_flickerIntervalMin, _flickerIntervalMax);
                await UniTask.Delay(TimeSpan.FromSeconds(wait), cancellationToken: ct);
            }
        }

        /// <summary>
        /// 部屋の照明を、指定した色を順に巡回させるディスコ照明にします。
        /// </summary>
        /// <param name="colors">巡回させる色。照明ごとに開始色をずらすため、2色以上あると見栄えがよい</param>
        /// <param name="intervalPerColor">1色あたりの切り替え時間（秒）</param>
        /// <param name="intensityMultiplier">元の明るさに対する倍率</param>
        public void ApplyDiscoLighting(IReadOnlyList<Color> colors, float intervalPerColor, float intensityMultiplier)
        {
            if (colors == null || colors.Count == 0)
            {
                Debug.LogError($"[{name}] ディスコ照明の色が指定されていないため、色が変わらない。", this);
                return;
            }

            if (!TryBeginOverride()) return;

            for (int i = 0; i < _lights.Length; i++)
            {
                Light light = _lights[i];
                if (light == null) continue;

                light.DOIntensity(_originalIntensities[i] * intensityMultiplier, _transitionDuration);

                // 照明ごとに開始色をずらす。全灯が同じ色で点滅すると、ただの色替えに見えてしまう
                Sequence sequence = DOTween.Sequence().SetTarget(light);
                for (int step = 0; step < colors.Count; step++)
                {
                    sequence.Append(light.DOColor(colors[(i + step) % colors.Count], intervalPerColor));
                }
                sequence.SetLoops(-1);
            }
        }

        /// <summary>部屋の照明を演出前の色・明るさへ戻します。</summary>
        public void RestoreLighting()
        {
            if (!_isApplied) return;
            _isApplied = false;

            StopFlicker();

            for (int i = 0; i < _lights.Length; i++)
            {
                Light light = _lights[i];
                if (light == null) continue;

                light.DOKill();
                light.DOColor(_originalColors[i], _transitionDuration);
                light.DOIntensity(_originalIntensities[i], _transitionDuration);
            }
        }

        /// <summary>
        /// 演出用の上書きを始め、元の色・明るさを覚えます。
        /// すでに上書き中なら false を返し、元の値を上書きしてしまわないようにします。
        /// </summary>
        private bool TryBeginOverride()
        {
            if (_isApplied || _lights == null || _lights.Length == 0) return false;
            _isApplied = true;

            for (int i = 0; i < _lights.Length; i++)
            {
                Light light = _lights[i];
                if (light == null) continue;

                _originalColors[i] = light.color;
                _originalIntensities[i] = light.intensity;

                light.DOKill();
            }

            return true;
        }

        /// <summary>
        /// ちらつきを止める。明るさを戻す前に必ず呼ぶこと。
        /// 止めずに戻すと、ループが次のフレームでまた明るさを打ち直してしまう。
        /// </summary>
        private void StopFlicker()
        {
            _flickerCts?.Cancel();
            _flickerCts?.Dispose();
            _flickerCts = null;
        }

        private void OnDestroy()
        {
            StopFlicker();

            if (_lights == null) return;

            foreach (Light light in _lights)
            {
                if (light != null) light.DOKill();
            }
        }
    }
}
