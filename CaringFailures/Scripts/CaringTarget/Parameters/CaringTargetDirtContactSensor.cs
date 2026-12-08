using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象が部屋の汚れやゴミに触れているかを調べる（仕様：清潔度は部屋の汚れやゴミに触れることで減少）。
    ///
    /// 判定するだけで、清潔度は触らない（CaringTargetParameters が反映する）。
    /// 体の大きさは NavMeshAgent の半径・高さを使う。化け物が床を占める範囲そのものなので、別に設定を持たせない。
    ///
    /// ・部屋の汚れ … 足元の円が床のシミに掛かっているか（DirtSystem）
    /// ・ゴミ　　　 … 体の範囲（カプセル）に、ゴミ袋・ノレンバで回収する物の当たり判定が入っているか
    /// </summary>
    public sealed class CaringTargetDirtContactSensor
    {
        /// <summary>
        /// ゴミとの接触判定で体の半径に足す余裕（メートル）。
        /// NavMeshAgent の半径は壁との間合いのぶん実際の体より細いことがあるため、触れた見た目と合うよう少し広げる。
        /// </summary>
        private const float GarbageContactMargin = 0.1f;

        /// <summary>同時に重なる当たり判定の上限。自分の体の当たり判定も入るため、少し多めに取る</summary>
        private static readonly Collider[] OverlapBuffer = new Collider[32];

        /// <summary>自分が出した汚れの猶予範囲。中心から出るまで、触れても数えない</summary>
        private readonly struct GraceZone
        {
            public readonly Vector3 Center;
            public readonly float Radius;

            public GraceZone(Vector3 center, float radius)
            {
                Center = center;
                Radius = radius;
            }
        }

        private readonly NavMeshAgent _agent;
        private readonly List<GraceZone> _graceZones = new List<GraceZone>();

        public CaringTargetDirtContactSensor(NavMeshAgent agent)
        {
            Assert.IsNotNull(agent,
                "[CaringTargetDirtContactSensor] NavMeshAgent が無いため、体の大きさが分からず汚れに触れたか判定できない。");
            _agent = agent;
        }

        /// <summary>
        /// 排泄・食べこぼしをした場所を猶予範囲にする。範囲の中にいる間は、出した直後の自分の汚れ・ゴミで
        /// 清潔度を下げない（出した瞬間から足元が汚れていて、動く前に減り始めるのを避ける）。
        /// 範囲から一度出れば猶予は終わり、戻ってきて触れたときは通常どおり数える。
        /// </summary>
        public void BeginOwnMessGrace(Vector3 center, float radius)
        {
            if (radius > 0f) _graceZones.Add(new GraceZone(center, radius));
        }

        /// <summary>部屋の汚れかゴミのどちらかに触れているか</summary>
        public bool IsTouchingDirtOrGarbage()
        {
            if (IsInOwnMessGrace()) return false;
            return IsTouchingStain() || IsTouchingGarbage();
        }

        /// <summary>猶予範囲の中にいるか。外へ出た範囲はここで捨てる。</summary>
        private bool IsInOwnMessGrace()
        {
            Vector3 position = _agent.transform.position;
            bool isInside = false;

            for (int i = _graceZones.Count - 1; i >= 0; i--)
            {
                GraceZone zone = _graceZones[i];
                Vector3 offset = position - zone.Center;
                offset.y = 0f;

                if (offset.sqrMagnitude > zone.Radius * zone.Radius) _graceZones.RemoveAt(i);
                else isInside = true;
            }
            return isInside;
        }

        private bool IsTouchingStain()
        {
            DirtSystem dirtSystem = DirtSystem.Instance;
            return dirtSystem != null && dirtSystem.IsSoilingAt(_agent.transform.position, _agent.radius);
        }

        private bool IsTouchingGarbage()
        {
            Transform body = _agent.transform;
            float radius = _agent.radius + GarbageContactMargin;
            Vector3 bottom = body.position + Vector3.up * radius;
            Vector3 top = body.position + Vector3.up * Mathf.Max(radius, _agent.height - radius);

            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, OverlapBuffer, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider other = OverlapBuffer[i];

                // 親は辿らない。破片は壊れた元オブジェクトの子なので、親の役割まで拾ってしまう（DebrisPiece 参照）
                if (other.TryGetComponent(out IVacuumable _)) return true;

                // 排泄物はゴミ袋で回収する部屋のゴミ（仕様書：ゴミ袋）
                if (other.GetComponentInParent<ExcrementBehaviour>() != null) return true;
            }
            return false;
        }
    }
}
