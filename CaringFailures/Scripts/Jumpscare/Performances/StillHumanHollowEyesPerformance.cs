namespace CaringFailures
{
    /// <summary>
    /// 首を180度回し、眼球を体へ埋めて窪みにしたままプレイヤーを見つめ続ける演出。
    ///
    /// 専用アニメーション NoEye は AvatarMask で頭部だけに掛かる Face Layer のものなので、
    /// 体は通常の待機（Idle Walk Blend Tree）のままになる。
    /// 歩かせないための移動停止は JumpScareState が、
    /// ステータス由来の表情を止める処理は BaseCaringTargetBehaviour.BeginJumpscare が行うため、
    /// ここでやることは顔のフラグを立てることだけになる。
    /// </summary>
    public class StillHumanHollowEyesPerformance : StillHumanPerformance
    {
        protected override void OnStillHumanBegin()
        {
            StillHuman.Visuals.SetPerformanceBool(StillHumanAnimHashes.Jumpscare_NoEye, true);
        }

        protected override void OnStillHumanEnd()
        {
            StillHuman.Visuals.SetPerformanceBool(StillHumanAnimHashes.Jumpscare_NoEye, false);
        }
    }
}
