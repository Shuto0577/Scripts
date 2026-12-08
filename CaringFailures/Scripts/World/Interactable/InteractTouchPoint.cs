using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// インタラクト時に手を伸ばす位置の定義。ラジカセの電源ボタン、テレビのスイッチ、
    /// 扉の取っ手のように「この一点に触れてほしい」場所を持つ設置物に付ける。
    ///
    /// 付けなかった場合は、視線が当たった位置へ手を伸ばす。
    /// どこを触っても成立する物（床のスイッチ等）には不要。
    ///
    /// 触れる手は PlayerHands が選ぶ。空いている手が優先され、
    /// 両手持ちのアイテムを持っている間だけ右手が一時的に離れるため、
    /// 「アイテムを持ったままスイッチを押す」で手の取り合いが起きることはない。
    /// </summary>
    [DisallowMultipleComponent]
    public class InteractTouchPoint : MonoBehaviour
    {
        [Tooltip("手を伸ばす先。未設定ならこのコンポーネントが付いたTransform自身を使う")]
        [SerializeField] private Transform _point;

        [Header("Gizmo")]
        [SerializeField] private float _gizmoRadius = 0.03f;

        public Transform Point => _point != null ? _point : transform;

        /// <summary>
        /// 対象（およびその親）から触れる位置を取得する。定義が無ければ null。
        /// </summary>
        public static Transform Of(Component target)
        {
            if (target == null) return null;

            var touchPoint = target.GetComponentInParent<InteractTouchPoint>();
            return touchPoint != null ? touchPoint.Point : null;
        }

        private void OnDrawGizmosSelected()
        {
            var point = Point;
            if (point == null) return;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(point.position, _gizmoRadius);
        }
    }
}
