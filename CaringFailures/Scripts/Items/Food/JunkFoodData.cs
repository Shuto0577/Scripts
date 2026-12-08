using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ジャンクフード：満腹度は通常の餌と同じ回復量だが、喜が30増加する。
    /// しかし、食べ散らかしを確定で行う（ゴミが発生し、床も汚れる）。
    ///
    /// 食べ散らかし（床の汚れとゴミ）は、どの餌でも起きる食べこぼしと同じ処理で、
    /// FoodData の Mess Chance（アセット側で 1.0 に設定）で確定にしている。
    /// ここでは喜の増加だけを行う。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Food/JunkFood", fileName = "NewJunkFood")]
    public class JunkFoodData : FoodData
    {
        [Tooltip("食べたときに増加する喜の量")]
        [SerializeField] private float _joyIncrease = 30f;

        public override void OnEaten(BaseCaringTargetBehaviour monster)
        {
            monster.Parameters.AddParameter(ParameterType.Joy, _joyIncrease, ParameterChangeCause.Food);
        }
    }
}
