using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の「気持ちのいいところ」の定義。
    /// ここを撫でる・洗うと、気持ちよさそうな顔のアニメーションが進み、撫での効果も大きくなる。
    ///
    /// 体のコライダーに視線を当ててから位置を求める方式は、体全体を1つのコライダーで覆っている場合に
    /// 細かい当たり位置を取れないため、視線と点との距離で判定する。
    /// 点は骨の下に空のオブジェクトとして置くこと。アニメーションに追従して一緒に動く。
    ///
    /// 点を1つも設定しない場合は「体のどこでも気持ちいい」として扱われる（設定前でも従来どおり動く）。
    /// </summary>
    public class CaringTargetSweetSpots : MonoBehaviour
    {
        [Serializable]
        private struct SweetSpot
        {
            [Tooltip("気持ちのいいところ。骨の下に空のオブジェクトを置いて指定する")]
            public Transform Point;

            [Tooltip("この点からこの半径以内を狙っていれば、気持ちのいいところとして扱う")]
            public float Radius;
        }

        [Tooltip("気持ちのいいところ。1つも設定しなければ、体のどこを触っても気持ちいいものとして扱う")]
        [SerializeField] private SweetSpot[] _spots = new SweetSpot[0];

        [Tooltip("視線で気持ちのいいところを探す距離。プレイヤーのインタラクト距離より少し長くしておく")]
        [SerializeField] private float _probeDistance = 4f;

        [Header("Gizmo")]
        [SerializeField] private Color _gizmoColor = new Color(1f, 0.5f, 0.7f, 0.5f);

        /// <summary>気持ちのいいところが1つも設定されていないか</summary>
        public bool IsEmpty => _spots == null || _spots.Length == 0;

        /// <summary>
        /// 視線がいずれかの気持ちのいいところをとらえているかを判定します。
        /// 1つも設定されていない場合は、どこを触っても気持ちいいものとして true を返します。
        /// </summary>
        public bool IsAimedAt(Ray ray)
        {
            if (IsEmpty) return true;

            foreach (var spot in _spots)
            {
                if (spot.Point == null) continue;
                if (IsAimedAtSpot(ray, spot)) return true;
            }

            return false;
        }

        private bool IsAimedAtSpot(Ray ray, SweetSpot spot)
        {
            Vector3 toSpot = spot.Point.position - ray.origin;

            // 視線に沿ってどれだけ前方にあるか。背後や遠すぎる点は対象外
            float distanceAlongRay = Vector3.Dot(toSpot, ray.direction.normalized);
            if (distanceAlongRay < 0f || distanceAlongRay > _probeDistance) return false;

            Vector3 nearestPointOnRay = ray.origin + ray.direction.normalized * distanceAlongRay;
            return (spot.Point.position - nearestPointOnRay).sqrMagnitude <= spot.Radius * spot.Radius;
        }

        private void OnDrawGizmosSelected()
        {
            if (_spots == null) return;

            Gizmos.color = _gizmoColor;
            foreach (var spot in _spots)
            {
                if (spot.Point == null) continue;
                Gizmos.DrawSphere(spot.Point.position, spot.Radius);
            }
        }

        private void OnValidate()
        {
            _probeDistance = Mathf.Max(0f, _probeDistance);

            if (_spots == null) return;
            for (int i = 0; i < _spots.Length; i++)
            {
                _spots[i].Radius = Mathf.Max(0f, _spots[i].Radius);
            }
        }
    }
}
