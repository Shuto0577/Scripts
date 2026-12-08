namespace CaringFailures
{
    /// <summary>
    /// 人形。化け物が見つめている間だけ ToyData の継続効果（仕様では哀の減少）が適用される。
    ///
    /// 叩かれたときの効果は持たない想定なので、ToyData の「殴られた1回ごとの効果」は空にしておく。
    /// 耐久度1のため、殴られた時点で壊れて遊べなくなる。
    /// </summary>
    public class DollBehaviour : BaseToyBehaviour
    {
        public override bool CanTargetPlayAutonomously => true;

        /// <summary>見つめられている間だけ効果を出す。</summary>
        public override void OnPlayTick(BaseCaringTargetBehaviour target, ToyPlayAction action, float deltaTime)
        {
            if (!action.IsStare()) return;

            _toyData.ApplyContinuousEffects(target, deltaTime);
        }

        // 回収は専用ボタン（IPickupable）で行うため、インタラクト系の実装は不要。
    }
}
