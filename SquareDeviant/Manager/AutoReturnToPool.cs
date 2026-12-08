using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

public class AutoReturnToPool : MonoBehaviour
{
    [Tooltip("自動的にプールに戻るまでの時間。0の場合はParticleSystemの長さを自動取得します（ループPSは対象外）")]
    [SerializeField] private float duration = 0f;

    private ParticleSystem _ps;
    private CancellationTokenSource _cts;

    private void Awake()
    {
        _ps = GetComponent<ParticleSystem>();
    }

    private void OnEnable()
    {
        float waitTime = duration;

        if (waitTime <= 0f && _ps != null && !_ps.main.loop)
        {
            // ループしない設定のパーティクルのみdurationを自動取得
            waitTime = _ps.main.duration;
        }

        if (waitTime > 0f)
        {
            CancelTask();
            _cts = new CancellationTokenSource();
            AutoReturnRoutineAsync(waitTime, _cts.Token).Forget();
        }
        // waitTime <= 0（ループPS等）の場合は自動返却しない。外部からSoftReturn()で制御する
    }

    private void OnDisable()
    {
        // プール返却でSetActive(false)になった際にタスクを確実に止める
        CancelTask();
    }
    
    private void CancelTask()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }
    }

    private async UniTaskVoid AutoReturnRoutineAsync(float waitTime, CancellationToken token)
    {
        bool isCancelled = await UniTask.Delay(System.TimeSpan.FromSeconds(waitTime), cancellationToken: token).SuppressCancellationThrow();
        if (isCancelled) return;
        
        SoftReturn();
    }

    /// <summary>
    /// パーティクル放出を止め、既存パーティクルが自然に消えてからプールへ返す。
    /// ループPSや外部タイミング制御が必要なオブジェクトに対して外部から呼び出す。
    /// </summary>
    public void SoftReturn()
    {
        // 自動返却タスクが走っていれば止める（二重実行防止）
        CancelTask();

        if (_ps != null)
        {
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            // パーティクルの最大寿命だけ待ってからプールへ返す
            float fadeTime = _ps.main.startLifetime.constantMax;
            ObjectPoolManager.Instance.Release(gameObject, fadeTime > 0f ? fadeTime : 0f);
        }
        else
        {
            ObjectPoolManager.Instance.Release(gameObject);
        }
    }
}
