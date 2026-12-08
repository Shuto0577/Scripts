using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 餌袋の実体が持つ中身の残量。1袋ぶんを使い切ると袋そのものが無くなる。
    ///
    /// 残量を FoodData（ScriptableObject）ではなく実体側に持たせているのは、
    /// ItemData は同じ種類の袋すべてで共有されるアセットであり、そこへ残量を書くと
    /// 2袋目を買っても減ったままになるうえ、Playを終えても値がアセットに残るため。
    /// 遊び道具の耐久度と同じく「実体側のランタイム状態」として扱う。
    /// </summary>
    public class FoodBagContents : MonoBehaviour

    {
        [Tooltip("1袋に入っている餌の量。FoodContainer の「容器に入れられる最大量」と同じ単位で指定する。" +
                 "容器の最大量より多くすれば1袋で複数回ぶん盛り付けられる")]
        [SerializeField] private float _capacity = 200f;

        public float Capacity => _capacity;

        /// <summary>袋に残っている量</summary>
        public float Remaining { get; private set; }

        public bool IsEmpty => Remaining <= 0f;

        /// <summary>袋の残量の割合（0.0～1.0）。袋の見た目のしぼみ具合等に使える</summary>
        public float RemainingRatio => _capacity > 0f ? Mathf.Clamp01(Remaining / _capacity) : 0f;

        /// <summary>残量が減ったとき。日をまたいで引き継ぐための記録（OwnedItemVisibility）が購読する。</summary>
        public event Action RemainingChanged;

        private void Awake() => Remaining = _capacity;

        /// <summary>
        /// 袋から餌を取り出す。残量が足りない場合は残っているぶんだけ返す。
        /// </summary>
        /// <returns>実際に取り出せた量</returns>
        public float Take(float amount)
        {
            float taken = Mathf.Min(Remaining, Mathf.Max(0f, amount));
            Remaining -= taken;
            if (taken > 0f) RemainingChanged?.Invoke();
            return taken;
        }

        /// <summary>残量を割合で設定する。前日までに減った分を、シーンを読み込んだ直後に戻すために使う。</summary>
        public void SetRemainingRatio(float ratio) => Remaining = _capacity * Mathf.Clamp01(ratio);
    }
}
