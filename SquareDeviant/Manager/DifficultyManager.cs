using UnityEngine;
using System;

public class DifficultyManager : MonoBehaviour
{
    public static DifficultyManager Instance { get; private set; }

    public enum DifficultyLevel
    {
        Easy,
        Normal,
        Hard
    }

    [Header("現在の難易度")]
    [SerializeField] private DifficultyLevel currentDifficulty = DifficultyLevel.Normal;

    public DifficultyLevel CurrentDifficulty => currentDifficulty;

    public event Action<DifficultyLevel> OnDifficultyChanged;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void SetDifficulty(DifficultyLevel newDifficulty)
    {
        currentDifficulty = newDifficulty;
        OnDifficultyChanged?.Invoke(currentDifficulty);
        Debug.Log($"難易度が {currentDifficulty} に変更されました！");
    }

    public float GetEnemyDamageMultiplier()
    {
        switch (currentDifficulty)
        {
            case DifficultyLevel.Easy: return 0.75f;
            case DifficultyLevel.Normal: return 1.0f;
            case DifficultyLevel.Hard: return 2f;
            default: return 1.0f;
        }
    }

    public float GetEnemyHpMultiplier()
    {
        switch (currentDifficulty)
        {
            case DifficultyLevel.Easy: return 0.75f;
            case DifficultyLevel.Normal: return 1.0f;
            case DifficultyLevel.Hard: return 1.5f;
            default: return 1.0f;
        }
    }
}