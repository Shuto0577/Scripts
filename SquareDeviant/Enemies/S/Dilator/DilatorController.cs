using UnityEngine;

public class DilatorController : S_EnemyBaseController
{
    [Header("Dilator 設定")]
    public float moveSpeed = 2.0f;
    public float dashSpeed = 12.0f;
    public float keepDistance = 6.0f;
    public float moveDuration = 3.0f;
    public float enlargeDuration = 1.0f;
    public float targetScale = 2.2f;
    public int dashDamage = 20;

    [Header("エフェクト")]
    public float shakeDuration = 0.3f;
    public float shakeMagnitude = 0.4f;

    private Vector3 _originalScale;
    private bool _isDashing = false;

    protected override void Awake()
    {
        base.Awake();
        _originalScale = transform.localScale;
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new DilatorMoveState(this));
    }

    public void SetScale(float scale)
    {
        transform.localScale = _originalScale * scale;
    }

    public void SetDashing(bool dashing)
    {
        _isDashing = dashing;
    }

    // TODO : 壁にはコライダーが重ならない設計にしているので、これが呼ばれない不具合あり
    protected override void FixedUpdate()
    {
        base.FixedUpdate();

        if (_isDashing)
        {
            Vector2 velocity = Rb.linearVelocity;
            if (velocity != Vector2.zero)
            {
                ContactFilter2D filter = new ContactFilter2D();
                filter.useTriggers = false;
                RaycastHit2D[] results = new RaycastHit2D[1];
                float checkDist = velocity.magnitude * Time.fixedDeltaTime + 0.15f;
                int count = Rb.Cast(velocity.normalized, filter, results, checkDist);
                if (count > 0 && results[0].collider != null)
                {
                    if (results[0].collider.CompareTag("EdgeWall") || results[0].collider.gameObject.layer == LayerMask.NameToLayer("Default"))
                    {
                        OnWallHit();
                    }
                }
            }
        }
    }

    public void OnWallHit()
    {
        CameraShake.Instance.Shake(shakeDuration, shakeMagnitude);
        ChangeState(new DilatorMoveState(this));
    }
}
