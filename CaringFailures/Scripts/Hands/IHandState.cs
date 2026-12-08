namespace CaringFailures
{
    /// <summary>
    /// 片手の状態。手ごとに1つだけ持ち、毎フレーム追従先と weight を決める。
    /// 左右の手は別々の状態を持てる（片手で持ったまま、もう片方で触れる等）。
    /// </summary>
    public interface IHandState
    {
        /// <param name="current">前のフレームのこの手の結果。weight を途切れさせずに続けるために使う</param>
        /// <param name="deltaTime">0 のときは時間を進めず、追従先だけを今の姿勢に合わせ直す</param>
        HandTarget Tick(HandTarget current, float deltaTime);
    }
}
