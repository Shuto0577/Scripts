using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(LineRenderer))]
public class BarrierTrap_Laser : MonoBehaviour
{
    [SerializeField] private float warningTime = 1.0f;
    [SerializeField] private float laserDuration = 0.5f;
    [SerializeField] private int damage = 20;

    [Header("演出設定")]
    [SerializeField] private AudioClip beamSE;
    [Tooltip("警告エフェクト")]
    [SerializeField] private EffectDataSO warningEffect;
    [Tooltip("警告線の太さ")]
    [SerializeField] private float warningWidth = 1f;
    [Tooltip("ビーム撃ち終わり、光る球が消滅する時のエフェクト")]
    [SerializeField] private EffectDataSO destroyEffect;

    private LineRenderer _lr;
    private Transform _player;

    private System.Threading.CancellationTokenSource _cts;

    private void Awake()
    {
        _lr = GetComponent<LineRenderer>();
        // 事前警告エフェクト（EffectManagerのビーム）と本射撃（自身のLineRenderer）の役割を分離し、描画の競合と二重表示を防ぐため、初期状態は不可視とする
        _lr.enabled = false;
    }

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        if (_lr != null) _lr.enabled = false;
    }

    private void OnEnable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new System.Threading.CancellationTokenSource();
        _player = GameObject.FindGameObjectWithTag("Player")?.transform;
        FireLaserSequence(_cts.Token).Forget();
    }

    private async UniTaskVoid FireLaserSequence(System.Threading.CancellationToken token)
    {
        try
        {
            // オブジェクトプール再利用時、Transformの座標更新が完了する前に射線を確定してしまうことによるエイムのズレを防ぐため
            await UniTask.Yield(PlayerLoopTiming.Update, token);

            if (_player == null)
            {
                ReleaseTrap();
                return;
            }

            Vector2 dir = (_player.position - transform.position).normalized;
            // 画面外からのプレイヤー接近時もカバーできるよう、十分な射程距離を確保するための固定定数
            Vector2 endPos = (Vector2)transform.position + dir * 30f;

            if (warningEffect != null)
            {
                EffectManager.Instance.PlayBeamWarning(warningEffect, transform.position, endPos, warningTime, warningWidth);
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(warningTime), cancellationToken: token);

            _lr.enabled = true;
            _lr.SetPosition(0, transform.position);
            _lr.SetPosition(1, endPos);
            _lr.startWidth = 1.5f;
            _lr.endWidth = 1.5f;

            AudioManager.Instance.PlaySE(beamSE);

            RaycastHit2D hit = Physics2D.Raycast(transform.position, dir, 30f, LayerMask.GetMask("Player"));
            if (hit.collider != null)
            {
                hit.collider.GetComponent<IDamageable>()?.TakeDamage(damage);
            }

            float elapsed = 0f;
            while (elapsed < laserDuration)
            {
                elapsed += Time.deltaTime;
                float width = Mathf.Lerp(1.5f, 0f, elapsed / laserDuration);
                _lr.startWidth = width;
                _lr.endWidth = width;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (destroyEffect != null)
            {
                EffectManager.Instance.PlayEffect(destroyEffect, transform.position);
            }

            ReleaseTrap();
        }
        catch (System.OperationCanceledException)
        {
        }
    }

    private void ReleaseTrap()
    {
        _lr.enabled = false;
        ObjectPoolManager.Instance.Release(gameObject);
    }
}