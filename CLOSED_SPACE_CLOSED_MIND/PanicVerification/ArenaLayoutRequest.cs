using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary><see cref="ArenaLayoutGenerator"/> に渡す、配置の条件一式。</summary>
    public sealed class ArenaLayoutRequest
    {
        /// <summary>置いてよい床の範囲（ワールドの x, z。軸にそろった長方形）。</summary>
        public Rect Area;

        /// <summary>置いた物どうしの最小のすき間（m）。ボスもプレイヤーも通れる幅にする。</summary>
        public float MinGap;

        /// <summary>範囲の縁（壁・柵）から最低これだけ離す（m）。壁際に通れない細い隙間を作らないため。</summary>
        public float EdgeGap;

        /// <summary>1個を置く場所を探す回数。超えたらその1個は置かない。</summary>
        public int AttemptsPerItem = 40;

        public readonly List<ArenaKeepClear> KeepClear = new List<ArenaKeepClear>();

        /// <summary>置く順に並べた組。大きい物から置くほうが詰まりにくい。</summary>
        public readonly List<ArenaItemGroup> Groups = new List<ArenaItemGroup>();
    }
}
