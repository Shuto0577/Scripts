using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;

public class DebugShockwaveSpawner : MonoBehaviour
{
    [Header("生成するPrefab")]
    [SerializeField] private GameObject shockwavePrefab;

    [Header("生成間隔（秒）")]
    [SerializeField] private float spawnInterval = 2.0f;

    private void Start()
    {
        SpawnLoopRoutine(this.GetCancellationTokenOnDestroy()).Forget();
    }

    private async UniTaskVoid SpawnLoopRoutine(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (shockwavePrefab != null && ObjectPoolManager.Instance != null)
                {
                    GameObject obj = ObjectPoolManager.Instance.GetObject(shockwavePrefab, transform.position, Quaternion.identity);

                    var shockwave = obj.GetComponent<MadShockwave>();
                    if (shockwave != null)
                    {
                        shockwave.Initialize();
                    }
                }

                await UniTask.Delay(TimeSpan.FromSeconds(spawnInterval), cancellationToken: token);
            }
        }
        catch (OperationCanceledException)
        {
            // プレイ終了時に安全に停止するため
        }
    }
}