using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;

public class MadShockwave : MonoBehaviour
{
    [Header("衝撃波の設定")]
    [SerializeField] private EffectDataSO mixShockwaveEffect;
    [SerializeField] private float waitBeforeShockwave = 0.8f;
    [SerializeField] private float shockwaveRadius = 5.0f;
    [SerializeField] private float knockbackForce = 25f;

    private CancellationTokenSource _cts;

    void OnDisable()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }
    }

    public void Initialize()
    {
        // もし既にタスクが走っていたら念のためリセット
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
        }

        _cts = new CancellationTokenSource();
        ShockwaveRoutine(_cts.Token).Forget();
    }

    private async UniTaskVoid ShockwaveRoutine(CancellationToken token)
    {
        try
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(waitBeforeShockwave), cancellationToken: token);

            try
            {
                if (mixShockwaveEffect != null)
                {
                    EffectManager.Instance.PlayEffect(mixShockwaveEffect, transform.position, shockwaveRadius);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"エフェクト再生エラー（無視して継続します）: {e.Message}");
            }

            HashSet<GameObject> hitPlayers = new HashSet<GameObject>();
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, shockwaveRadius);

            foreach (var hit in hits)
            {
                if (hit != null && hit.CompareTag("Player"))
                {
                    var status = hit.GetComponent<CharacterStatus>() ?? hit.GetComponentInParent<CharacterStatus>();
                    if (status != null)
                    {
                        GameObject rootObj = status.gameObject;
                        
                        if (!hitPlayers.Contains(rootObj))
                        {
                            hitPlayers.Add(rootObj);

                            Vector2 dir = (hit.transform.position - transform.position).normalized;
                            if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;

                            status.ApplyKnockback(dir * knockbackForce, 1.0f);
                        }
                    }
                }
            }

            if (!token.IsCancellationRequested && gameObject.activeInHierarchy)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, shockwaveRadius);
    }
}
