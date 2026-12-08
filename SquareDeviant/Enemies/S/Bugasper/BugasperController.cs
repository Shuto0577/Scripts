using UnityEngine;
using Cysharp.Threading.Tasks;

public class BugasperController : S_EnemyBaseController
{
    [Header("Bugasper 設定")]
    public float baseDetectionRange = 10f;
    public float baseScreamRange = 2f;
    public float baseScreamEffectRadius = 4f;
    public float baseStunDuration = 2.0f;
    public int baseScreamDamage = 10;

    [HideInInspector]
    public float detectionRange;
    [HideInInspector]
    public float screamRange;
    [HideInInspector]
    public float screamEffectRadius;
    [HideInInspector]
    public float stunDuration;
    [HideInInspector]
    public int screamDamage;

    public EffectDataSO screamEffect;
    public EffectDataSO hitEffect;
    public AudioClip[] screamSounds;

    protected override void Awake()
    {
        base.Awake();
        // BaseではGetComponentInChildrenしかしていないため、自身についている場合は明示的に取得する
        // (GetComponentInChildrenは自身も含めるが、もし複数ある場合など確実にするため)
        if (Anim == null) Anim = GetComponent<Animator>();
        if (Anim == null) Anim = GetComponentInChildren<Animator>();
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new BugasperIdleState(this));
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        base.OnParried(knockbackForce);

        ChangeState(new BugasperStunState(this, 2.0f));
    }

    protected override void ApplyDifficultySettings()
    {
        detectionRange = baseDetectionRange;
        screamRange = baseScreamRange;
        screamEffectRadius = baseScreamEffectRadius;
        stunDuration = baseStunDuration;
        screamDamage = baseScreamDamage;
        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                detectionRange = baseDetectionRange * 0.75f;
                screamRange = baseScreamRange * 0.75f;
                screamEffectRadius = baseScreamEffectRadius * 0.75f;
                stunDuration = baseStunDuration * 0.75f;
                screamDamage = baseScreamDamage;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                detectionRange = baseDetectionRange * 1.0f;
                screamRange = baseScreamRange * 1.0f;
                screamEffectRadius = baseScreamEffectRadius * 1.0f;
                stunDuration = baseStunDuration * 1.0f;
                screamDamage = baseScreamDamage;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                detectionRange = baseDetectionRange * 1.25f;
                screamRange = baseScreamRange * 1.25f;
                screamEffectRadius = baseScreamEffectRadius * 1.25f;
                stunDuration = baseStunDuration * 1.25f;
                screamDamage = baseScreamDamage;
                break;
        }
    }
}
