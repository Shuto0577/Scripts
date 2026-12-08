using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// アイテムプレハブ側に置く「手を添える位置」の定義。
    ///
    /// 保持中はこのGripPointへ手のRigターゲットを合わせる。つまり
    /// 「アイテムが手に付いていく」のではなく「手がアイテムのGripPointを掴みに行く」。
    /// そのためモップで床を拭く・物を置くといったアイテム自身を動かす演出でも、
    /// 手はGripPointを掴んだまま自動的に付いてくる。
    ///
    /// GripPointは位置だけでなく「向き」も手の向きとして使われる。
    /// 子のTransformを回して手首の角度まで決めること
    /// （Gizmoで前方＝長い線、上＝短い線を表示する）。
    ///
    /// RightHand は保持するすべてのアイテムで必須。
    /// LeftHand は ItemData の Grip Mode が TwoHanded のときだけ使う
    /// （モップ・サンドバッグ等の大きなアイテム）。
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemGripPoints : MonoBehaviour
    {
        [Tooltip("右手を添える位置と向き。保持中は右手のRigターゲットがここへ一致する。必須")]
        [SerializeField] private Transform _rightHand;

        [Tooltip("左手を添える位置と向き。ItemData の Grip Mode が TwoHanded のときだけ使う。" +
                 "片手持ちのアイテムでは未設定でよい")]
        [SerializeField] private Transform _leftHand;

        [Header("Gizmo")]
        [SerializeField] private float _gizmoRadius = 0.03f;

        /// <summary>右手のGripPoint。未設定なら null</summary>
        public Transform RightHand => _rightHand;

        /// <summary>左手のGripPoint。未設定なら null（＝両手持ちにできない）</summary>
        public Transform LeftHand => _leftHand;

        /// <summary>アイテムのGameObjectから右手のGripPointを取得する。未定義なら null。</summary>
        public static Transform RightHandOf(GameObject item)
        {
            if (item == null) return null;
            var points = item.GetComponent<ItemGripPoints>();
            return points != null ? points._rightHand : null;
        }

        /// <summary>アイテムのGameObjectから左手のGripPointを取得する。未定義なら null。</summary>
        public static Transform LeftHandOf(GameObject item)
        {
            if (item == null) return null;
            var points = item.GetComponent<ItemGripPoints>();
            return points != null ? points._leftHand : null;
        }

        private void OnDrawGizmosSelected()
        {
            DrawGrip(_rightHand, Color.cyan);
            DrawGrip(_leftHand, Color.green);
        }

        private void DrawGrip(Transform grip, Color color)
        {
            if (grip == null) return;

            Gizmos.color = color;
            Gizmos.DrawWireSphere(grip.position, _gizmoRadius);

            // 手の向きが分かるよう、GripPointの前方（Z+）と上（Y+）を描く
            Gizmos.DrawLine(grip.position, grip.position + grip.forward * _gizmoRadius * 4f);
            Gizmos.color = color * 0.6f;
            Gizmos.DrawLine(grip.position, grip.position + grip.up * _gizmoRadius * 2.5f);
        }
    }
}
