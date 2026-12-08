using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度の検証用ステージで、何をいくつ・どれだけ離して置くか。ボスごとに1つ作る。
    /// 位置と向きだけを乱数で決め、種類・数の範囲・すき間はここで固定する（何もかもをランダムにするとゲームにならないため）。
    /// </summary>
    [CreateAssetMenu(
        fileName = "PanicArenaSettings",
        menuName = "CreativeAI/Panic/検証用ステージの配置設定"
    )]
    public sealed class PanicArenaSettings : ScriptableObject
    {
        [Header("すき間")]
        [Tooltip("置いた物どうしの最小のすき間（m）。通る体の直径より広くする")]
        [SerializeField]
        [Min(0f)]
        private float _minGap = 3.5f;

        [Tooltip("壁・柵から最低これだけ離して置く（m）。壁際に通れない細い隙間を作らないため")]
        [SerializeField]
        [Min(0f)]
        private float _edgeGap = 3.5f;

        [Tooltip("プレイヤーとボスの出現位置から、この半径（m）には何も置かない")]
        [SerializeField]
        [Min(0f)]
        private float _keepClearRadius = 8f;

        [Tooltip(
            "行けない場所がないかを調べる時の、通る体の半径（m）。ボスとプレイヤーの大きいほう"
        )]
        [SerializeField]
        [Min(0.1f)]
        private float _bodyRadius = 1.25f;

        [Header("置く物（この順に置く。大きい物を先に）")]
        [SerializeField]
        private ArenaBlockShape _thinWalls = new ArenaBlockShape();

        [SerializeField]
        private ArenaBlockShape _pillars = new ArenaBlockShape();

        [Tooltip(
            "本棚や商品棚など、プレイヤーが隠れる高さの家具。隠れ場所が増えすぎないよう少なめにする"
        )]
        [SerializeField]
        private ArenaFurnitureGroup _tallFurniture = new ArenaFurnitureGroup();

        [SerializeField]
        private ArenaFurnitureGroup _lowFurniture = new ArenaFurnitureGroup();

        [Header("見た目")]
        [Tooltip("柱と薄い壁のマテリアル")]
        [SerializeField]
        private Material _blockMaterial;

        public float MinGap => _minGap;
        public float EdgeGap => _edgeGap;
        public float KeepClearRadius => _keepClearRadius;
        public float BodyRadius => _bodyRadius;
        public ArenaBlockShape ThinWalls => _thinWalls;
        public ArenaBlockShape Pillars => _pillars;
        public ArenaFurnitureGroup TallFurniture => _tallFurniture;
        public ArenaFurnitureGroup LowFurniture => _lowFurniture;
        public Material BlockMaterial => _blockMaterial;
    }
}
