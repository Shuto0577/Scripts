using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 浮遊上昇表示の見た目。道具や効果ごとに ScriptableObject / Inspector で持たせる。
    /// 数値はどれも仮の初期値で、実際に見て調整する前提。
    /// </summary>
    [Serializable]
    public class FloatingTextStyle
    {
        [Tooltip("文字色")]
        public Color Color = new Color(1f, 0.82f, 0.2f, 1f);

        [Tooltip("文字の大きさ（TextMeshPro 3D のフォントサイズ。おおよそ 10 で 1m 相当）")]
        public float FontSize = 2.5f;

        [Tooltip("出現位置から上昇する高さ（m）")]
        public float RiseDistance = 0.6f;

        [Tooltip("出現してから消えるまでの秒数")]
        public float Duration = 1.0f;

        [Tooltip("出現位置を掃除した面からどれだけ浮かせるか（m）。床にめり込んで見えるのを避ける")]
        public float StartHeightOffset = 0.15f;
    }

    /// <summary>
    /// ワールド上の一点から文字が浮かび上がって消える表示（獲得した金額など）。
    /// 画面に固定の通知は邪魔になるため、起きた場所から出して視界の邪魔をしないようにする。
    /// 常にカメラの方を向き、出し切ったら自分で消える。
    /// </summary>
    public sealed class FloatingTextPopup : MonoBehaviour
    {
        /// <summary>出現直後に文字が膨らんで落ち着くまでの秒数</summary>
        private const float PopDuration = 0.15f;

        /// <summary>消え始める位置（全体の時間に対する割合）。最後の部分で薄くする</summary>
        private const float FadeStartRatio = 0.6f;

        /// <summary>出現直後の文字の縮み具合（1で通常サイズ）</summary>
        private const float PopStartScale = 0.6f;

        private Camera _camera;

        /// <summary>文字を出す。生成から破棄までこのメソッドで完結する。</summary>
        public static void Spawn(Vector3 worldPosition, string text, FloatingTextStyle style)
        {
            var popupObject = new GameObject("FloatingTextPopup");
            popupObject.transform.position = worldPosition + Vector3.up * style.StartHeightOffset;

            var label = popupObject.AddComponent<TextMeshPro>();
            label.text = text;
            label.fontSize = style.FontSize;
            label.color = style.Color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;

            var popup = popupObject.AddComponent<FloatingTextPopup>();
            popup._camera = Camera.main;
            popup.PlayAsync(label, style).Forget();
        }

        private void LateUpdate()
        {
            if (_camera != null) transform.rotation = _camera.transform.rotation;
        }

        private async UniTaskVoid PlayAsync(TextMeshPro label, FloatingTextStyle style)
        {
            float duration = Mathf.Max(0.01f, style.Duration);
            float fadeStart = duration * FadeStartRatio;

            transform.localScale = Vector3.one * PopStartScale;

            await DOTween.Sequence()
                .Join(transform.DOMoveY(transform.position.y + style.RiseDistance, duration).SetEase(Ease.OutCubic))
                .Join(transform.DOScale(1f, PopDuration).SetEase(Ease.OutBack))
                .Insert(fadeStart, DOTween.ToAlpha(() => label.color, value => label.color = value, 0f, duration - fadeStart))
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: this.GetCancellationTokenOnDestroy());

            Destroy(gameObject);
        }
    }
}
