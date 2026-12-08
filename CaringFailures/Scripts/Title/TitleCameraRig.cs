using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// タイトル画面のカメラ。普段は位置を変えずに向きだけをゆっくり揺らし、
    /// メニューで決定したときだけ指定の場所（ファイル・PCなど）へ移動する。
    ///
    /// 揺れは「基準の姿勢」に重ねて毎フレーム掛け直す。移動中は基準の姿勢の方を動かすので、
    /// 移動の途中でも揺れが途切れない。
    /// </summary>
    public class TitleCameraRig : MonoBehaviour
    {
        [Header("待機中の揺れ")]
        [Tooltip("揺れる角度の最大（度）。大きくすると映す方向がずれて見える")]
        [SerializeField] private float _swayAngle = 1.5f;
        [Tooltip("揺れの速さ。小さいほどゆっくり漂う")]
        [SerializeField] private float _swaySpeed = 0.15f;

        [Header("移動")]
        [SerializeField] private float _moveDuration = 1.6f;
        [SerializeField] private Ease _moveEase = Ease.InOutCubic;

        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Tween _moveTween;

        /// <summary>横揺れと縦揺れが同じ動きにならないよう、ノイズの読み出し位置をずらす。</summary>
        private Vector2 _noiseSeed;

        private void Awake()
        {
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _basePosition = _homePosition;
            _baseRotation = _homeRotation;
            _noiseSeed = new Vector2(Random.value * 100f, Random.value * 100f);
        }

        private void OnDestroy() => _moveTween?.Kill();

        private void LateUpdate()
        {
            float t = Time.unscaledTime * _swaySpeed;
            // PerlinNoise は 0～1 を返すので、-1～1 へ広げてから角度にする
            float pitch = (Mathf.PerlinNoise(_noiseSeed.x, t) * 2f - 1f) * _swayAngle;
            float yaw = (Mathf.PerlinNoise(_noiseSeed.y, t) * 2f - 1f) * _swayAngle;

            transform.SetPositionAndRotation(_basePosition, _baseRotation * Quaternion.Euler(pitch, yaw, 0f));
        }

        /// <summary>指定の場所へ移動する。移動し終えるまで待てる。</summary>
        public UniTask MoveToAsync(Transform target, CancellationToken token)
        {
            if (target == null)
            {
                Debug.LogError("[TitleCameraRig] 移動先が未設定のため、カメラを動かせない。", this);
                return UniTask.CompletedTask;
            }
            return MoveAsync(target.position, target.rotation, token);
        }

        /// <summary>最初の位置（部屋を映す位置）へ戻る。</summary>
        public UniTask ReturnHomeAsync(CancellationToken token) => MoveAsync(_homePosition, _homeRotation, token);

        private async UniTask MoveAsync(Vector3 position, Quaternion rotation, CancellationToken token)
        {
            _moveTween?.Kill();

            Vector3 startPosition = _basePosition;
            Quaternion startRotation = _baseRotation;

            _moveTween = DOVirtual.Float(0f, 1f, _moveDuration, progress =>
                {
                    _basePosition = Vector3.Lerp(startPosition, position, progress);
                    _baseRotation = Quaternion.Slerp(startRotation, rotation, progress);
                })
                .SetEase(_moveEase)
                .SetLink(gameObject);

            await _moveTween.ToUniTask(cancellationToken: token);
        }
    }
}
