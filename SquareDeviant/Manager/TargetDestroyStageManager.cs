using UnityEngine;
using System;

public class TargetDestroyStageManager : MonoBehaviour
{
    [Header("ステージ設定")]
    [Tooltip("破壊目標のオブジェクト（入口のドアなど）")]
    public DestructibleObject targetObject;

    [Tooltip("このステージの敵スポナー")]
    public EnemySpawner stageSpawner;

    private void Start()
    {
        if (targetObject != null)
        {
            targetObject.SetAsClearTarget();
            targetObject.OnDestroyed += HandleStageClear;
        }

        if (stageSpawner != null)
        {
            stageSpawner.StartSpawning();
        }
    }

    private void HandleStageClear()
    {
        Debug.Log("【TargetDestroyStageManager】目標破壊を確認！ステージクリア！");

        if (stageSpawner != null)
        {
            stageSpawner.StopSpawning();
        }

        if (BattleManager.Instance != null)
        {
            Action playEffect = null;
            if (targetObject != null)
            {
                var target = targetObject;
                playEffect = () =>
                {
                    target.PlayDestroyEffect();
                    target.gameObject.SetActive(false);
                };
            }
            BattleManager.Instance.GameClear(playEffect, false);
        }
    }

    private void OnDestroy()
    {
        // メモリリーク防止のため明示的にイベント購読を解除
        if (targetObject != null)
        {
            targetObject.OnDestroyed -= HandleStageClear;
        }
    }
}