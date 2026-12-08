using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 汚れの種別ごとの設定。
    /// 食べこぼし・排泄・埃など、見た目と汚れ量が違うものはこのアセットを分けて作る。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Dirt/DirtProfile", fileName = "NewDirtProfile")]
    public class DirtProfile : ScriptableObject
    {
        [Header("見た目")]
        [Tooltip("汚れの形状画像。RGBを色、Aを形状として使う。" +
                 "未設定の場合は仮テクスチャを自動生成する（本番では必ず設定すること）")]
        [SerializeField] private Texture2D[] _splatTextures = new Texture2D[0];

        [Tooltip("形状画像に乗算する色")]
        [SerializeField] private Color _tint = Color.white;

        [Header("デカールの大きさ")]
        [Tooltip("1つのシミの大きさ（メートル）の下限")]
        [SerializeField] private float _sizeMin = 0.35f;
        [Tooltip("1つのシミの大きさ（メートル）の上限")]
        [SerializeField] private float _sizeMax = 0.7f;
        [Tooltip("投影の奥行き。面から前後にこの半分ずつ投影される。" +
                 "小さすぎると床の凹凸で汚れが途切れ、大きすぎると隣の面にまで回り込む")]
        [SerializeField] private float _projectionDepth = 0.3f;

        [Header("マスク")]
        [Tooltip("汚れマスクの解像度。掃除の跡の細かさを決める。" +
                 "128 で 1枚あたり 64KB 程度。上げすぎるとシミの数だけメモリを食う")]
        [SerializeField] private int _maskResolution = 128;

        [Header("ゲーム内の値")]
        [Tooltip("このシミ1つが RoomEnvironment.RoomDirtLevel に与える汚れ量")]
        [SerializeField] private float _dirtValue = 5f;

        [Tooltip("残量がこの割合以下になったら落としきったものとして消滅させる")]
        [SerializeField] private float _cleanThreshold = 0.05f;

        [Header("世話対象が踏んだときの判定")]
        [Tooltip("踏んだとみなす円の半径を、シミの大きさ（四角いデカールの一辺）に対する割合で指定する。" +
                 "形状画像がデカールの枠に占める面積は 4 割ほどなので、同じ面積の円（半径 0.36）に近い値にしている。" +
                 "枠いっぱい（0.5）にすると、汚れて見えない角に立っても踏んだことになる")]
        [SerializeField, Range(0.05f, 0.5f)] private float _contactRadiusRatio = 0.35f;

        [Tooltip("残量がこの割合以下まで拭かれたシミは、踏んでも清潔度を下げない。" +
                 "ほとんど拭いたのに見た目だけ薄く残っているシミで減り続けるのを避ける")]
        [SerializeField, Range(0f, 1f)] private float _contactMinRemaining = 0.3f;

        public Color Tint => _tint;
        public float ProjectionDepth => _projectionDepth;
        public int MaskResolution => _maskResolution;
        public float DirtValue => _dirtValue;
        public float CleanThreshold => _cleanThreshold;
        public float ContactRadiusRatio => _contactRadiusRatio;
        public float ContactMinRemaining => _contactMinRemaining;

        /// <summary>形状画像をランダムに1枚選ぶ。未設定なら仮テクスチャを返す。</summary>
        public Texture2D PickSplat()
        {
            if (_splatTextures.Length == 0) return ProceduralDirtTextures.GetFallback(Random.Range(0, 4));

            var splat = _splatTextures[Random.Range(0, _splatTextures.Length)];
            return splat != null ? splat : ProceduralDirtTextures.GetFallback(0);
        }

        public float PickSize() => Random.Range(_sizeMin, _sizeMax);

        private void OnValidate()
        {
            _sizeMin = Mathf.Max(0.01f, _sizeMin);
            _sizeMax = Mathf.Max(_sizeMin, _sizeMax);
            _projectionDepth = Mathf.Max(0.01f, _projectionDepth);
            _maskResolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(_maskResolution), 32, 512);
            _cleanThreshold = Mathf.Clamp(_cleanThreshold, 0.001f, 0.5f);
        }
    }
}
