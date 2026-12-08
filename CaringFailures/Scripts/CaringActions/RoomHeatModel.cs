using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 部屋の温度の変わり方（外気との熱のやり取りと、エアコンの力）。
    ///
    /// 以前はエアコンを入れると室温が設定温度へまっすぐ向かい、外気がまったく効かなかった。
    /// 切ると毎秒2℃で外気温へ寄るため、数秒で外気温と同じになっていた。
    /// どちらも天気や季節を気にする必要がなく、温度管理の意味が無かった。
    ///
    /// ここでは、室温は常に外気温へ引っ張られる（差に比例。断熱が良いほどゆっくり）。
    /// エアコンはそれに逆らって設定温度へ近づけるが、1秒に動かせる温度には上限がある。
    /// 外から入る熱がエアコンの力を上回る日（真冬の雨の夜など）は、設定温度まで届かない。
    /// </summary>
    [Serializable]
    public class RoomHeatModel
    {
        [Tooltip("断熱の度合い（秒）。エアコンを切ると、外気温との差がこの時間で約6割縮まる。" +
                 "大きいほど外気の影響を受けにくい")]
        [SerializeField, Min(1f)] private float _insulationSeconds = 90f;

        [Tooltip("エアコンが1秒に動かせる温度（℃/秒）。外から入る熱（外気温との差 ÷ 断熱の度合い）より小さいと、" +
                 "設定温度まで届かない")]
        [SerializeField, Min(0f)] private float _acPowerPerSecond = 0.2f;

        /// <summary>
        /// 室温を deltaTime 秒ぶん進める。
        /// </summary>
        public float Step(float roomTemperature, float outdoorTemperature, bool isACOn, float targetTemperature,
            float deltaTime)
        {
            if (deltaTime <= 0f) return roomTemperature;

            float leakPerSecond = (outdoorTemperature - roomTemperature) / _insulationSeconds;

            float acPerSecond = 0f;
            if (isACOn)
            {
                // このフレームで設定温度に届くのに要る分から、外から入る分を差し引いたものがエアコンの仕事。
                // 力の上限を超える分はできないので、届かない日は外気に押し負ける
                float neededPerSecond = (targetTemperature - roomTemperature) / deltaTime - leakPerSecond;
                acPerSecond = Mathf.Clamp(neededPerSecond, -_acPowerPerSecond, _acPowerPerSecond);
            }

            return roomTemperature + (leakPerSecond + acPerSecond) * deltaTime;
        }
    }
}
