using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 喜びの舞の調整値。StillHumanBehaviour の Inspector に出す。
    /// 威力を切り替える区間はここではなく、クリップの AnimationEvent で決める。
    /// </summary>
    [System.Serializable]
    public class StillHumanDanceSettings
    {
        [Tooltip("この行動で使う当たり判定HitSet")]
        public HitSet DanceHitSet;

        [Tooltip("舞の移動で開始位置から離れる最大距離（m）。" +
                 "Blender の dance_of_joy_add_travel.py が最後に出す「開始位置からの最大距離」を入れる")]
        [Min(0f)] public float TravelRadius = 0.76f;

        [Tooltip("移動の最大距離に加えて、周りに空けておく余裕（m）。" +
                 "NavMesh の端（壁・家具）までの距離が 最大距離＋これ に満たない場所では舞を選ばない。" +
                 "回転中に広げた腕まで壁に入れたくない場合は大きくする")]
        [Min(0f)] public float ExtraClearance = 0.3f;
    }
}
