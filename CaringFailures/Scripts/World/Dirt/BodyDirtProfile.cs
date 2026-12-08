using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の体に出る汚れの設定。
    ///
    /// 部屋の汚れ（DirtProfile）とは表示方法が根本的に違うため、別のアセットにしている。
    /// 部屋はデカール、体は URP Lit の Detail 入力へマスクを差し込む方式で、
    /// アニメーションしても汚れが滑らないようにしている。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Dirt/BodyDirtProfile", fileName = "NewBodyDirtProfile")]
    public class BodyDirtProfile : ScriptableObject
    {
        [Header("汚れの見た目（URP Lit の Detail 入力として使う）")]
        [Tooltip("体に重ねる汚れの模様。0.5より暗い色ほど汚れて見える（0.5で変化なし）。" +
                 "未設定なら仮テクスチャを自動生成する")]
        [SerializeField] private Texture2D _detailAlbedo;

        [Tooltip("汚れの凹凸。未設定なら凹凸なし")]
        [SerializeField] private Texture2D _detailNormal;

        [Tooltip("汚れ模様の繰り返し回数")]
        [SerializeField] private Vector2 _detailTiling = new Vector2(8f, 8f);

        [Tooltip("汚れの濃さ。1で等倍、大きいほど強く出る")]
        [SerializeField] private float _detailScale = 1f;

        [Header("汚れの出現")]
        [Tooltip("汚れ1つ1つの形状画像。Aチャンネルを形状として使う。未設定なら仮テクスチャを使う")]
        [SerializeField] private Texture2D[] _splatTextures = new Texture2D[0];

        [Tooltip("体の汚れマスクの解像度。体全体を1枚で持つため、部屋のシミより高めにする")]
        [SerializeField] private int _maskResolution = 512;

        [Tooltip("汚れ1つの大きさ（UV単位）の下限")]
        [SerializeField] private float _spotRadiusMin = 0.06f;
        [Tooltip("汚れ1つの大きさ（UV単位）の上限")]
        [SerializeField] private float _spotRadiusMax = 0.13f;

        [Tooltip("汚れが浮き出るまでの時間（秒）")]
        [SerializeField] private float _fadeInSeconds = 1.5f;

        [Tooltip("汚れが出現しうるUV範囲。空ならUV全体。" +
                 "顔など汚したくない場所がある場合に、汚してよい範囲だけを列挙する")]
        [SerializeField] private Rect[] _spotAreas = new Rect[0];

        [Header("洗浄")]
        [Tooltip("スポンジで一度に落とせる範囲の半径（UV単位）。" +
                 "体はUV配置が固定なので、道具側のメートル指定ではなくここで決める")]
        [SerializeField] private float _brushRadiusUv = 0.045f;

        [Tooltip("残量がこの割合以下になったら落としきったものとして扱う")]
        [SerializeField] private float _cleanThreshold = 0.08f;

        [Header("ゲーム内の値")]
        [Tooltip("体に同時に出せる汚れの数。清潔度0でこの数になる")]
        [SerializeField] private int _maxSpots = 8;

        [Tooltip("汚れを1つ落としきったときに回復する清潔度")]
        [SerializeField] private float _cleanlinessPerSpot = 60f;

        public Texture2D DetailNormal => _detailNormal;
        public Vector2 DetailTiling => _detailTiling;
        public float DetailScale => _detailScale;
        public int MaskResolution => _maskResolution;
        public float FadeInSeconds => _fadeInSeconds;
        public float BrushRadiusUv => _brushRadiusUv;
        public float CleanThreshold => _cleanThreshold;
        public int MaxSpots => _maxSpots;
        public float CleanlinessPerSpot => _cleanlinessPerSpot;

        /// <summary>汚れの模様。未設定なら仮テクスチャを返す。</summary>
        public Texture2D GetDetailAlbedo()
            => _detailAlbedo != null ? _detailAlbedo : ProceduralDirtTextures.GetFallbackGrime();

        /// <summary>形状画像をランダムに1枚選ぶ。未設定なら仮テクスチャを返す。</summary>
        public Texture2D PickSplat()
        {
            if (_splatTextures.Length == 0) return ProceduralDirtTextures.GetFallback(Random.Range(0, 4));

            var splat = _splatTextures[Random.Range(0, _splatTextures.Length)];
            return splat != null ? splat : ProceduralDirtTextures.GetFallback(0);
        }

        public float PickRadiusUv() => Random.Range(_spotRadiusMin, _spotRadiusMax);

        /// <summary>汚れを出す位置をランダムに選ぶ。</summary>
        public Vector2 PickSpotUv()
        {
            if (_spotAreas.Length == 0) return new Vector2(Random.value, Random.value);

            Rect area = _spotAreas[Random.Range(0, _spotAreas.Length)];
            return new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
        }

        private void OnValidate()
        {
            _maskResolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(_maskResolution), 64, 2048);
            _spotRadiusMin = Mathf.Clamp(_spotRadiusMin, 0.005f, 0.5f);
            _spotRadiusMax = Mathf.Clamp(_spotRadiusMax, _spotRadiusMin, 0.5f);
            _brushRadiusUv = Mathf.Clamp(_brushRadiusUv, 0.005f, 0.5f);
            _fadeInSeconds = Mathf.Max(0f, _fadeInSeconds);
            _maxSpots = Mathf.Max(1, _maxSpots);
            _cleanThreshold = Mathf.Clamp(_cleanThreshold, 0.001f, 0.5f);
        }
    }
}
