using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 今触るべき物（スイッチ・出口・PC・ベッドなど）の上に、ゆっくり上下する矢印を出す。
    /// 画面の上に重ねて描くので、壁の向こうにあっても見える。
    /// 物が画面の外や背後にあるときは、画面の端に寄せて、その方向を指す。
    /// 画面（PC・救急箱・ポーズなど）を操作している間は、邪魔にならないよう隠す。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ObjectiveMarker : MonoBehaviour

    {
        [Tooltip("矢印。下向き（▼）の形で作っておく")]
        [SerializeField] private RectTransform _arrow;
        [Tooltip("物の一番上から、さらにどれだけ上に出すか（メートル）")]
        [SerializeField] private float _heightAboveTarget = 0.3f;
        [Tooltip("上下に揺れる幅（画面の単位）")]
        [SerializeField] private float _bobAmplitude = 12f;
        [SerializeField] private float _bobSpeed = 3f;
        [Tooltip("画面の外にあるとき、画面の端からどれだけ内側に置くか（画面の単位）")]
        [SerializeField] private float _edgeMargin = 80f;
        [SerializeField] private float _fadeSpeed = 6f;

        private CanvasGroup _canvasGroup;
        private RectTransform _canvasRect;
        private Transform _target;
        private Vector3 _targetOffset;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasRect = (RectTransform)GetComponentInParent<Canvas>().transform;
        }

        /// <summary>矢印で指す物を決める。null なら矢印を消す。</summary>
        public void SetTarget(Transform target)
        {
            _target = target;
            if (target == null) return;

            // 物の見た目の一番上を指す。見た目が無ければ物の位置を使う
            var renderers = Array.FindAll(target.GetComponentsInChildren<Renderer>(),
                renderer => !EffectRenderers.IsEffect(renderer));
            if (renderers.Length == 0)
            {
                _targetOffset = Vector3.up * _heightAboveTarget;
                return;
            }

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            _targetOffset = new Vector3(bounds.center.x, bounds.max.y + _heightAboveTarget, bounds.center.z) - target.position;
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            bool visible = _target != null && _target.gameObject.activeInHierarchy && camera != null && !PlayerControlLock.IsLocked;
            _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, visible ? 1f : 0f, _fadeSpeed * Time.unscaledDeltaTime);
            if (!visible) return;

            Vector3 viewport = camera.WorldToViewportPoint(_target.position + _targetOffset);
            bool isBehind = viewport.z < 0f;
            if (isBehind) viewport = new Vector3(1f - viewport.x, 1f - viewport.y, -viewport.z);

            Vector2 canvasSize = _canvasRect.rect.size;

            Vector2 position = new Vector2((viewport.x - 0.5f) * canvasSize.x, (viewport.y - 0.5f) * canvasSize.y);

            Vector2 halfLimit = canvasSize * 0.5f - Vector2.one * _edgeMargin;

            bool isOffScreen = isBehind || Mathf.Abs(position.x) > halfLimit.x || Mathf.Abs(position.y) > halfLimit.y;
            if (isOffScreen)
            {
                // 画面の中心から物の方向へ伸ばした線と、画面の端との交点に置き、その方向を指す
                if (position.sqrMagnitude < 0.01f) position = Vector2.down;
                float scale = Mathf.Min(halfLimit.x / Mathf.Max(Mathf.Abs(position.x), 0.01f),
                                        halfLimit.y / Mathf.Max(Mathf.Abs(position.y), 0.01f));
                position *= scale;
                float angle = Mathf.Atan2(position.y, position.x) * Mathf.Rad2Deg + 90f;
                _arrow.anchoredPosition = position;
                _arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
                return;
            }

            float bob = Mathf.Sin(Time.unscaledTime * _bobSpeed) * _bobAmplitude;
            _arrow.anchoredPosition = position + new Vector2(0f, bob + _bobAmplitude);
            _arrow.localRotation = Quaternion.identity;
        }
    }
}
