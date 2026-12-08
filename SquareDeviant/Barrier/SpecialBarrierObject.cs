using UnityEngine;

public class SpecialBarrierObject : BarrierObject
{
    [Header("特殊効果設定")]
    [Tooltip("壊れた時に生成するトラップのプレハブ")]
    [SerializeField] private GameObject trapPrefab;

    protected override void OnBreak()
    {
        // 罠オブジェクト自身のライフサイクル（OnEnable）に起動処理を委譲することで、密結合を防ぐアーキテクチャ
        if (trapPrefab != null)
        {
            ObjectPoolManager.Instance.GetObject(trapPrefab, transform.position, Quaternion.identity);
        }

        base.OnBreak();
    }
}
