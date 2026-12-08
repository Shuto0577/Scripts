using DG.Tweening;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア演出中、画面全体を赤く染める。
    ///
    /// 照明の色を1灯ずつ変えるのではなく、ColorAdjustments の Color Filter を使う。
    /// Color Filter はリニア空間での乗算なので、黒は黒のまま残り、光が当たっている所ほど
    /// 赤くなる。照明を赤くしたときと近い絵になりながら、照明側の色・明るさを
    /// 一切触らずに済む（ちらつき演出と明るさを取り合わなくなる）。
    ///
    /// 書き換え先は Volume.profile（sharedProfile の複製）なので、プロファイルのアセットには残らない。
    /// Volume 全体の weight は触らない。weight を動かすと同じ Volume にある
    /// Bloom や Tonemapping までまとめて無効になってしまう。
    /// </summary>
    public class JumpscareColorGrading : MonoBehaviour
    {
        [Tooltip("ColorAdjustments を持つ Volume。他のポストプロセスと同居していてよい")]
        [SerializeField] private Volume _volume;

        [Tooltip("演出中の Color Filter。乗算なので、赤以外の成分を落とすほど強く染まる")]
        [SerializeField, ColorUsage(false, true)] private Color _jumpscareFilter = new Color(1f, 0.12f, 0.12f);

        [Tooltip("染まる／戻るのにかける時間（秒）")]
        [SerializeField] private float _transitionDuration = 0.25f;

        private ColorAdjustments _colorAdjustments;

        /// <summary>演出前の Color Filter。演出後はここへ戻す</summary>
        private Color _originalFilter;

        private void Awake()
        {
            Assert.IsNotNull(_volume, $"[{name}] Volume が未設定のため、ジャンプスケアで画面が赤くならない。");

            if (!_volume.profile.TryGet(out _colorAdjustments))
            {
                Debug.LogError($"[{name}] Volume のプロファイルに ColorAdjustments が無いため、" +
                               "ジャンプスケアで画面が赤くならない。Add Override で追加すること。", this);
                return;
            }

            // 上書き対象にしておかないと、値を書いてもスタックへ反映されない
            _colorAdjustments.colorFilter.overrideState = true;
            _originalFilter = _colorAdjustments.colorFilter.value;
        }

        private void OnDestroy() => DOTween.Kill(this);

        /// <summary>画面を赤く染めます。</summary>
        public void ApplyJumpscareTint() => TweenFilterTo(_jumpscareFilter);

        /// <summary>演出前の色へ戻します。</summary>
        public void RestoreTint() => TweenFilterTo(_originalFilter);

        private void TweenFilterTo(Color target)
        {
            if (_colorAdjustments == null) return;

            DOTween.Kill(this);
            DOTween.To(() => _colorAdjustments.colorFilter.value,
                       value => _colorAdjustments.colorFilter.value = value,
                       target, _transitionDuration)
                   .SetTarget(this);
        }
    }
}
