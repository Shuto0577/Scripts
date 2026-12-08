using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ST-Remover：ステータスをすべて解除する。
    ///
    /// パラメータ起因のステータス（噴火・空腹・不潔・デブ・暴走危機・ハイテンション・
    /// メランコリー・ルンルン）は、単にフラグを外すだけだと該当パラメータが閾値を
    /// 超えたままなので次のチェックで即座に再付与されてしまう。そのため、これらは
    /// 該当パラメータをステータス付与条件の数値から絶対値25の差をとる値まで動かし、
    /// 条件を満たさなくなることで自然に解除させる（アイテム案.md の※注記のルール）。
    /// 閾値・パラメータ・上限下限の判定は CaringTargetSpeciesData から取得するため、
    /// 種族ごとの閾値設定と食い違うことがない。
    ///
    /// イベント起因のステータス（居眠り・かまちょ・寝不足等）はパラメータを持たないため、
    /// そのまま解除する。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/Medicine/AllStatusRemover", fileName = "NewAllStatusRemover")]
    public class AllStatusRemoverMedicine : MedicineEffect
    {
        public override void Apply(BaseCaringTargetBehaviour target)
        {
            if (target == null) return;

            var species = target.Parameters.SpeciesData;
            // 列挙中に RemoveStatus で ActiveStatuses が変化するため、先にスナップショットを取る
            var activeStatuses = new List<StatusType>(target.StatusController.ActiveStatuses);

            foreach (var status in activeStatuses)
            {
                if (species != null && species.TryGetParameterThreshold(status, out ParameterType param, out float threshold, out bool isUpperThreshold))
                {
                    // パラメータ起因：閾値から絶対値25離れた値まで戻す（条件を満たさなくなり自然に解除される）
                    float newVal = isUpperThreshold ? threshold - 25f : threshold + 25f;
                    target.Parameters.SetParameterWithCause(param, newVal, ParameterChangeCause.Medicine);
                }
                else
                {
                    // イベント起因：直接解除する
                    target.StatusController.RemoveStatus(status);
                }
            }

            Debug.Log("[AllStatusRemoverMedicine] ST-Remover使用：全ステータスを解除した。");
        }
    }
}
