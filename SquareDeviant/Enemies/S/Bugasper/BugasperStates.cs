using UnityEngine;
using Cysharp.Threading.Tasks;

public class BugasperState : S_EnemyState
{
    protected BugasperController mController;
    public BugasperState(BugasperController controller) : base(controller)
    {
        mController = controller as BugasperController;
    }
}

public class BugasperIdleState : BugasperState
{
    private float _timer;
    private float _moveInterval;

    public BugasperIdleState(BugasperController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        _moveInterval = Random.Range(1.0f, 2.0f);
    }

    public override void Update()
    {
        if (mController.target == null) return;
        _timer += Time.deltaTime;

        float dist = Vector2.Distance(mController.transform.position, mController.target.position);
        if (dist <= mController.screamRange)
        {
            mController.ChangeState(new BugasperScreamState(mController));
            return;
        }

        if (_timer > _moveInterval)
        {
            mController.ChangeState(new BugasperMoveState(mController));
        }
    }
}

public class BugasperMoveState : BugasperState
{
    private float _timer;
    private float _duration;

    public BugasperMoveState(BugasperController core) : base(core) { }

    public override void Enter()
    {
        _timer = 0f;
        _duration = Random.Range(1.0f, 2.0f);

        if (mController.target != null)
        {
            Vector2 dir = (mController.target.position - mController.transform.position).normalized;
            mController.Rb.linearVelocity = dir * 2.0f;
            mController.ForceFacing(dir);
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (mController.target != null && Vector2.Distance(mController.transform.position, mController.target.position) <= mController.screamRange)
        {
            mController.ChangeState(new BugasperScreamState(mController));
            return;
        }

        if (_timer > _duration)
        {
            mController.ChangeState(new BugasperIdleState(mController));
        }
    }
}

public class BugasperScreamState : BugasperState
{
    public BugasperScreamState(BugasperController core) : base(core) { }

    public override void Enter()
    {
        mController.Rb.linearVelocity = Vector2.zero;
        ScreamSequence().Forget();
    }

    private async UniTaskVoid ScreamSequence()
    {
        var token = mController.GetCancellationTokenOnDestroy();

        float shakeDuration = 1.0f;
        float shakeTime = 0f;
        Vector2 originalPos = mController.transform.position;
        float shakeMagnitude = 0.1f;

        while (shakeTime < shakeDuration)
        {
            shakeTime += Time.deltaTime;
            Vector2 offset = Random.insideUnitCircle * shakeMagnitude;
            mController.transform.position = originalPos + offset;

            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
        }
        mController.transform.position = originalPos;

        AudioClip clip = null;
        if (mController.screamSounds != null && mController.screamSounds.Length > 0)
        {
            clip = mController.screamSounds[Random.Range(0, mController.screamSounds.Length)];
        }

        float attackDuration = (clip != null) ? clip.length : 2.0f;

        mController.Anim.SetBool("scream", true);
        if (clip != null) AudioManager.Instance.PlaySE(clip);

        // エフェクト & 判定ループ (音声再生中ずっと判定を出すか、一回だけか。要件的には「叫んでいる間」なので継続判定or一回判定でDuration維持)

        if (mController.screamEffect != null)
        {
            EffectManager.Instance.PlayEffect(mController.screamEffect, mController.transform.position, mController.screamEffectRadius);
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(mController.transform.position, mController.screamEffectRadius);
        foreach (var hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                var damageable = hit.GetComponent<IDamageable>();
                if (damageable != null) damageable.TakeDamage(mController.Status.GetScaledDamage(mController.screamDamage));

                if (mController.hitEffect != null)
                {
                    EffectManager.Instance.PlayEffect(mController.hitEffect, hit.transform.position);
                }

                var sharp = hit.GetComponent<SharpController>();
                if (sharp != null) sharp.Stun(mController.stunDuration);
            }
        }

        await UniTask.Delay(System.TimeSpan.FromSeconds(attackDuration), cancellationToken: token);

        mController.Anim.SetBool("scream", false);
        mController.ChangeState(new BugasperIdleState(mController));
    }
}

public class BugasperStunState : BugasperState
{
    private float _duration;
    public BugasperStunState(BugasperController core, float duration) : base(core) { _duration = duration; }
    public override void Enter()
    {
    }
    public override void Update()
    {
        _duration -= Time.deltaTime;
        if (_duration <= 0) mController.ChangeState(new BugasperIdleState(mController));
    }
}
