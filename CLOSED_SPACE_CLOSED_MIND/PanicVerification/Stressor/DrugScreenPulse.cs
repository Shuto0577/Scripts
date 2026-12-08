using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 薬を使った時のような画面の効果（視界の端がぐにゃっと歪んで狭まり、少しズームして戻る）を1回出す。
    /// 効果の中身（歪み・周りの暗さ・色ずれの強さ）は Volume の設定アセットで、強まって戻る時間の形はアニメーションのクリップで決める。
    /// このクラスはクリップを頭から再生するだけ。カメラは動かさないので、狙いの向きは変わらない。
    /// </summary>
    public sealed class DrugScreenPulse : MonoBehaviour
    {
        [Tooltip("Volume の効き具合を強めて戻すアニメーション（レガシーのクリップを1つ持つ）")]
        [SerializeField]
        private Animation _animation;

        private void Awake()
        {
            Assert.IsNotNull(_animation, $"{name}: アニメーション（_animation）が未設定です");
            Assert.IsNotNull(_animation.clip, $"{name}: アニメーションのクリップが未設定です");
        }

        /// <summary>効果を頭から出す（出ている途中でも、もう一度頭から出す）。</summary>
        public void Play()
        {
            _animation.Stop();
            _animation.Play();
        }
    }
}
