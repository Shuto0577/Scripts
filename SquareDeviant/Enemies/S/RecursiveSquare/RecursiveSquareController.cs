using UnityEngine;
using System.Collections.Generic;

public class RecursiveSquareController : S_EnemyBaseController
{
    public GameObject lifeCellBulletPrefab;
    public GameObject dragonBulletPrefab;
    public GameObject gridBeamPrefab;

    public GameObject gliderProjectilePrefab;
    public float fireInterval = 0.2f;

    [Range(1, 15)] public int dragonCurveOrder = 10;

    [Range(2, 5)] public int hilbertCurveOrder = 3;

    public float phase2Threshold = 0.5f;

    public float s1Cooldown = 15.0f;
    public float s2Cooldown = 20.0f;
    private float _s1Timer;
    private float _s2Timer;

    public int CurrentPhase { get; private set; } = 1;

    protected override void Start()
    {
        base.Start();
        _s1Timer = s1Cooldown;
        _s2Timer = s2Cooldown;
    }

    protected override void SetInitialState()
    {
        ChangeState(new RS_MoveState(this));
    }

    protected override void Update()
    {
        base.Update();
        CheckPhase();
        UpdateCooldowns();
    }

    private void CheckPhase()
    {
        if (Status == null) return;
        float hpRatio = (float)Status.CurrentLife / Status.AdjustedMaxLife;

        if (CurrentPhase == 1 && hpRatio <= phase2Threshold)
        {
            CurrentPhase = 2;
        }
    }

    private void UpdateCooldowns()
    {
        if (_s1Timer > 0) _s1Timer -= Time.deltaTime;
        if (_s2Timer > 0) _s2Timer -= Time.deltaTime;
    }

    public bool IsS1Ready() => CurrentPhase >= 1 && _s1Timer <= 0;
    // フェーズ2でS1/S2を解禁するため

    public bool IsS1Available() => CurrentPhase >= 2 && _s1Timer <= 0;
    public bool IsS2Available() => CurrentPhase >= 2 && _s2Timer <= 0;

    public void UseS1() => _s1Timer = s1Cooldown;
    public void UseS2() => _s2Timer = s2Cooldown;
}
