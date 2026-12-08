using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class ObjectPoolManager : MonoBehaviour
{
    public static ObjectPoolManager Instance { get; private set; }
    private Dictionary<string, Stack<GameObject>> poolDictionary = new Dictionary<string, Stack<GameObject>>();
    private GameObject poolParent;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            poolParent = new GameObject("BulletPool");
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public GameObject GetObject(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        string key = prefab.name;

        if (!poolDictionary.ContainsKey(key))
        {
            poolDictionary.Add(key, new Stack<GameObject>());
        }

        GameObject bulletToSpawn = null;

        // 万が一Destroyされてnullになったものを除去するため
        while (poolDictionary[key].Count > 0)
        {
            GameObject obj = poolDictionary[key].Pop();
            if (obj != null)
            {
                bulletToSpawn = obj;
                break;
            }
        }

        if (bulletToSpawn == null)
        {
            bulletToSpawn = Instantiate(prefab);
            bulletToSpawn.name = prefab.name;
        }

        bulletToSpawn.transform.SetParent(poolParent.transform);
        bulletToSpawn.transform.position = position;
        bulletToSpawn.transform.rotation = rotation;
        bulletToSpawn.transform.localScale = prefab.transform.localScale; // プール再利用時のスケール異常を防ぐためリセット
        bulletToSpawn.SetActive(true); // 座標設定後にOnEnableを発火させるため最後に呼ぶ

        return bulletToSpawn;
    }

    /// <summary>
    /// 指定した親の子オブジェクトとして取得する。
    /// SetActive前にSetParentすることで、AutoReturnToPoolが親の座標系で正しく動作する。
    /// </summary>
    public GameObject GetObject(GameObject prefab, Transform parent, Vector3 localPosition, Quaternion localRotation)
    {
        string key = prefab.name;

        if (!poolDictionary.ContainsKey(key))
        {
            poolDictionary.Add(key, new Stack<GameObject>());
        }

        GameObject bulletToSpawn = null;

        while (poolDictionary[key].Count > 0)
        {
            GameObject obj = poolDictionary[key].Pop();
            if (obj != null)
            {
                bulletToSpawn = obj;
                break;
            }
        }

        if (bulletToSpawn == null)
        {
            bulletToSpawn = Instantiate(prefab);
            bulletToSpawn.name = prefab.name;
        }

        bulletToSpawn.transform.SetParent(parent, worldPositionStays: false);
        bulletToSpawn.transform.localPosition = localPosition;
        bulletToSpawn.transform.localRotation = localRotation;
        bulletToSpawn.transform.localScale = prefab.transform.localScale; // プール再利用時のスケール異常を防ぐためリセット
        bulletToSpawn.SetActive(true);

        return bulletToSpawn;
    }

    public void Release(GameObject obj, float delay = 0f)
    {
        if (obj == null) return;

        if (delay <= 0f)
        {
            DeactivateAndPush(obj);
        }
        else
        {
            ReleaseAsync(obj, delay).Forget();
        }
    }

    private async UniTaskVoid ReleaseAsync(GameObject obj, float delay)
    {
        var token = this.GetCancellationTokenOnDestroy();
        await UniTask.Delay(System.TimeSpan.FromSeconds(delay), cancellationToken: token);

        DeactivateAndPush(obj);
    }

    private void DeactivateAndPush(GameObject obj)
    {
        if (obj == null) return;

        // 再利用時に前の親を引き継がないよう、返却前にpoolParentへ戻す
        obj.transform.SetParent(poolParent.transform, worldPositionStays: false);
        obj.SetActive(false);
        string key = obj.name;

        if (poolDictionary.ContainsKey(key))
        {
            if (!poolDictionary[key].Contains(obj))
            {
                poolDictionary[key].Push(obj);
            }
        }
        else
        {
            var newStack = new Stack<GameObject>();
            newStack.Push(obj);
            poolDictionary.Add(key, newStack);
        }
    }
}
