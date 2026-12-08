using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 幻影（突っ込んでくる幻影・ダメージを与える偽物）を殴った時の、霧でできた偽物らしい見た目と音。
    ///   - 当たった位置から黒い霧が外へ一気に広がって薄れ、空間が波紋のように揺らぐ（_mistEffect。中身は Prefab で決める）
    ///   - 体の当たった所の周りが、霧のようにふちが崩れた穴になって透け、閉じて戻る（<see cref="TBossSmokeFade.OpenHole"/>）
    /// 本物を殴った時の血しぶき、防御の火花（明るい）、煙に消える時の灰色の煙（ゆっくり立ちのぼる）と見分けられるようにする。
    /// </summary>
    public sealed class IllusionHitFeedback : MonoBehaviour
    {
        [Tooltip("当たった位置に出す、黒い霧の広がりと空間の揺らぎの Prefab")]
        [SerializeField]
        private GameObject _mistEffect;

        [Tooltip(
            "体に開く穴の、画面から見た半径（m）の時間変化（横軸: 経過の割合 0〜1）。一気に開いて、ゆっくり閉じる形にする"
        )]
        [SerializeField]
        private AnimationCurve _holeRadius = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 30f),
            new Keyframe(0.12f, 0.42f),
            new Keyframe(0.35f, 0.34f),
            new Keyframe(1f, 0f, -0.4f, 0f)
        );

        [Tooltip("穴が開いてから閉じきるまで（秒）")]
        [SerializeField]
        [Min(0.05f)]
        private float _holeSeconds = 0.55f;

        [Tooltip("幻影を殴った時の音。本物を殴った時と違う音にする")]
        [SerializeField]
        private SoundCue _hitSound;

        private void Awake()
        {
            Assert.IsNotNull(_mistEffect, $"{name}: 黒い霧のエフェクト（_mistEffect）が未設定です");
        }

        /// <summary>殴られた幻影の体に穴を開け、当たった位置に黒い霧と揺らぎを出して音を鳴らす。</summary>
        public void Play(TBossSmokeFade body, Vector3 hitPoint)
        {
            body.OpenHole(hitPoint, _holeRadius, _holeSeconds);
            EffectPool.Play(_mistEffect, hitPoint, Quaternion.identity);
            GameAudio.PlaySe(_hitSound, hitPoint, this);
        }
    }
}
