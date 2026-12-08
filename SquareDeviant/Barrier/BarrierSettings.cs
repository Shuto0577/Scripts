using UnityEngine;

public enum ShapeType { Circle, Square }
public enum MovementType { None, Wrapping, Orbiting }

[System.Serializable]
public struct BarrierSettings
{
    [Header("形状設定 (通常の点グリッド・円形用)")]
    public ShapeType shape;
    [Tooltip("1列(1層)あたりのバリアの個数")]
    public int count;
    public float radius;
    [Tooltip("行数(層数)")]
    public int layers;
    public float layerSpacing;
    [Range(0, 360)] public float arcAngle;
    public bool faceEnemy;
    public bool fitToScreen;

    [Tooltip("ONにすると、生成されたバリアが敵の子オブジェクトになり移動に追従します")]
    public bool followEnemy;

    [Header("拡張設定 (格子状の交差グリッド用)")]
    [Tooltip("ONにすると、縦線と横線を組み合わせた格子状（クロス）に配置します")]
    public bool isCrossGrid;
    [Tooltip("画面を縦に分割する線の数（左右に並ぶ列数）")]
    public int verticalLineCount;
    [Tooltip("画面を横に分割する線の数（上下に並ぶ行数）")]
    public int horizontalLineCount;

    [Header("移動設定")]
    public MovementType movement;
    public float speed;
    public bool alternate;
    public bool moveLeftFirst;
    [Tooltip("ONにすると、横方向の動きが縦方向に、縦方向の動きが横方向に変わります")]
    public bool moveVertically;
}