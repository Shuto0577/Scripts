using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// サプリメント効果の抽象基底 ScriptableObject。
    /// 新しい効果を追加するときはこのクラスを継承した ScriptableObject を作るだけでよい。
    /// PlayerStats や SupplementData の変更は不要。
    /// </summary>
    public abstract class SupplementEffect : ScriptableObject
    {
        [SerializeField, TextArea] private string _description;
        public string Description => _description;

        /// <summary>サプリメントを使用したときに呼ばれる。</summary>
        public abstract void Apply(PlayerStats stats);
    }
}
