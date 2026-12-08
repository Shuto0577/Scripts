using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;

public class EnemySpawner : MonoBehaviour
{
    [Header("スポーン設定")]
    [Tooltip("通常敵（Mob）のプレハブ一覧")]
    [SerializeField] private List<GameObject> mobPrefabs;
    [Tooltip("エリート敵（Elite）のデフォルトプレハブ一覧（指定がない場合用）")]
    [SerializeField] private List<GameObject> elitePrefabs;

    [Tooltip("フィールド上に同時に存在できる最大数")]
    [SerializeField] private int baseMaxEnemiesOnField = 3;
    private int maxEnemiesOnField;
    [Tooltip("何秒ごとにスポーン判定を行うか")]
    [SerializeField] private float spawnInterval = 5f;

    [Header("スポーン範囲 (BoxCollider2Dを複数指定)")]
    [Tooltip("空のオブジェクトにBoxCollider2D(IsTrigger=true)を付け、コの字型などに配置して登録してください")]
    [SerializeField] private BoxCollider2D[] spawnAreas;

    void Start()
    {
        ApplyDifficultySettings();
    }

    public void IncreaseMaxEnemies(int amount)
    {
        maxEnemiesOnField += amount;
        Debug.Log($"[EnemySpawner] 同時配置数の上限が {maxEnemiesOnField} に増加しました！");
    }

    // ステージ進行度やウェーブクリアの判定を外部から行うために公開
    public Action<GameObject> OnEnemySpawned;
    public int TotalSpawnedCount { get; private set; }
    public int CurrentActiveCount
    {
        get
        {
            // オブジェクトプールによる使い回しが行われるため、参照が残っていても非アクティブなら死んだとみなす必要がある
            _activeEnemies.RemoveAll(e => e == null || !e.activeInHierarchy);
            return _activeEnemies.Count;
        }
    }

    private List<GameObject> _activeEnemies = new List<GameObject>();
    private CancellationTokenSource _cts;

    private int _pendingRandomEliteSpawns = 0;

    // ボス戦や特定イベント等で特定の敵を確定でスポーンさせるために順序を保証するキューイングが必要
    private Queue<GameObject> _specificSpawnQueue = new Queue<GameObject>();

    public void RequestEliteSpawn(int amount = 1)
    {
        _pendingRandomEliteSpawns += amount;
        Debug.Log($"[EnemySpawner] エリート生成が予約されました！ 現在の予約数: {_pendingRandomEliteSpawns}");
    }

    public void RequestSpecificSpawn(GameObject specificPrefab, int amount = 1)
    {
        if (specificPrefab == null) return;
        for (int i = 0; i < amount; i++)
        {
            _specificSpawnQueue.Enqueue(specificPrefab);
        }
        Debug.Log($"[EnemySpawner] 特定の敵 ({specificPrefab.name}) の生成が {amount} 体予約されました！");
    }

    public void StartSpawning()
    {
        if (_cts != null) return;

        TotalSpawnedCount = 0;
        _pendingRandomEliteSpawns = 0;
        _specificSpawnQueue.Clear();
        _activeEnemies.Clear();
        _cts = new CancellationTokenSource();

        SpawnRoutine(_cts.Token).Forget();
        Debug.Log("[EnemySpawner] スポーン開始！");
    }

    public void StopSpawning()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        Debug.Log("[EnemySpawner] スポーン停止。");
    }

    private void OnDisable()
    {
        StopSpawning();
    }

    private async UniTaskVoid SpawnRoutine(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (GameMaster.Instance != null && GameMaster.Instance.CurrentState != GameMaster.GameState.Gameplay)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                    continue;
                }

                _activeEnemies.RemoveAll(e => e == null || !e.activeInHierarchy);

                if (_activeEnemies.Count < maxEnemiesOnField && (mobPrefabs.Count > 0 || elitePrefabs.Count > 0) && spawnAreas.Length > 0)
                {
                    if (mobPrefabs.Count > 0 || elitePrefabs.Count > 0 || _specificSpawnQueue.Count > 0)
                    {
                        SpawnEnemy();
                    }
                }

                await UniTask.Delay(TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
            }
        }
        catch (OperationCanceledException) { }
    }

    private void SpawnEnemy()
    {
        GameObject prefabToSpawn = null;

        // イベント進行（特定敵） > 難易度調整（エリート） > 通常湧きの順で優先度をつけ、意図しない難易度低下やイベント進行不能を防ぐ
        if (_specificSpawnQueue.Count > 0)
        {
            prefabToSpawn = _specificSpawnQueue.Dequeue();
        }
        else if (_pendingRandomEliteSpawns > 0 && elitePrefabs.Count > 0)
        {
            prefabToSpawn = elitePrefabs[UnityEngine.Random.Range(0, elitePrefabs.Count)];
            _pendingRandomEliteSpawns--;
        }
        else if (mobPrefabs.Count > 0)
        {
            prefabToSpawn = mobPrefabs[UnityEngine.Random.Range(0, mobPrefabs.Count)];
        }

        if (prefabToSpawn == null) return;

        BoxCollider2D selectedArea = GetRandomAreaByWeight();
        Vector2 spawnPos = GetRandomPointInBox(selectedArea);

        GameObject enemy = ObjectPoolManager.Instance.GetObject(prefabToSpawn, spawnPos, Quaternion.identity);

        _activeEnemies.Add(enemy);
        TotalSpawnedCount++;
        OnEnemySpawned?.Invoke(enemy);
    }

    // 面積の異なる複数のスポーン領域が存在する場合、単純なランダム選択だと狭い領域に敵が密集してしまうため、面積に比例した重み付け抽選を行う
    private BoxCollider2D GetRandomAreaByWeight()
    {
        float totalArea = 0f;
        foreach (var box in spawnAreas)
        {
            totalArea += box.size.x * box.transform.lossyScale.x * (box.size.y * box.transform.lossyScale.y);
        }

        float r = UnityEngine.Random.Range(0f, totalArea);
        float current = 0f;

        foreach (var box in spawnAreas)
        {
            float area = box.size.x * box.transform.lossyScale.x * (box.size.y * box.transform.lossyScale.y);
            current += area;
            if (r <= current) return box;
        }
        return spawnAreas[0];
    }

    private Vector2 GetRandomPointInBox(BoxCollider2D box)
    {
        Bounds bounds = box.bounds;
        float x = UnityEngine.Random.Range(bounds.min.x, bounds.max.x);
        float y = UnityEngine.Random.Range(bounds.min.y, bounds.max.y);
        return new Vector2(x, y);
    }

    private void ApplyDifficultySettings()
    {
        maxEnemiesOnField = baseMaxEnemiesOnField;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                maxEnemiesOnField -= 1;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                maxEnemiesOnField += 1;
                break;
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (spawnAreas == null) return;
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.4f);
        foreach (var box in spawnAreas)
        {
            if (box != null)
            {
                Gizmos.matrix = box.transform.localToWorldMatrix;
                Gizmos.DrawCube(box.offset, box.size);
            }
        }
    }
#endif
}