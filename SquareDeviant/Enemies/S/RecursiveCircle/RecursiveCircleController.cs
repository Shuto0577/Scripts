using UnityEngine;

public class RecursiveCircleController : S_EnemyBaseController
{
    [Header("RecursiveCircle 設定")]
    public GameObject boomerangBulletPrefab;
    public GameObject cycloidBulletPrefab;
    public GameObject sacredBeamPrefab;

    public float orbitSpeed = 6.0f;
    public float trackSpeed = 5.0f;
    public float rotationRadius = 2.0f;
    public int minFlowerOfLifeOverlapCount = 1;
    public int maxFlowerOfLifeOverlapCount = 7;

    [Header("フェーズ設定")]
    public float phase2Threshold = 0.5f;

    public int CurrentPhase { get; private set; } = 1;

    [Header("クールダウン設定")]
    public float s1Cooldown = 15.0f;
    private float _s1Timer;

    public float sacredBeamCooldown = 15.0f;
    private float _sacredBeamTimer;

    [Header("SE")]
    public AudioClip boomerangSE;
    public AudioClip boomerangCatchSE;
    public AudioClip cycloidSE;
    public AudioClip sinShotSE;
    public AudioClip sacredBeamWarningSE;
    public AudioClip sacredBeamSE;

    protected override void Start()
    {
        base.Start();
        _sacredBeamTimer = sacredBeamCooldown;
        _s1Timer = s1Cooldown;
    }

    protected override void SetInitialState()
    {
        ChangeState(new RC_MoveState(this));
    }

    protected override void Update()
    {
        base.Update();
        CheckPhase();
        if (_sacredBeamTimer > 0) _sacredBeamTimer -= Time.deltaTime;
        if (_s1Timer > 0) _s1Timer -= Time.deltaTime;
    }

    private void CheckPhase()
    {
        if (Status == null) return;
        float hpRatio = (float)Status.CurrentLife / Status.AdjustedMaxLife;

        if (CurrentPhase == 1 && hpRatio <= phase2Threshold)
        {
            CurrentPhase = 2;
            // Phase2移行演出として即発動させるため
            _sacredBeamTimer = sacredBeamCooldown;
            ChangeState(new RC_SacredState(this));
        }
    }

    public bool IsSacredBeamReady()
    {
        return CurrentPhase == 2 && _sacredBeamTimer <= 0;
    }

    public bool IsS1Ready()
    {
        return _s1Timer <= 0;
    }

    public void UseS1()
    {
        _s1Timer = s1Cooldown;
    }

    public void OnSacredBeamFinished()
    {
        _sacredBeamTimer = sacredBeamCooldown;
        ChangeState(new RC_MoveState(this));
    }
}
