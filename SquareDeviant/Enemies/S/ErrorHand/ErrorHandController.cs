using UnityEngine;

public class ErrorHandController : S_EnemyBaseController
{
    [Header("ErrorHand 設定")]
    public float movementSpeed = 2.0f;
    public float searchRange = 10.0f;
    public float attackRange = 1.5f;
    public float lungeSpeed = 6.0f;
    public int meleeDamage = 15;
    
    [Header("揺らぎ設定")]
    public float wobbleFrequency = 2.0f;
    public float wobbleAmplitude = 1.0f;

    public AudioClip lungeSound;

    protected override void Awake()
    {
        base.Awake();
        if (Anim == null) Anim = GetComponent<Animator>();
        if (Anim == null) Anim = GetComponentInChildren<Animator>();
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new ErrorHandIdleState(this));
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        base.OnParried(knockbackForce);
        
        ChangeState(new ErrorHandStunState(this, 1.5f));
    }
}
