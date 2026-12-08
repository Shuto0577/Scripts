using DG.Tweening;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 容器に盛られた餌の山の見た目。FoodContainer が持つ充填率に合わせて、
    /// 山のメッシュを非一様スケールで伸び縮みさせる。
    ///
    /// 山のメッシュは実行時に生成せず、容器プレハブの子として置いたものを使う。
    /// 手続き生成にすると容器ごとに Mesh インスタンスが増えてメモリとGCを食い、
    /// 同じ形なのにバッチングも効かなくなるため。
    ///
    /// 半径と高さを別々のカーブで駆動しているのは、「先に皿の内径まで広がり、
    /// そのあと中央が盛り上がる」という積もり方を、メッシュを差し替えずに作るため。
    /// 単純な一様スケールだと、量が少ないうちから尖った小さい円錐に見えてしまう。
    /// </summary>
    public class FoodPileVisual : MonoBehaviour
    {
        [Tooltip("山のメッシュを持つ子オブジェクト。localScale を書き換えるので、" +
                 "このオブジェクト自体にはメッシュだけを持たせ、他の用途と兼用しないこと")]
        [SerializeField] private Transform _pile;

        [Tooltip("満杯のときの水平方向スケール（皿の内径に合わせる）")]
        [SerializeField] private float _fullRadiusScale = 1f;

        [Tooltip("満杯のときの高さ方向スケール")]
        [SerializeField] private float _fullHeightScale = 1f;

        [Tooltip("充填率に対する水平方向の広がり。序盤で一気に皿いっぱいまで広がる形にする")]
        [SerializeField]
        private AnimationCurve _radiusByFill =
            new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 0.85f), new Keyframe(1f, 1f));

        [Tooltip("充填率に対する盛り上がりの高さ。後半で中央が持ち上がる形にする")]
        [SerializeField]
        private AnimationCurve _heightByFill = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Tooltip("世話対象が食べたときに山が消えるまでの時間（秒）")]
        [SerializeField] private float _consumeDuration = 0.35f;

        private Tween _consumeTween;

        private void Awake()
        {
            Assert.IsNotNull(_pile, "[FoodPileVisual] 山のメッシュが未設定のため、盛り付けても何も見えない。");
            ApplyScale(0f);
        }

        private void OnDestroy() => KillConsumeTween();

        /// <summary>
        /// 現在の充填率を反映する。盛り付け中は毎フレーム呼ばれる想定。
        /// </summary>
        public void SetFillRatio(float fillRatio)
        {
            // 食べられた縮小の途中で新たに盛り付けられた場合、Tweenが残るとスケールを奪い合う
            KillConsumeTween();
            ApplyScale(fillRatio);
        }

        /// <summary>
        /// 世話対象が食べ切ったときの演出。瞬間的に消すと皿から餌が消失したように見えるため、
        /// 短く縮ませてから隠す。
        /// </summary>
        public void PlayConsumed()
        {
            KillConsumeTween();
            if (!_pile.gameObject.activeSelf) return;

            _consumeTween = _pile.DOScale(Vector3.zero, _consumeDuration)
                                 .SetEase(Ease.InQuad)
                                 .OnComplete(() =>
                                 {
                                     _consumeTween = null;
                                     _pile.gameObject.SetActive(false);
                                 });
        }

        private void KillConsumeTween()
        {
            if (_consumeTween == null) return;
            _consumeTween.Kill();
            _consumeTween = null;
        }

        private void ApplyScale(float fillRatio)
        {
            bool visible = fillRatio > 0f;
            if (_pile.gameObject.activeSelf != visible) _pile.gameObject.SetActive(visible);
            if (!visible) return;

            float radius = _fullRadiusScale * _radiusByFill.Evaluate(fillRatio);
            float height = _fullHeightScale * _heightByFill.Evaluate(fillRatio);
            _pile.localScale = new Vector3(radius, height, radius);
        }
    }
}
