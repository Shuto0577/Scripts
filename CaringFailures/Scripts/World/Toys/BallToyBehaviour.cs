using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ボール。殴られるたびに ToyData の「殴られた1回ごとの効果」が適用され、弾き飛ぶ。
    ///
    /// 遊ぶステートの Strike は毎回その時点のボールの位置まで歩いてから殴るため、
    /// 遊び方の配分を叩く一択にしておけば「飛んでった先を追いかけて殴り直す」動きになる。
    /// 転がる挙動そのものは ItemPhysicsSetup の RollFree 区分が担当する。
    /// 弾き飛ぶ勢いは AttackHitResolver が拳と物の衝突として計算する（重さ・材質・攻撃の強さで変わる）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BallToyBehaviour : BaseToyBehaviour
    {
        public override bool CanTargetPlayAutonomously => true;

        // 回収は専用ボタン（IPickupable）で行うため、インタラクト系の実装は不要。
    }
}
