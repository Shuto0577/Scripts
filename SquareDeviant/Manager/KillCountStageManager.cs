using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;
using System;

public class KillCountStageManager : MonoBehaviour
{
    [Header("ステージ設定")]
    [Tooltip("クリアに必要な目標撃破数")]
    public int targetKillCount = 20;

    [Tooltip("このステージの敵スポナー")]
    public EnemySpawner stageSpawner;

    [System.Serializable]
    public class EliteSpawnTrigger
    {
        [Tooltip("この撃破数に達した時に発動")]
        public int killCountThreshold;
        [Tooltip("エリートを何体予約するか")]
        public int eliteAmount = 1;
        [Tooltip("出現させる特定のエリート（空の場合はSpawnerのデフォルトが呼ばれます）")]
        public List<GameObject> specificElitesToSpawn;

        [HideInInspector] public bool hasTriggered = false;
    }

    [Header("エリート乱入設定")]
    [Tooltip("特定の撃破数に達した時にエリートを出現させる設定")]
    public List<EliteSpawnTrigger> eliteTriggers;

    [Header("イベント")]
    [Tooltip("目標撃破数を達成した時に呼ばれるイベント（クリアUIの表示など）")]
    public UnityEvent onStageClearEvent;

    private int _currentKillCount = 0;
    private bool _isCleared = false;
    private bool _spawnStopped = false;

    private void Start()
    {
        _currentKillCount = 0;
        _isCleared = false;
        _spawnStopped = false;

        if (stageSpawner != null)
        {
            stageSpawner.OnEnemySpawned += HandleEnemySpawned;
            stageSpawner.StartSpawning();
        }
    }

    private void Update()
    {
        if (_spawnStopped && !_isCleared)
        {
            if (stageSpawner != null && stageSpawner.CurrentActiveCount <= 0)
            {
                StageClear();
            }
        }
    }

    private void HandleEnemySpawned(GameObject enemy)
    {
        var status = enemy.GetComponent<EnemyStatus>();
        if (status != null)
        {
            // メモリリーク防止のため一度実行されたら自身を解除する
            Action deathAction = null;
            deathAction = () =>
            {
                OnEnemyDied();
                status.OnDeath -= deathAction;
            };

            status.OnDeath += deathAction;
        }
    }

    private void OnEnemyDied()
    {
        if (_isCleared) return;

        _currentKillCount++;
        Debug.Log($"【KillCountStageManager】敵撃破！ 現在: {_currentKillCount} / 目標: {targetKillCount}");

        CheckEliteTriggers();

        if (!_spawnStopped && _currentKillCount >= targetKillCount)
        {
            _spawnStopped = true;
            Debug.Log("【KillCountStageManager】目標撃破数到達！新規スポーンを停止。残り敵を倒し次第クリアとなります。");

            if (stageSpawner != null)
            {
                stageSpawner.StopSpawning();
            }
        }
    }

    private void CheckEliteTriggers()
    {
        foreach (var trigger in eliteTriggers)
        {
            if (!trigger.hasTriggered && _currentKillCount >= trigger.killCountThreshold)
            {
                trigger.hasTriggered = true;
                if (stageSpawner != null)
                {
                    if (trigger.specificElitesToSpawn != null && trigger.specificElitesToSpawn.Count > 0)
                    {
                        for (int i = 0; i < trigger.eliteAmount; i++)
                        {
                            GameObject selectedElite = trigger.specificElitesToSpawn[UnityEngine.Random.Range(0, trigger.specificElitesToSpawn.Count)];
                            stageSpawner.RequestSpecificSpawn(selectedElite, 1);
                        }
                    }
                    else
                    {
                        stageSpawner.RequestEliteSpawn(trigger.eliteAmount);
                    }
                }
            }
        }
    }

    private void StageClear()
    {
        _isCleared = true;
        Debug.Log("【KillCountStageManager】全敵撃破確認！ステージクリア！");

        if (BattleManager.Instance != null)
        {
            BattleManager.Instance.GameClear(null, false);
        }

        onStageClearEvent?.Invoke();
    }

    private void OnDestroy()
    {
        // マネージャーが破棄される時は安全のためイベント購読を解除する
        if (stageSpawner != null)
        {
            stageSpawner.OnEnemySpawned -= HandleEnemySpawned;
        }
    }
}