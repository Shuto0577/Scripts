using UnityEngine;
using System.Collections.Generic;

public class RecursiveTriangleController : S_EnemyBaseController
{
    [Header("RecursiveTriangle 設定")]
    public GameObject gasketBombPrefab;
    public GameObject laserBeamPrefab;
    public GameObject delaunayNodePrefab;

    [Header("ギャスケット爆弾設定 (N1)")]
    public int maxRecursiveDepth = 3;
    public float explosionDelay = 1.5f;

    [Header("コッホ雪片設定 (S1)")]
    [Range(1, 4)] public int kochIteration = 3;

    [Header("フェーズ設定")]
    public float phase2Threshold = 0.5f;

    [Header("クールダウン設定")]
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
        ChangeState(new RT_MoveState(this));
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
            ChangeState(new RT_MoveState(this)); // フェーズ移行時にステート再設定（パラメータ更新等のため）
        }
    }

    private void UpdateCooldowns()
    {
        if (_s1Timer > 0) _s1Timer -= Time.deltaTime;
        if (_s2Timer > 0) _s2Timer -= Time.deltaTime;
    }

    public bool IsS1Available() => CurrentPhase >= 2 && _s1Timer <= 0;
    public bool IsS2Available() => CurrentPhase >= 2 && _s2Timer <= 0;

    public void UseS1() => _s1Timer = s1Cooldown;
    public void UseS2() => _s2Timer = s2Cooldown;
}
