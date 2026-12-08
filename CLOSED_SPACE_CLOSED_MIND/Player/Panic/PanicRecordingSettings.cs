using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度の検証で、戦闘中の画面を連番の画像として残す設定（<see cref="PanicFrameRecorder"/> が使う）。
    /// 振り返りで場面の前後を短い動画として見せ、集めた後に1本の動画にまとめるために使う。
    /// 他の人の PC で動きが重くならないよう、小さく・少ないコマで撮り、重い状態が続いたら自動でコマを落とす。
    /// </summary>
    [Serializable]
    public sealed class PanicRecordingSettings
    {
        [Tooltip("戦闘中の画面を録画するか")]
        [SerializeField]
        private bool _enabled = true;

        [Tooltip("1秒あたりのコマ数")]
        [SerializeField]
        [Min(1f)]
        private float _framesPerSecond = 10f;

        [Tooltip("保存する画像の大きさ（16:9）。大きいほど書き出しが重くなる")]
        [SerializeField]
        private Vector2Int _size = new Vector2Int(640, 360);

        [Tooltip("JPEG の画質（1〜100）")]
        [SerializeField]
        [Range(1, 100)]
        private int _jpegQuality = 70;

        [Tooltip(
            "1フレームがこの時間（ミリ秒）より長いと「重い」とみなす。22ms は約45fps。\n"
                + "重い状態が続くと、録画のコマを半分 → 停止の順に落とす（ゲームの動きを優先するため）"
        )]
        [SerializeField]
        [Min(1f)]
        private float _slowFrameMilliseconds = 22f;

        [Tooltip("重い状態がこの秒数ぶん溜まったら、1段落とす")]
        [SerializeField]
        [Min(0.1f)]
        private float _slowSecondsBeforeStepDown = 3f;

        [Tooltip(
            "書き出し待ちのコマがこれ以上あれば、新しいコマは撮らない（メモリを溜めないため）"
        )]
        [SerializeField]
        [Min(1)]
        private int _maxPendingFrames = 20;

        public bool Enabled => _enabled;
        public float FramesPerSecond => _framesPerSecond;
        public Vector2Int Size => _size;
        public int JpegQuality => _jpegQuality;
        public float SlowFrameSeconds => _slowFrameMilliseconds / 1000f;
        public float SlowSecondsBeforeStepDown => _slowSecondsBeforeStepDown;
        public int MaxPendingFrames => _maxPendingFrames;
    }
}
