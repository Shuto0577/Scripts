using UnityEngine;

namespace CaringFailures
{
    [RequireComponent(typeof(CaringTargetParameters))]
    public class StrokeReceiver : MonoBehaviour
    {
        [Header("Stroking Parameters")]
        [Tooltip("撫で続けて怒るまでの時間（秒）")]
        [SerializeField] private float _angerThreshold = 3f;
        
        [Tooltip("撫でている間の毎秒の哀パラメータ減少量")]
        [SerializeField] private float _sorrowDecreaseRate = 15f;
        
        [Tooltip("撫でている間の毎秒の喜パラメータ上昇量")]
        [SerializeField] private float _joyIncreaseRate = 15f;
        
        [Tooltip("しつこく撫で続けた時の毎秒の怒パラメータ上昇量")]
        [SerializeField] private float _angerIncreaseRate = 25f;

        [Tooltip("撫でている間の毎秒の清潔度減少量（仕様：清潔度は撫でることでも減少する）。" +
                 "気持ちいい間も怒りに転じた後も、手で触れている限り下がる")]
        [SerializeField, Min(0f)] private float _cleanlinessDecreaseRate = 3f;

        [Header("気持ちのいいところ")]
        [Tooltip("気持ちのいいところを撫でている間の、喜の上昇量と哀の減少量の倍率")]
        [SerializeField] private float _sweetSpotEffectMultiplier = 2f;

        [Tooltip("気持ちのいいところを撫でている間の、怒りに転じるまでの時間の倍率")]
        [SerializeField] private float _sweetSpotPatienceMultiplier = 2f;

        private CaringTargetParameters _parameters;
        private float _strokeTimer = 0f;
        private bool _isBeingStroked;

        private void Awake()
        {
            _parameters = GetComponent<CaringTargetParameters>();
        }

        /// <summary>
        /// 撫でるアクションが実行されている間に呼ばれます。
        /// 撫でている時間に応じてパラメータを増減させます。
        /// </summary>
        /// <param name="dt">経過時間（Time.deltaTime等）</param>
        /// <param name="pettingTimeMultiplier">
        /// pet^2サプリ等による「気持ちいい」効果の継続時間乗数（1.0で仕様通り、1.1で10%延長）。
        /// </param>
        /// <param name="onSweetSpot">
        /// 気持ちのいいところを撫でているか。効果が大きくなり、怒りに転じるまでの時間も延びる。
        /// </param>
        /// <param name="isBareHand">
        /// 素手で撫でているか。素手のときだけ清潔度が下がる（手袋スポンジは洗いながら撫でているので汚さない）。
        /// </param>
        public void ApplyStroke(float dt, float pettingTimeMultiplier = 1f, bool onSweetSpot = false, bool isBareHand = true)
        {
            _isBeingStroked = true;
            _strokeTimer += dt;

            if (isBareHand)
                _parameters.AddParameter(ParameterType.Cleanliness, -_cleanlinessDecreaseRate * dt, ParameterChangeCause.Stroke);

            float effectiveThreshold = _angerThreshold * Mathf.Max(0.01f, pettingTimeMultiplier);
            if (onSweetSpot) effectiveThreshold *= _sweetSpotPatienceMultiplier;

            if (_strokeTimer < effectiveThreshold)
            {
                // 気持ちいい間
                float effectMultiplier = onSweetSpot ? _sweetSpotEffectMultiplier : 1f;
                _parameters.AddParameter(ParameterType.Sorrow, -_sorrowDecreaseRate * effectMultiplier * dt, ParameterChangeCause.Stroke);
                _parameters.AddParameter(ParameterType.Joy, _joyIncreaseRate * effectMultiplier * dt, ParameterChangeCause.Stroke);
            }
            else
            {
                // しつこすぎると怒りが上昇
                _parameters.AddParameter(ParameterType.Anger, _angerIncreaseRate * dt, ParameterChangeCause.OverStroke);
            }
        }

        private void Update()
        {
            // 撫でられていない間はタイマーを徐々に減少させる
            if (!_isBeingStroked && _strokeTimer > 0f)
            {
                _strokeTimer = Mathf.Max(0f, _strokeTimer - Time.deltaTime);
            }
            _isBeingStroked = false; // 毎フレームリセット。インタラクトされていればApplyStrokeで直後にtrueになる
        }
    }
}
