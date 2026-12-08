using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

public class MadDriftingGas : MonoBehaviour
{
    [SerializeField] private float waitBeforeMove = 1.0f;
    [SerializeField] private float duration = 10f;
    [SerializeField] private float speed = 2.0f;
    [SerializeField] private float hitRadius = 1.2f;
    [SerializeField] private int damagePerTick = 5;
    [SerializeField] private float tickInterval = 0.5f;
    [SerializeField] private AudioClip gasSE;

    private Vector2 _moveDirection;
    private float _nextChangeTime;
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

        DriftRoutine().Forget();
        DamageRoutine().Forget();
    }

    private async UniTaskVoid DriftRoutine()
    {
        var token = this.GetCancellationTokenOnDestroy();
        try
        {
            await UniTask.Delay(System.TimeSpan.FromSeconds(waitBeforeMove), cancellationToken: token);
            float elapsed = 0f;
            while (elapsed < duration - waitBeforeMove && _isActive)
            {
                if (Time.time >= _nextChangeTime)
                {
                    _moveDirection = Random.insideUnitCircle.normalized;
                    _nextChangeTime = Time.time + Random.Range(1.0f, 3.0f);
                }

                if (Camera.main != null)
                {
                    float minX = Camera.main.ViewportToWorldPoint(new Vector3(1f / 4.284f, 0, 0)).x;
                    float maxX = Camera.main.ViewportToWorldPoint(new Vector3(1f - (1f / 4.284f), 0, 0)).x;
                    float minY = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, 0)).y;
                    float maxY = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, 0)).y;

                    if (transform.position.x < minX + 0.5f && _moveDirection.x < 0) _moveDirection.x *= -1;
                    if (transform.position.x > maxX - 0.5f && _moveDirection.x > 0) _moveDirection.x *= -1;
                    if (transform.position.y < minY + 0.5f && _moveDirection.y < 0) _moveDirection.y *= -1;
                    if (transform.position.y > maxY - 0.5f && _moveDirection.y > 0) _moveDirection.y *= -1;
                }

                if (_rb != null)
                {
                    _rb.linearVelocity = _moveDirection * speed;
                }
                else
                {
                    transform.position += (Vector3)(_moveDirection * speed * Time.fixedDeltaTime);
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

    private async UniTaskVoid DamageRoutine()
    {
        var token = this.GetCancellationTokenOnDestroy();
        while (_isActive && !token.IsCancellationRequested)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, hitRadius);
            foreach (var hit in hits)
            {
                if (hit.CompareTag("Player"))
                {
                    var status = hit.GetComponent<CharacterStatus>() ?? hit.GetComponentInParent<CharacterStatus>();
                    if (status != null)
                    {
                        status.TakeDamage(damagePerTick);
                    }
                }
            }
            await UniTask.Delay(System.TimeSpan.FromSeconds(tickInterval), cancellationToken: token);
        }
    }
}
