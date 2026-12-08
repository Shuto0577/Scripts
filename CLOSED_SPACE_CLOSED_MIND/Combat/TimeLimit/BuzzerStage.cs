using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 制限時間のブザーの1段階。残り時間がこの秒数以下になったら、この間隔で鳴らす。
    /// 残りが少ない段階ほど間隔を短くして、時間に追われている感じを強める。
    /// </summary>
    [Serializable]
    public struct BuzzerStage
    {
        [Tooltip("残り時間がこの秒数以下になったら、この段階にする")]
        [SerializeField]
        [Min(0f)]
        private float _fromRemainingSeconds;

        [Tooltip("ブザーを鳴らす間隔（秒）。ブザー1回分の長さより短いと、前の音に重なる")]
        [SerializeField]
        [Min(0.1f)]
        private float _intervalSeconds;

        public BuzzerStage(float fromRemainingSeconds, float intervalSeconds)
        {
            _fromRemainingSeconds = fromRemainingSeconds;
            _intervalSeconds = intervalSeconds;
        }

        public float FromRemainingSeconds => _fromRemainingSeconds;

        public float IntervalSeconds => _intervalSeconds;
    }
}
