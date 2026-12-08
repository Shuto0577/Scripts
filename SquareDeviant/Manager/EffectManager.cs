using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using Random = UnityEngine.Random;

public class EffectManager : MonoBehaviour
{
    public static EffectManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // 呼び出し元で生成されたエフェクトの追従やライフサイクル管理を行うため参照を返す
    public GameObject PlayEffect(EffectDataSO data, Vector3 position, float targetRadius = -1f)
    {
        if (data == null || data.prefabs == null || data.prefabs.Length == 0) return null;

        GameObject prefab = data.prefabs[Random.Range(0, data.prefabs.Length)];
        GameObject effectObj = ObjectPoolManager.Instance.GetObject(prefab, position, Quaternion.identity);

        if (targetRadius > 0f && data.baseRadius > 0f)
        {
            float scaleMultiplier = targetRadius / data.baseRadius;
            effectObj.transform.localScale = Vector3.one * scaleMultiplier;
        }
        else if (targetRadius <= 0f)
        {
            effectObj.transform.localScale = Vector3.one;
        }

        if (data.sounds != null && data.sounds.Length > 0)
        {
            AudioClip selectedSound = data.sounds[Random.Range(0, data.sounds.Length)];
            if (selectedSound != null)
            {
                AudioManager.Instance.PlaySE(selectedSound, data.volume);
            }
        }

        // 呼び出し元でエフェクトを操作したい場合のために返す
        return effectObj;
    }

    /// <summary>
    /// 親オブジェクトに追従する形でエフェクトを再生する。
    /// ObjectPoolManager側でSetActive前に親付けされるため、AutoReturnToPool等の処理が正常に動く。
    /// </summary>
    public GameObject PlayEffect(EffectDataSO data, Transform parent, Vector3 localPosition, float targetRadius = -1f)
    {
        if (data == null || data.prefabs == null || data.prefabs.Length == 0) return null;

        GameObject prefab = data.prefabs[Random.Range(0, data.prefabs.Length)];
        // 先に追加した親付け対応のGetObjectを使用する
        GameObject effectObj = ObjectPoolManager.Instance.GetObject(prefab, parent, localPosition, Quaternion.identity);

        if (targetRadius > 0f && data.baseRadius > 0f)
        {
            float scaleMultiplier = targetRadius / data.baseRadius;
            effectObj.transform.localScale = Vector3.one * scaleMultiplier;
        }
        else if (targetRadius <= 0f)
        {
            effectObj.transform.localScale = Vector3.one;
        }

        if (data.sounds != null && data.sounds.Length > 0)
        {
            AudioClip selectedSound = data.sounds[Random.Range(0, data.sounds.Length)];
            if (selectedSound != null)
            {
                AudioManager.Instance.PlaySE(selectedSound, data.volume);
            }
        }

        return effectObj;
    }

    public void PlayWarning(EffectDataSO data, Vector2 position, float duration, float radius, Transform followTarget = null)
    {
        if (data == null || data.prefabs == null || data.prefabs.Length == 0) return;

        GameObject prefab = data.prefabs[Random.Range(0, data.prefabs.Length)];
        GameObject obj = ObjectPoolManager.Instance.GetObject(prefab, position, Quaternion.identity);

        var warning = obj.GetComponent<ExplosionWarning>();
        if (warning != null)
        {
            warning.Initialize(duration, radius, followTarget);
        }
        else
        {
            Debug.LogWarning("指定されたプレハブに ExplosionWarning コンポーネントがアタッチされていません！");
        }

        if (data.sounds != null && data.sounds.Length > 0)
        {
            AudioClip selectedSound = data.sounds[Random.Range(0, data.sounds.Length)];
            if (selectedSound != null)
            {
                AudioManager.Instance.PlaySE(selectedSound, data.volume);
            }
        }
    }

    public GameObject PlayBeamWarning(EffectDataSO data, Vector2 startPos, Vector2 endPos, float duration, float width, Transform followTarget = null)
    {
        if (data == null || data.prefabs == null || data.prefabs.Length == 0) return null;

        GameObject prefab = data.prefabs[Random.Range(0, data.prefabs.Length)];
        GameObject obj = ObjectPoolManager.Instance.GetObject(prefab, startPos, Quaternion.identity);

        var warning = obj.GetComponent<BeamWarning>();
        if (warning != null)
        {
            warning.Initialize(startPos, endPos, duration, width, followTarget);
        }
        else
        {
            Debug.LogWarning("指定されたプレハブに BeamWarning コンポーネントがアタッチされていません！");
        }

        if (data.sounds != null && data.sounds.Length > 0)
        {
            AudioClip selectedSound = data.sounds[Random.Range(0, data.sounds.Length)];
            if (selectedSound != null)
            {
                AudioManager.Instance.PlaySE(selectedSound, data.volume);
            }
        }

        return obj;
    }


    [Header("バリア警告設定")]
    [SerializeField] private EffectDataSO barrierWarningEffectData;

    public async UniTask PlayBarrierWarningAsync(float duration, float radius, Transform followTarget, CancellationToken token)
    {
        if (barrierWarningEffectData == null || barrierWarningEffectData.prefabs == null || barrierWarningEffectData.prefabs.Length == 0) return;

        Vector3 spawnPos = followTarget != null ? followTarget.position : Vector3.zero;
        GameObject prefab = barrierWarningEffectData.prefabs[Random.Range(0, barrierWarningEffectData.prefabs.Length)];
        GameObject obj = ObjectPoolManager.Instance.GetObject(prefab, spawnPos, Quaternion.identity);

        var warning = obj.GetComponent<BarrierWarning>();
        if (warning != null)
        {
            warning.Initialize(duration, radius, followTarget);
        }

        if (barrierWarningEffectData.sounds != null && barrierWarningEffectData.sounds.Length > 0)
        {
            AudioManager.Instance.PlaySE(barrierWarningEffectData.sounds[0], barrierWarningEffectData.volume);
        }

        await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: token);
    }

    public async UniTask PlayBarrierWarningAsync(float duration, float radius, Vector3 position, CancellationToken token)
    {
        if (barrierWarningEffectData == null || barrierWarningEffectData.prefabs == null || barrierWarningEffectData.prefabs.Length == 0) return;

        GameObject prefab = barrierWarningEffectData.prefabs[Random.Range(0, barrierWarningEffectData.prefabs.Length)];
        GameObject obj = ObjectPoolManager.Instance.GetObject(prefab, position, Quaternion.identity);

        var warning = obj.GetComponent<BarrierWarning>();
        if (warning != null)
        {
            warning.Initialize(duration, radius, null);
        }

        if (barrierWarningEffectData.sounds != null && barrierWarningEffectData.sounds.Length > 0)
        {
            AudioManager.Instance.PlaySE(barrierWarningEffectData.sounds[0], barrierWarningEffectData.volume);
        }

        await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: token);
    }

    public async UniTask PlayBarrierWarningForPattern(
        float duration,
        IBarrierPattern pattern,
        Vector3 center,
        Quaternion rotation,
        BarrierSettings settings,
        System.Collections.Generic.List<GameObject> prefabs,
        CancellationToken token)
    {
        if (barrierWarningEffectData == null || barrierWarningEffectData.prefabs == null || barrierWarningEffectData.prefabs.Length == 0) return;
        if (pattern == null) return;

        var positions = pattern.GetSpawnPositions(center, rotation, settings, prefabs);
        if (positions == null || positions.Count == 0) return;

        GameObject samplePrefab = null;
        if (prefabs != null && prefabs.Count > 0) samplePrefab = prefabs[0];
        float barrierW = GetBarrierSize(samplePrefab).x;
        float barrierH = GetBarrierSize(samplePrefab).y;

        if (barrierWarningEffectData.sounds != null && barrierWarningEffectData.sounds.Length > 0)
        {
            AudioManager.Instance.PlaySE(barrierWarningEffectData.sounds[0], barrierWarningEffectData.volume);
        }

        foreach (var (pos, angle) in positions)
        {
            GameObject prefab = barrierWarningEffectData.prefabs[Random.Range(0, barrierWarningEffectData.prefabs.Length)];
            GameObject obj = ObjectPoolManager.Instance.GetObject(prefab, pos, Quaternion.identity);
            var warning = obj.GetComponent<BarrierWarning>();
            if (warning != null)
            {
                warning.Initialize(duration, barrierW, barrierH, angle);
            }
        }

        await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: token);
    }

    private Vector2 GetBarrierSize(GameObject prefab)
    {
        if (prefab == null) return Vector2.one;

        var col = prefab.GetComponentInChildren<BoxCollider2D>();
        if (col != null)
        {
            Transform t = col.transform;
            float scaleX = t.localScale.x;
            float scaleY = t.localScale.y;
            while (t.parent != null && t != prefab.transform)
            {
                t = t.parent;
                scaleX *= t.localScale.x;
                scaleY *= t.localScale.y;
            }
            return new Vector2(Mathf.Abs(col.size.x * scaleX), Mathf.Abs(col.size.y * scaleY));
        }

        var sr = prefab.GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            Transform t = sr.transform;
            float scaleX = t.localScale.x;
            float scaleY = t.localScale.y;
            while (t.parent != null && t != prefab.transform)
            {
                t = t.parent;
                scaleX *= t.localScale.x;
                scaleY *= t.localScale.y;
            }
            return new Vector2(Mathf.Abs(sr.sprite.bounds.size.x * scaleX), Mathf.Abs(sr.sprite.bounds.size.y * scaleY));
        }

        return new Vector2(prefab.transform.localScale.x, prefab.transform.localScale.y);
    }
}
