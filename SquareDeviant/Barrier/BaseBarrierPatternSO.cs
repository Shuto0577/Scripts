using UnityEngine;
using System.Collections.Generic;

public abstract class BaseBarrierPatternSO : ScriptableObject, IBarrierPattern
{
    [Header("デフォルトのバリア")]
    public List<GameObject> barrierPrefabs = new List<GameObject>();

    // リフレクションやインスペクタからの動的呼び出しにおいてシグネチャの不一致によるエラーを防ぐため、引数順序を固定
    public abstract void Spawn(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null);

    public abstract List<(Vector3 position, float angle)> GetSpawnPositions(Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null);

    protected GameObject GetRandomPrefab(List<GameObject> overridePrefabs)
    {
        if (overridePrefabs != null && overridePrefabs.Count > 0)
            return overridePrefabs[Random.Range(0, overridePrefabs.Count)];
        if (barrierPrefabs != null && barrierPrefabs.Count > 0)
            return barrierPrefabs[Random.Range(0, barrierPrefabs.Count)];
        return null;
    }

    protected Vector3 GetRotatedPosition(Vector3 center, Vector3 offset, Quaternion rotation)
    {
        return center + (rotation * offset);
    }

    protected float GetBarrierWidth(GameObject prefab)
    {
        if (prefab == null) return 1f;
        var sr = prefab.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
            return sr.sprite.bounds.size.x * prefab.transform.localScale.x;
        var col = prefab.GetComponent<BoxCollider2D>();
        if (col != null)
            return col.size.x * prefab.transform.localScale.x;
        return 1f;
    }
}
