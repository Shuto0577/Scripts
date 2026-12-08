using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 振り返りで見せる場面の候補1つ。指標が検知し始めた瞬間か、比べるための基準として無作為に選んだ瞬間。
    /// 場面は時刻ではなく、その前後の録画で思い出してもらう（説明の文は付けない。何を測っているかを伝えないため）。
    /// </summary>
    public sealed class PanicMoment
    {
        /// <summary>この記録の中での通し番号（1から）。</summary>
        public int Index;

        /// <summary>場面の時刻（Time.time）。ログと突き合わせるためのもので、答える人には見せない。</summary>
        public float Time;

        public PanicMomentKind Kind;

        /// <summary>検知した指標の名前（「逃避」など）。基準の場面では空。</summary>
        public string Signal = string.Empty;

        /// <summary>その瞬間にスコアが 0 より大きかった指標の名前。基準の場面と比べる分析に使う。</summary>
        public readonly List<string> ActiveSignals = new List<string>();

        public float PanicScore;

        /// <summary>録画が無い時に代わりに見せる、その瞬間の画面。録画があれば null。</summary>
        public Texture2D Still;
    }
}
