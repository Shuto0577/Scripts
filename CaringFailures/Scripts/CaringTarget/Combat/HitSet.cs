using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 攻撃の種類ごとに、どのHitDetectorIdを指定した当たり判定を使うかを指定できる。
/// </summary>
[CreateAssetMenu(menuName = "CaringFailures/Combat/HitSet")]
public class HitSet : ScriptableObject
{
    [Tooltip("この攻撃で使うHitDetectorIdをセットする")]
    [SerializeField] private HitDetectorId[] _detectors;
    public IReadOnlyList<HitDetectorId> Detectors => _detectors;
}
