using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 手に持つアイテム実体の置き場所。視点アンカーの子にする／世界へ戻す（物理と IPickupable の停止・復帰を含む）と、
    /// 目標姿勢をアイテムの Transform へ書き込む。手の IK とは関わらない。
    ///
    /// 手ボーンの子にはしない（手がアイテムの GripPoint を追う設計のため、親子にすると循環する）。
    /// 実体は Destroy/Instantiate せず、SetParent と SetActive だけで扱うため、耐久度など実体側の状態は保たれる。
    /// </summary>
    public sealed class HeldItemMount
    {
        /// <summary>接地させる際、床にめり込ませないための隙間</summary>
        private const float GroundClearance = 0.005f;

        /// <summary>接地判定用のレイキャスト結果バッファ。置くたびに確保し直さないよう使い回す</summary>
        private static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        private readonly Transform _anchor;

        /// <summary>持ち主（プレイヤー）。接地判定で自分の体を床とみなさないために使う</summary>
        private readonly Transform _owner;

        /// <summary>姿勢を書き込む対象。何も付けていなければ null（手を伸ばしている間もまだ null）</summary>
        public GameObject Item { get; private set; }

        public HeldItemMount(Transform anchor, Transform owner)
        {
            _anchor = anchor;
            _owner = owner;
        }

        /// <summary>アイテムを視点アンカーの子にし、物理と IPickupable を止めて、姿勢を書き込む対象にする。</summary>
        public void Attach(GameObject item)
        {
            // worldPositionStays: 掴んだ瞬間に見た目がジャンプしないようにする
            item.transform.SetParent(_anchor, true);

            ItemPhysicsSetup.SuspendForCarry(item);
            SetPickupablesEnabled(item, false);
            Item = item;
        }

        /// <summary>
        /// 既に視点アンカーの子にしてある、物理を持たない物を姿勢を書き込む対象にする。
        /// </summary>
        public void Hold(GameObject item) => Item = item;

        /// <summary>姿勢を書き込むのをやめる。親子関係や物理はそのまま（隠すとき用）。</summary>
        public void Release() => Item = null;

        /// <summary>
        /// アイテムを世界へ戻す。真下に床があれば接地させてから物理を戻す（速度は与えない）。
        /// </summary>
        /// <param name="groundSnapDistance">真下の床を探す距離。0以下なら接地させず、その高さから落とす</param>
        public void DetachToWorld(GameObject item, float groundSnapDistance)
        {
            if (Item == item) Item = null;
            item.transform.SetParent(null, true);

            // 接地はコライダーを戻す前に行う（自分自身を床として拾わないようにするため）
            PlaceOnGround(item, groundSnapDistance);

            // 物理設定の窓口は ItemPhysicsSetup。これを経由して復帰させることで、
            // 「置いた瞬間に設定が失われて意図せず転がり出す」ことを防ぐ。
            ItemPhysicsSetup.RestoreAfterCarry(item);
            SetPickupablesEnabled(item, true);
        }

        /// <summary>目標姿勢をアイテムへ書き込む。付けていない・非表示の間は何もしない。</summary>
        public void ApplyPose(ItemPose pose)
        {
            if (Item == null || !Item.activeInHierarchy) return;

            var item = Item.transform;
            if (pose.IsWorldSpace)
            {
                pose.ResolveWorld(_anchor, out var position, out var rotation);
                item.SetPositionAndRotation(position, rotation);
                return;
            }

            // ローカル姿勢はそのまま代入する。視点アンカーの子なので、
            // このあとアンカー側が動いても（カメラのピッチ等）アイテムは自動的に付いてくる。
            item.SetLocalPositionAndRotation(pose.Position, pose.Rotation);
        }

        private static void SetPickupablesEnabled(GameObject item, bool enabled)
        {
            foreach (var behaviour in item.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour is IPickupable) behaviour.enabled = enabled;
            }
        }

        /// <summary>
        /// 手放す位置の真下に床があれば、アイテムの底面をそこへ接地させる。
        /// 落として転がったり弾んだりするのを防ぎ、その場にそっと置く形にする。
        /// 床が見つからない場合（段差の外へ手放した等）は何もせず物理に任せる。
        /// </summary>
        private void PlaceOnGround(GameObject item, float groundSnapDistance)
        {
            if (groundSnapDistance <= 0f) return;
            if (!TryGetWorldBounds(item, out var bounds)) return;

            // アイテム中心から下向きに探すため、底面までの分だけ距離を伸ばす
            float rayLength = groundSnapDistance + bounds.extents.y;
            int count = Physics.RaycastNonAlloc(bounds.center, Vector3.down, GroundHits, rayLength,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            float groundY = 0f;
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (hit.collider == null) continue;

                // 持ち主自身・アイテム自身は床ではない
                if (hit.collider.transform.IsChildOf(_owner)) continue;
                if (hit.collider.transform.IsChildOf(item.transform)) continue;

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    groundY = hit.point.y;
                }
            }

            if (nearest == float.MaxValue) return;

            // 原点が底面とは限らないため、原点と底面の差を保ったまま高さだけ合わせる
            float originToBottom = item.transform.position.y - bounds.min.y;
            Vector3 position = item.transform.position;
            item.transform.position = new Vector3(position.x, groundY + originToBottom + GroundClearance, position.z);
        }

        /// <summary>
        /// アイテムの見た目全体を含むワールド境界。接地させる際の底面を求めるために使う。
        /// コライダーは接地判定の直前に無効化されていて bounds が信頼できないため、Rendererから求める。
        /// </summary>
        private static bool TryGetWorldBounds(GameObject item, out Bounds bounds)
        {
            bounds = default;

            var renderers = Array.FindAll(item.GetComponentsInChildren<Renderer>(false),
                renderer => !EffectRenderers.IsEffect(renderer));
            if (renderers.Length == 0) return false;

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return true;
        }
    }
}
