using UnityEngine;
using System.Collections.Generic;

public class BarrierManager : MonoBehaviour
{
    public static BarrierManager Instance { get; private set; }

    [Tooltip("バリアプレハブのデフォルト（各SOでoverride可能）")]
    [SerializeField] private GameObject defaultBarrierPrefab;

    private List<GameObject> activeBarriers = new List<GameObject>();

    public IReadOnlyList<GameObject> ActiveBarriers => activeBarriers;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public void SpawnPattern(Vector3 center, Quaternion rotation, IBarrierPattern pattern, BarrierSettings settings, List<GameObject> prefabs = null, bool clearPrevious = true)
    {
        if (clearPrevious)
        {
            ClearAllBarriers();
        }

        pattern?.Spawn(this, center, rotation, settings, prefabs);
    }

    public GameObject SpawnBarrier(GameObject prefabOverride, Vector3 pos, Vector3 rotation, bool followEnemy)
    {
        GameObject prefab = prefabOverride != null ? prefabOverride : defaultBarrierPrefab;
        if (prefab == null)
        {
            Debug.LogWarning("[BarrierManager] No barrier prefab assigned!");
            return null;
        }

        GameObject obj = ObjectPoolManager.Instance.GetObject(prefab, pos, Quaternion.Euler(rotation));

        // オブジェクトプールの再利用時、以前のアタッチメントが残存して予期せぬ挙動を引き起こすことを防ぐため、動的追加コンポーネントを明示的に破棄する
        var wrappingMover = obj.GetComponent<WrappingMover>();
        if (wrappingMover != null) wrappingMover.enabled = false;

        // リファクタリングによるクラス名変更や依存関係の不整合時にも確実にクリーンアップを行うためのフォールバック処理
        var orbitMover = obj.GetComponent("OrbitBarrierMover") as MonoBehaviour;
        if (orbitMover != null) Destroy(orbitMover);

        var orbitMoverOld = obj.GetComponent("OrbitMover") as MonoBehaviour;
        if (orbitMoverOld != null) Destroy(orbitMoverOld);

        var barrier = obj.GetComponent<BarrierObject>();
        if (barrier != null)
        {
            barrier.Initialize();
        }

        if (followEnemy)
        {
            GameObject enemy = GameObject.FindGameObjectWithTag("Enemy");
            if (enemy != null) obj.transform.SetParent(enemy.transform);
        }
        else
        {
            // プーリングによるインスタンス再利用時、古い親オブジェクトのTransform情報（スケールや回転）の影響を完全に断ち切るため、ルート階層へリセットする
            obj.transform.SetParent(null);
        }

        activeBarriers.Add(obj);
        return obj;
    }

    public void ClearAllBarriers()
    {
        foreach (var barrier in activeBarriers)
        {
            if (barrier != null) ObjectPoolManager.Instance.Release(barrier);
        }
        activeBarriers.Clear();
    }
}