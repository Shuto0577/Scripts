using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ドンナキーモチの画面に出す、化け物ごとの見た目とセリフ。
    /// 化け物ごとに変えるためコードには書かず、種類データ（CaringTargetSpeciesData）からこれを参照する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/CaringTarget/DonnaKiMochiProfile", fileName = "NewDonnaKiMochiProfile")]
    public class DonnaKiMochiProfile : ScriptableObject
    {
        [Serializable]
        public struct StatusLine
        {
            public StatusType status;
            [TextArea(1, 3)] public string line;
        }

        [Tooltip("画面の左下に出すデフォルメしたドット絵（64×64）")]
        [SerializeField] private Sprite _portrait;

        [Tooltip("ステータスごとのセリフ。吹き出しに出す。無いステータスはステータス名で代用し、警告を出す")]
        [SerializeField] private StatusLine[] _statusLines = Array.Empty<StatusLine>();

        [Tooltip("ステータスが何も付いていないときのセリフ")]
        [SerializeField, TextArea(1, 3)] private string _noStatusLine;

        public Sprite Portrait => _portrait;
        public string NoStatusLine => _noStatusLine;

        /// <summary>そのステータスのセリフ。未登録ならステータス名を返す</summary>
        public string LineOf(StatusType status)
        {
            foreach (var entry in _statusLines)
            {
                if (entry.status == status) return entry.line;
            }

            Debug.LogWarning($"[DonnaKiMochiProfile] {name} に「{GameTermLabels.Of(status)}」のセリフが無いため、ステータス名を出す。", this);
            return GameTermLabels.Of(status);
        }
    }
}
