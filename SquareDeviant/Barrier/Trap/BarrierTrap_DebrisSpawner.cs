using UnityEngine;
using Cysharp.Threading.Tasks;

public class BarrierTrap_DebrisSpawner : MonoBehaviour
{
    [SerializeField] private GameObject debrisPrefab;

    private System.Threading.CancellationTokenSource _cts;

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private void OnEnable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new System.Threading.CancellationTokenSource();
        SpawnSequence(_cts.Token).Forget();
    }

    private async UniTaskVoid SpawnSequence(System.Threading.CancellationToken token)
    {
        try
        {
            // オブジェクトプールからのインスタンス化直後、親（バリア）の座標同期が完了する前にスポーン方向を決定してしまうと、基準点がずれる問題を回避するため
            await UniTask.Yield(PlayerLoopTiming.Update, token);

            if (debrisPrefab != null)
            {
                Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
                foreach (var dir in dirs)
                {
                    GameObject obj = ObjectPoolManager.Instance.GetObject(debrisPrefab, transform.position, Quaternion.identity);
                    obj.GetComponent<BarrierTrap_Debris>().Initialize(dir, 0);
                }
            }

            ObjectPoolManager.Instance.Release(gameObject);
        }
        catch (System.OperationCanceledException)
        {
        }
    }
}