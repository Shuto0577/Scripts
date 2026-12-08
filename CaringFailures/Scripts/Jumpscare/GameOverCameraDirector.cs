using Unity.Cinemachine;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ゲームオーバー演出（化け物に掴まれて突き刺される）のカメラ。
    ///
    /// プレイヤーの目の位置から化け物の顔を見る一人称の絵を、演出専用の CinemachineCamera で作る。
    /// シーンにカメラを置かなくて済むよう、演出の開始時に最優先のカメラを作って Brain に選ばせる。
    ///
    /// ・叫ぶフェーズ：ズームイン・アウト（画角）と、細かく滑らかな Z 軸回転（Dutch）で揺らす。
    /// 　振動ではなく、ゆっくりうねる揺れにするため、乱数ではなくパーリンノイズで動かす。
    /// ・突き刺し開始：視線を少しだけ右腕の針の方へ寄せる。
    ///
    /// 【時間で決まる】
    /// 絵はすべて「演出の経過時間」から計算する（Evaluate）。Tween や Time.time を使わないので、
    /// 演出を止めたり巻き戻したりしても同じ時刻なら同じ絵になり、止めたまま Inspector の値を変えて
    /// その場で見え方を確かめられる。
    /// </summary>
    public class GameOverCameraDirector : MonoBehaviour
    {
        /// <summary>Brain が必ずこのカメラを選ぶよう、他のどのカメラよりも高くする</summary>
        private const int CameraPriority = 1000;

        [Header("アングル")]
        [Tooltip("プレイヤーの目の位置からのずらし（m）。X＝右、Y＝上、Z＝見ている方向。" +
                 "例：Z を負にすると少し引いた絵になる")]
        [SerializeField] private Vector3 _eyeOffset = Vector3.zero;

        [Tooltip("揺れていないときの画角（度）。0なら、捕まる直前のカメラの画角をそのまま使う")]
        [SerializeField] private float _baseFieldOfViewOverride = 0f;

        [Header("叫ぶフェーズの揺れ")]
        [Tooltip("ズームイン・アウトの幅（画角の増減、度）")]
        [SerializeField] private float _zoomAmplitude = 8f;

        [Tooltip("ズームイン・アウトの速さ（1秒あたりの揺れの回数の目安）")]
        [SerializeField] private float _zoomFrequency = 0.35f;

        [Tooltip("Z軸回転の幅（度）")]
        [SerializeField] private float _rollAmplitude = 5f;

        [Tooltip("Z軸回転の速さ（1秒あたりの揺れの回数の目安）。大きくしすぎると振動に見える")]
        [SerializeField] private float _rollFrequency = 0.8f;

        [Tooltip("叫び始めてから揺れが最大になるまでの時間（秒）")]
        [SerializeField] private float _swayBlendDuration = 0.4f;

        [Header("突き刺し開始")]
        [Tooltip("視線を針の方へどれだけ寄せるか（0＝顔のまま、1＝針を真正面に見る）")]
        [SerializeField, Range(0f, 1f)] private float _needleAimWeight = 0.35f;

        [Tooltip("突き刺し開始から、針の方へ視線を寄せきるまでの時間（秒）")]
        [SerializeField] private float _needleAimDuration = 0.6f;

        [Tooltip("突き刺し開始後に残す揺れの割合（0＝揺れを止める）")]
        [SerializeField, Range(0f, 1f)] private float _swayDuringPierce = 0.3f;

        /// <summary>揺れの模様。毎回同じ揺れ方にして、確認した見え方が本番でも変わらないようにする</summary>
        private const float NoiseSeed = 17.3f;

        private CinemachineCamera _camera;
        private Transform _eyePoint;
        private Transform _faceTarget;
        private Transform _needleTarget;
        private float _capturedFieldOfView;

        private void OnDestroy()
        {
            if (_camera != null) Destroy(_camera.gameObject);
        }

        /// <summary>演出用カメラへ切り替える。</summary>
        public void Begin(Transform eyePoint, Transform faceTarget, Transform needleTarget)
        {
            _eyePoint = eyePoint;
            _faceTarget = faceTarget;
            _needleTarget = needleTarget;

            if (_needleTarget == null)
                Debug.LogError($"[{name}] 針の Transform が未設定のため、突き刺し開始で視線を針へ寄せられない。", this);

            if (_camera != null) return;

            Camera output = Camera.main;
            _capturedFieldOfView = output != null ? output.fieldOfView : 60f;

            var cameraObject = new GameObject("GameOverCamera");
            _camera = cameraObject.AddComponent<CinemachineCamera>();
            _camera.Priority = CameraPriority;

            LensSettings lens = LensSettings.Default;
            lens.FieldOfView = _capturedFieldOfView;
            if (output != null)
            {
                lens.NearClipPlane = output.nearClipPlane;
                lens.FarClipPlane = output.farClipPlane;
            }
            _camera.Lens = lens;
        }

        /// <summary>
        /// 演出の経過時間から、その時刻の絵を作る。毎フレーム呼ぶこと。
        /// </summary>
        /// <param name="time">演出（アニメーション）の経過時間（秒）</param>
        /// <param name="screamTime">叫ぶフェーズが始まる時刻</param>
        /// <param name="pierceStartTime">突き刺し行動が始まる時刻</param>
        public void Evaluate(float time, float screamTime, float pierceStartTime)
        {
            if (_camera == null || _eyePoint == null || _faceTarget == null) return;

            float pierceProgress = Ramp(time - pierceStartTime, _needleAimDuration);
            float swayWeight = Ramp(time - screamTime, _swayBlendDuration) * Mathf.Lerp(1f, _swayDuringPierce, pierceProgress);
            float needleWeight = _needleTarget != null ? pierceProgress * _needleAimWeight : 0f;

            Vector3 eye = _eyePoint.position;
            Vector3 lookPoint = _faceTarget.position;
            if (_needleTarget != null) lookPoint = Vector3.Lerp(lookPoint, _needleTarget.position, needleWeight);

            // ずらしは「見ている向き」基準で掛け、ずらした先から改めて見る点を向く
            Vector3 forward = lookPoint - eye;
            Quaternion facing = forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward, Vector3.up) : _camera.transform.rotation;
            Vector3 position = eye + facing * _eyeOffset;

            Vector3 adjustedForward = lookPoint - position;
            Quaternion rotation = adjustedForward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(adjustedForward, Vector3.up) : facing;
            _camera.transform.SetPositionAndRotation(position, rotation);

            float baseFieldOfView = _baseFieldOfViewOverride > 0f ? _baseFieldOfViewOverride : _capturedFieldOfView;
            LensSettings lens = _camera.Lens;
            lens.FieldOfView = baseFieldOfView + SmoothNoise(time * _zoomFrequency, NoiseSeed) * _zoomAmplitude * swayWeight;
            lens.Dutch = SmoothNoise(time * _rollFrequency, NoiseSeed + 37f) * _rollAmplitude * swayWeight;
            _camera.Lens = lens;
        }

        /// <summary>経過時間 elapsed が 0 から duration までの間に、0 から 1 へ滑らかに上がる値。</summary>
        private static float Ramp(float elapsed, float duration)
        {
            if (elapsed <= 0f) return 0f;
            if (duration <= 0f) return 1f;
            return Mathf.SmoothStep(0f, 1f, elapsed / duration);
        }

        /// <summary>
        /// -1〜1 の範囲で滑らかにうねる値。
        /// 周期の割り切れない2つの正弦波を重ねて、同じ繰り返しに見えず、かつ止まる時間帯が無い揺れにする。
        /// （パーリンノイズは整数付近で 0 に寄り、揺れがほとんど出ない時間帯ができるため使わない）
        /// </summary>
        private static float SmoothNoise(float t, float seed)
        {
            const float TwoPi = Mathf.PI * 2f;
            const float SecondWaveRatio = 1.618f; // 黄金比。1つ目の波と周期が揃わないようにする
            return Mathf.Sin(TwoPi * t + seed) * 0.6f + Mathf.Sin(TwoPi * t * SecondWaveRatio + seed * 1.7f) * 0.4f;
        }

        private void OnValidate()
        {
            _baseFieldOfViewOverride = Mathf.Clamp(_baseFieldOfViewOverride, 0f, 170f);
            _zoomAmplitude = Mathf.Max(0f, _zoomAmplitude);
            _zoomFrequency = Mathf.Max(0f, _zoomFrequency);
            _rollAmplitude = Mathf.Max(0f, _rollAmplitude);
            _rollFrequency = Mathf.Max(0f, _rollFrequency);
            _swayBlendDuration = Mathf.Max(0f, _swayBlendDuration);
            _needleAimDuration = Mathf.Max(0f, _needleAimDuration);
        }
    }
}
