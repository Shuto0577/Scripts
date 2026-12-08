using UnityEngine;
using System;
using Cysharp.Threading.Tasks;
using System.Threading;

public class HammerBullet : BulletBase
{
    [SerializeField] private AudioClip reflectSE;
    [SerializeField] private AudioClip swingSE;
    [SerializeField] private EffectDataSO hitEffect;

    public Action<Vector3> OnReflectCallback;
    public Action<GameObject> OnHitBarrierCallback;

    public bool useReflectSE = true;

    private static int activeHammerCount = 0;

    private CancellationTokenSource _spinCts;

    protected override void OnEnable()
    {
        base.OnEnable();

        activeHammerCount++;
        if (activeHammerCount == 1)
        {
            AudioManager.Instance.SetLoopSound(swingSE);
        }

        _spinCts = new CancellationTokenSource();
        RotateHammer(_spinCts.Token).Forget();
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        activeHammerCount--;
        if (activeHammerCount <= 0)
        {
            activeHammerCount = 0;
            AudioManager.Instance.StopLoopSound(swingSE);
        }

        transform.rotation = Quaternion.identity;

        if (_spinCts != null)
        {
            _spinCts.Cancel();
            _spinCts.Dispose();
            _spinCts = null;
        }
    }

    private async UniTask RotateHammer(CancellationToken token)
    {
        float rotateSpeed = 360f * 3f;

        try
        {
            while (true)
            {
                transform.Rotate(0, 0, rotateSpeed * Time.fixedDeltaTime);
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    protected override void OnTriggerEnter2D(Collider2D other)
    {
        if (useReflectSE) AudioManager.Instance.PlaySE(reflectSE);

        if (other.CompareTag("Barrier"))
        {
            if (!useReflection) return;

            ReflectOnTrigger(other);
            OnReflectCallback?.Invoke(transform.position);
            OnHitBarrierCallback?.Invoke(other.gameObject);
            return;
        }
        else if (other.CompareTag("EdgeWall"))
        {
            if (!useReflection) return;

            ReflectOnTrigger(other);
            OnReflectCallback?.Invoke(transform.position);
            return;
        }
        else if (other.CompareTag("Player"))
        {
            EffectManager.Instance.PlayEffect(hitEffect, other.transform.position);
        }
        base.OnTriggerEnter2D(other);
    }

    protected override void OnCollisionEnter2D(Collision2D other)
    {
        if (other.gameObject.CompareTag("Barrier"))
        {
            if (useReflection)
            {
                Vector2 normal = other.contacts[0].normal;
                Vector3 direction = rb.linearVelocity;
                Vector3 result = Vector3.Reflect(direction, normal);
                rb.linearVelocity = result;

                float angle = Mathf.Atan2(result.y, result.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.AngleAxis(angle - 90f, Vector3.forward);

                bounceCount++;
                if (bounceCount >= maxBounceCount) Deactivate();

                OnReflectCallback?.Invoke(transform.position);
                OnHitBarrierCallback?.Invoke(other.gameObject);
                return;
            }
        }

        base.OnCollisionEnter2D(other);
    }

    private void ReflectOnTrigger(Collider2D other)
    {
        Vector2 closest = other.ClosestPoint(transform.position);
        Vector2 direction = rb.linearVelocity;
        Vector2 normal = ((Vector2)transform.position - closest).normalized;

        if (normal == Vector2.zero) normal = -direction.normalized;

        Vector3 result = Vector3.Reflect(direction, normal);

        rb.linearVelocity = result.normalized * rb.linearVelocity.magnitude;

        float angle = Mathf.Atan2(result.y, result.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle - 90f, Vector3.forward);

        bounceCount++;
        if (bounceCount >= maxBounceCount) Deactivate();
    }
}
