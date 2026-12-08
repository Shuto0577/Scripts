using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 破壊で散らばった破片1つ。ゴミ袋で回収できる。
    ///
    /// Quick Destruction が生成した破片へ実行時に付けられるため、
    /// プレハブやシーンへ直接置く使い方は想定していない。
    /// 回収の判断と部屋の汚れへの反映は所有者（DestructibleDebrisCollector）が行い、
    /// ここは「ゴミ袋で触れる対象である」ことだけを受け持つ。
    /// </summary>
    public class DebrisPiece : MonoBehaviour, IItemTarget, IVacuumable
    {
        private DestructibleDebrisCollector _owner;

        /// <summary>
        /// このコライダーが破片かどうかを、レイヤーだけで判定する。
        ///
        /// 破片は壊れた元オブジェクトの子として残るため、親を辿ると
        /// 「遊び道具」「壊せる物」「拾える物」といった元の役割まで拾ってしまう。
        /// 親を辿る処理はこの判定で必ず打ち切ること。
        ///
        /// 化け物の攻撃のように「そもそも破片を対象にしない」場面では、
        /// これを呼ばずに Target Layer から Debris を外すこと。
        /// PhysX 側で弾かれるため、当たってから捨てるより確実で軽い。
        /// </summary>
        public static bool IsDebris(Component target)
            => target != null && target.gameObject.layer == LayerMask.NameToLayer(DebrisLayerName);

        /// <summary>破片に設定するレイヤー名。エディタで割り当てること</summary>
        public const string DebrisLayerName = "Debris";

        public void Initialize(DestructibleDebrisCollector owner)
        {
            _owner = owner;
        }

        public bool CanInteract(ItemData selectedItem)
            => selectedItem is CaringToolData tool && tool.ToolType == CaringToolType.GarbageBag;

        public void OnInteract(PlayerInteraction interactor)
        {
            _owner.Collect(this);
        }

        public Vector3 Position => transform.position;

        public void CollectByVacuum() => _owner.Collect(this);

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt() => "破片を回収する";
    }
}
