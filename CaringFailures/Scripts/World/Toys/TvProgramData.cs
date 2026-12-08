using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// テレビで流す1つの番組。映す絵（スプライトシート）と、それに対応する音をセットで持つ。
    ///
    /// 音を番組の側に持たせているのは、絵と音を必ず対応させるため。
    /// SoundCue は複数の素材を入れると毎回ランダムに選ぶので、番組の音には素材を1つだけ入れること。
    /// スプライトシートは「コマを左上から右へ、行が埋まったら下の行へ」並べた1枚の画像。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/TV/TvProgramData", fileName = "NewTvProgram")]
    public class TvProgramData : ScriptableObject
    {
        [Tooltip("コマを格子状に並べた画像。コマ0は左上で、右へ進み、行が埋まったら下の行へ続く")]
        [SerializeField] private Texture2D _sheet;

        [Tooltip("シートの横に並んでいるコマの数")]
        [SerializeField, Min(1)] private int _columns = 1;

        [Tooltip("シートの縦に並んでいるコマの数")]
        [SerializeField, Min(1)] private int _rows = 1;

        [Tooltip("実際に使うコマの数。シートの最後に空きのコマがあるとき、列×行より小さくする")]
        [SerializeField, Min(1)] private int _frameCount = 1;

        [Tooltip("1秒に進めるコマの数")]
        [SerializeField, Min(0.1f)] private float _framesPerSecond = 10f;

        [Tooltip("この番組に合わせて流す音（テレビの本体から鳴る）。素材は1つだけ入れる（複数だとランダムに選ばれて絵と合わなくなる）")]
        [SerializeField] private SoundCue _sound;

        public Texture2D Sheet => _sheet;
        public int Columns => _columns;
        public int Rows => _rows;
        public int FrameCount => _frameCount;
        public float FramesPerSecond => _framesPerSecond;
        public SoundCue Sound => _sound;

        /// <summary>1コマの縦横比（横÷縦）。画面に収める黒帯の計算に使う。シートが未設定なら 1。</summary>
        public float FrameAspect => _sheet == null ? 1f : (float)(_sheet.width / _columns) / (_sheet.height / _rows);

        private void OnValidate()
        {
            _frameCount = Mathf.Min(_frameCount, _columns * _rows);
        }
    }
}
