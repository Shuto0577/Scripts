using UnityEngine;

/// <summary>
/// 当たり判定の名前だけを識別するScriptableObject。
/// このSOをHitDetector側に持たせると、どの部分の攻撃判定かを判定できる。
/// </summary>
[CreateAssetMenu(menuName = "CaringFailures/Combat/HitDetectorId")]
public class HitDetectorId : ScriptableObject{ }
