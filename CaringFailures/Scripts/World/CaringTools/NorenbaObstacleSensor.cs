using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ノレンバの前方を見張り、よけるべき相手（プレイヤー・化け物・壊れていない物）を見つける。
    ///
    /// NavMeshAgent のよけ合いは、ほかの NavMeshAgent しか相手にしない。
    /// プレイヤーや部屋の物は NavMesh から見えないため、そのままだと足元を突き抜けて走り、
    /// 「プレイヤーや化け物をゴミとして吸いに行っている」ように見えていた。
    ///
    /// 相手は Rigidbody を持つ当たり判定で見つける（床・壁は Rigidbody を持たないので対象外）。
    /// 化け物の体は SkinnedBodyColliders が部位ごとに付けた箱（キネマティックな Rigidbody 付き）で見つかる。
    /// 部位の箱1つでは体の大きさにならないため、体全体を囲む箱で測る。
    /// 破片は吸う相手なので、よけない。
    /// </summary>
    [Serializable]
    public class NorenbaObstacleSensor
    {
        /// <summary>見つけた相手。横を回り込む地点を決めるのに使う</summary>
        public struct Obstacle
        {
            /// <summary>相手の中心（水平の位置を使う）</summary>
            public Vector3 Center;

            /// <summary>相手の水平方向の半分の幅（m）。囲む箱から求める</summary>
            public float HalfWidth;
        }

        [Tooltip("この距離（m）より近くの前方に、プレイヤー・化け物・壊れていない物があればよける")]
        [SerializeField, Min(0.1f)] private float _distance = 0.9f;

        [Tooltip("前方とみなす範囲（左右合わせた角度）。真横や後ろの相手は、離れていく途中なのでよけない")]
        [SerializeField, Range(30f, 360f)] private float _fieldOfView = 140f;

        [Tooltip("見張る高さ（m）。床から少し上を見て、床そのものや足元の破片に反応しないようにする")]
        [SerializeField, Min(0f)] private float _sensorHeight = 0.3f;

        private static readonly Collider[] Buffer = new Collider[32];

        /// <summary>
        /// 前方のいちばん近い相手を探す。
        /// </summary>
        public bool TryFindObstacleAhead(Transform self, Rigidbody ownBody, out Obstacle obstacle)
        {
            Vector3 origin = self.position;
            Vector3 forward = self.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            float nearest = float.MaxValue;
            obstacle = default;

            int count = Physics.OverlapSphereNonAlloc(origin + Vector3.up * _sensorHeight, _distance, Buffer,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = Buffer[i];
                var body = hit.attachedRigidbody;
                if (body == null || body == ownBody || DebrisPiece.IsDebris(hit)) continue;

                // 凹型や複数に分かれた当たり判定（化け物の体など）にも使えるよう、囲む箱の上のいちばん近い点で距離を測る
                Bounds bounds = SkinnedBodyColliders.TryGetWholeBodyBounds(hit, out Bounds wholeBody) ? wholeBody : hit.bounds;
                Vector3 offset = bounds.ClosestPoint(origin) - origin;
                offset.y = 0f;

                float distance = offset.magnitude;
                if (distance > _distance || distance >= nearest) continue;

                // 重なっている（中に入り込んだ）相手は向きが決まらないため、前にいるとみなす
                Vector3 toObstacle = offset.sqrMagnitude > 0.0001f ? offset.normalized : forward;
                if (Vector3.Angle(forward, toObstacle) > _fieldOfView * 0.5f) continue;

                nearest = distance;
                obstacle = new Obstacle
                {
                    Center = bounds.center,
                    HalfWidth = Mathf.Max(bounds.extents.x, bounds.extents.z),
                };
            }

            return nearest < float.MaxValue;
        }
    }
}
