using UnityEngine;
using UnityEngine.Events;
using System;
using System.Collections.Generic;

public class DestructibleObject : MonoBehaviour, IDamageable
{
    [Header("耐久値設定")]
    [SerializeField] private int baseMaxHp = 100;
    private int maxHp;
    [Tooltip("これがTrueだと、難易度によるHp補正がかかる")]
    [SerializeField] private bool useDifficultyAdjustment = false;
    private int currentHp;

    [Header("破壊エフェクト")]
    [SerializeField] private EffectDataSO destroyEffectPrefab;

    [System.Serializable]
    public class DamagePhase
    {
        [Tooltip("このHP割合（0.0〜1.0）以下になったら発動")]
        public float hpThresholdRatio;
        [Tooltip("表示させる子オブジェクト（ヒビ割れ画像など）")]
        public GameObject phaseObject;
        [Tooltip("発動時に鳴らす警告音やイベント")]
        public UnityEvent onPhaseReached;

        [HideInInspector] public bool isReached = false;
    }

    [Header("ダメージフェーズ設定（HP割合が高い順：0.7 → 0.3 のように設定）")]
    [SerializeField] private List<DamagePhase> damagePhases;

    // スクリプトから購読するためのイベント
    public event Action OnDestroyed;

    // インスペクターから設定できる死亡時イベント
    [Header("破壊時イベント")]
    public UnityEvent onDeathEvent;

    private bool _isClearTarget = false;

    public void SetAsClearTarget()
    {
        _isClearTarget = true;
    }

    public void PlayDestroyEffect()
    {
        if (destroyEffectPrefab != null)
        {
            EffectManager.Instance.PlayEffect(destroyEffectPrefab, transform.position, 3f);
        }
    }

    private void Start()
    {
        if (useDifficultyAdjustment)
        {
            AppryDifficultyAdjustment();
        }
        else
        {
            maxHp = baseMaxHp;
        }

        currentHp = maxHp;
        ResetPhases();
        CheckPhases();
    }

    private void AppryDifficultyAdjustment()
    {
        maxHp = baseMaxHp;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                maxHp = (int)(maxHp * 0.75f);
            break;

            case DifficultyManager.DifficultyLevel.Normal:
                // baseに従う
            break;

            case DifficultyManager.DifficultyLevel.Hard:
                maxHp = (int)(maxHp * 1.25f);
            break;
        }
    }

    private void OnEnable()
    {
        if (useDifficultyAdjustment)
        {
            AppryDifficultyAdjustment();
        }
        else
        {
            maxHp = baseMaxHp;
        }
        
        currentHp = maxHp;
        ResetPhases();
        CheckPhases();

        Debug.Log($"ObjectのHpが{currentHp}に設定されました");
    }

    private void ResetPhases()
    {
        foreach (var phase in damagePhases)
        {
            phase.isReached = false;
            if (phase.phaseObject != null) phase.phaseObject.SetActive(false);
        }
    }

    public void TakeDamage(int damage)
    {
        if (currentHp <= 0) return;

        currentHp -= damage;
        CheckPhases();

        if (currentHp <= 0)
        {
            Break();
        }
    }

    private void CheckPhases()
    {
        float currentRatio = (float)currentHp / maxHp;
        DamagePhase currentActivePhase = null;


        foreach (var phase in damagePhases)
        {
            if (currentRatio <= phase.hpThresholdRatio)
            {
                currentActivePhase = phase;

                if (!phase.isReached)
                {
                    phase.isReached = true;
                    phase.onPhaseReached?.Invoke();
                }
            }
        }


        foreach (var phase in damagePhases)
        {
            if (phase.phaseObject != null)
            {
                phase.phaseObject.SetActive(phase == currentActivePhase);
            }
        }
    }

    private void Break()
    {
        // 親オブジェクトが非アクティブ化される際に巻き込まれて消滅するのを防ぎ、破壊後の残骸をシーン上に永続させるための切り離し処理
        foreach (var phase in damagePhases)
        {
            if (phase.phaseObject != null && phase.phaseObject.activeSelf)
            {
                phase.phaseObject.transform.SetParent(null, true);
            }
        }

        OnDestroyed?.Invoke();
        onDeathEvent?.Invoke();

        if (_isClearTarget)
        {
            // 進行管理をStageManagerに委譲しているため、ここでは非表示化を行わない。非同期演出の競合（エフェクト再生前にオブジェクトが消滅する事態）を防ぐための設計
        }
        else
        {
            PlayDestroyEffect();
            gameObject.SetActive(false);
        }
    }
}