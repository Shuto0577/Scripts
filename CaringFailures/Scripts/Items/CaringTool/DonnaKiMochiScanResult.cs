using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ドンナキーモチでスキャンした瞬間の化け物の状態。
    /// 値はスキャンボタンを押した時点で写し取り、その後の変化には追従しない（古いかもしれない情報になる）。
    /// </summary>
    public sealed class DonnaKiMochiScanResult
    {
        /// <summary>画面に出すパラメータと並び順。プレイヤー体力は化け物の値ではないので含めない</summary>
        public static readonly ParameterType[] DisplayedParameters =
        {
            ParameterType.Joy,
            ParameterType.Anger,
            ParameterType.Sorrow,
            ParameterType.Fun,
            ParameterType.Cleanliness,
            ParameterType.Fullness,
            ParameterType.Dissatisfaction,
        };

        public Sprite Portrait { get; }

        /// <summary>吹き出しに出すセリフ。ステータスが無ければ「ステータス無し」のセリフ1つ</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>DisplayedParameters と同じ並びの値</summary>
        public IReadOnlyList<float> ParameterValues { get; }

        /// <summary>パラメータのMax値（全パラメータ共通）。値の高い低いが分かるよう、値と並べて出す</summary>
        public float MaxValue => CaringTargetParameters.MaxValue;

        private DonnaKiMochiScanResult(Sprite portrait, IReadOnlyList<string> lines, IReadOnlyList<float> parameterValues)
        {
            Portrait = portrait;
            Lines = lines;
            ParameterValues = parameterValues;
        }

        public static DonnaKiMochiScanResult Capture(BaseCaringTargetBehaviour target, DonnaKiMochiProfile profile)
        {
            var values = new float[DisplayedParameters.Length];
            for (int i = 0; i < DisplayedParameters.Length; i++)
            {
                values[i] = target.Parameters.GetParameter(DisplayedParameters[i]);
            }

            // 付いた順ではなく定義順に並べ、スキャンのたびに並びが入れ替わらないようにする
            var statuses = new List<StatusType>(target.StatusController.ActiveStatuses);
            statuses.Sort();

            var lines = new List<string>(statuses.Count);
            foreach (var status in statuses) lines.Add(profile.LineOf(status));
            if (lines.Count == 0) lines.Add(profile.NoStatusLine);

            return new DonnaKiMochiScanResult(profile.Portrait, lines, values);
        }
    }
}
