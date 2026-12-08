using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Rendering;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケアの切り替わりに入る、砂嵐・グリッチのカメラ演出と音を担当する。
    ///
    /// 描画は JumpscareGlitchRendererFeature（JumpscareGlitchVolume の値を見る）が行い、
    /// ここは JumpscareGlitchVolume の Intensity を出し入れするだけ。
    /// 演出の開始時と終了時にまったく同じ演出を出すため、両方からこのクラスを使う。
    ///
    /// Volume の weight ではなく Intensity を動かすのは、weight が Volume 全体の重みだから。
    /// 同じ Volume に Bloom や Tonemapping などが同居していると、weight を 0 にした時点で
    /// それらもまとめて無効になり、平常時のポストプロセスが丸ごと消える。
    ///
    /// 書き換え先は Volume.profile（sharedProfile の複製）なので、プロファイルのアセットには残らない。
    /// </summary>
    public class JumpscareCameraEffect : MonoBehaviour
    {
        [Header("参照")]
        [Tooltip("JumpscareGlitchVolume を持つ Volume。他のポストプロセスと同居していてよい")]
        [SerializeField] private Volume _glitchVolume;

        [Tooltip("グリッチ音（画面の演出に付く音なので、立体音をオフにした SoundCue を入れる）")]
        [SerializeField] private SoundCue _glitchSound;

        [Header("演出")]
        [Tooltip("演出中のグリッチの強さ")]
        [SerializeField, Range(0f, 1f)] private float _peakIntensity = 1f;

        [Tooltip("グリッチを出している時間。この間にテレポートを行うので、短すぎると移動が見えてしまう")]
        [SerializeField] private float _holdDuration = 1.0f;

        private JumpscareGlitchVolume _glitch;

        private void Awake()
        {
            Assert.IsNotNull(_glitchVolume, $"[{name}] Volume が未設定のため、ジャンプスケアのカメラ演出が出ない。");

            if (!_glitchVolume.profile.TryGet(out _glitch))
            {
                Debug.LogError($"[{name}] Volume のプロファイルに JumpscareGlitchVolume が無いため、" +
                               "ジャンプスケアのカメラ演出が出ない。Add Override で追加すること。", this);
                return;
            }

            // Intensity を上書き対象にしておかないと、値を書いてもスタックへ反映されない
            _glitch.Intensity.overrideState = true;
            SetIntensity(0f); // 演出前は必ず素の画にしておく
        }

        /// <summary>
        /// グリッチを一度かけて戻す、一続きのカメラ演出を再生します。
        /// </summary>
        /// <param name="onPeak">
        /// グリッチが出た瞬間に呼ばれる処理。テレポートや照明の切り替えなど、
        /// プレイヤーに見せたくない切り替えをここで行う。
        /// </param>
        public async UniTask PlayTransitionAsync(Action onPeak, CancellationToken ct)
        {
            WorldSoundPlayer.Play(_glitchSound, transform.position, this);

            try
            {
                SetIntensity(_peakIntensity);

                onPeak?.Invoke();
                await UniTask.Delay(TimeSpan.FromSeconds(_holdDuration), cancellationToken: ct);
            }
            finally
            {
                // 途中で中断されても、画面をグリッチしたまま放置しない
                SetIntensity(0f);
            }
        }

        private void SetIntensity(float intensity)
        {
            if (_glitch != null) _glitch.Intensity.value = intensity;
        }
    }
}
