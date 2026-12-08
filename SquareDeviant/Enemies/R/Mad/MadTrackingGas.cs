using UnityEngine;
using Cysharp.Threading.Tasks;

public class MadTrackingGas : MonoBehaviour
{

    [SerializeField] private float duration = 10f;
    [SerializeField] private float trackingSpeed = 3.0f;
    [SerializeField] private float reverseDuration = 5.0f;
    [SerializeField] private AudioClip gasSE;

    private Transform _playerTransform;
    private Rigidbody2D _rb;
    private bool _isActive;
    private ParticleSystem _ps;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _ps = GetComponentInChildren<ParticleSystem>();
    }

    public void Initialize()
    {
        AudioManager.Instance.PlaySE(gasSE);
        _isActive = true;

        if (_rb != null) _rb.linearVelocity = Vector2.zero;
        if (_ps != null) _ps.Play(true);

        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) _playerTransform = p.transform;

        TrackingRoutine().Forget();
    }

    private async UniTaskVoid TrackingRoutine()
    {
        var token = this.GetCancellationTokenOnDestroy();
        try
        {
            float elapsed = 0f;
            while (elapsed < duration && _isActive)
            {
                if (_playerTransform != null)
                {
                    Vector2 dir = (_playerTransform.position - transform.position).normalized;
                    if (_rb != null)
                    {
                        _rb.linearVelocity = dir * trackingSpeed;
                    }
                    else
                    {
                        transform.position += (Vector3)(dir * trackingSpeed * Time.fixedDeltaTime);
                    }
                }
                else
                {
                    if (_rb != null) _rb.linearVelocity = Vector2.zero;
                }

                elapsed += Time.fixedDeltaTime;
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }

            // 寿命が尽きたら、エフェクトが完全に消え去るまで待ってからReleaseする
            _isActive = false;
            if (_rb != null) _rb.linearVelocity = Vector2.zero;

            if (_ps != null)
            {
                _ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                while (_ps.IsAlive(true))
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
                }
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            _isActive = false;
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            if (gameObject.activeInHierarchy) ObjectPoolManager.Instance.Release(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!_isActive) return;

        if (collision.CompareTag("Player"))
        {
            var status = collision.GetComponent<CharacterStatus>() ?? collision.GetComponentInParent<CharacterStatus>();
            if (status != null)
            {
                status.ApplyInputReverse(reverseDuration);
            }
        }
    }
}
