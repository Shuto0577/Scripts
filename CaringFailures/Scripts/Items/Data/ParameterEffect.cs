using System;

namespace CaringFailures
{
    /// <summary>
    /// パラメータへの効果を表す構造体。
    /// アイテム使用・ステート処理などで適用される。
    /// </summary>
    [Serializable]
    public struct ParameterEffect
    {
        /// <summary>対象パラメータ</summary>
        public ParameterType targetParameter;

        /// <summary>変動量（正の値で増加、負の値で減少）</summary>
        public float amount;
    }
}
