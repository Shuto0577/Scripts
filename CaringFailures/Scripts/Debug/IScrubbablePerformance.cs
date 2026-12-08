using System.Collections.Generic;

namespace CaringFailures
{
    /// <summary>
    /// 経過時間で駆動する短い演出を、デバッグパネルの確認小窓から止める・巻き戻す・コマ送りするための操作口。
    /// 演出側は、止めている間も毎フレーム今の時刻の絵を作り直すこと（Inspector の変更がその場で見えるように）。
    /// </summary>
    public interface IScrubbablePerformance
    {
        /// <summary>演出の経過時間（秒）</summary>
        float Time { get; }

        /// <summary>演出の長さ（秒）</summary>
        float Length { get; }

        bool IsPaused { get; set; }

        /// <summary>再生速度（1＝等速）</summary>
        float PlaybackSpeed { get; set; }

        /// <summary>確認中、最後まで再生したら最初からくり返すか</summary>
        bool PreviewLoop { get; set; }

        /// <summary>今の時刻がどの段階か（確認小窓に出す）</summary>
        string PhaseName { get; }

        /// <summary>確認小窓から飛べる区切りの時刻</summary>
        IReadOnlyList<(string Label, float Time)> Markers { get; }

        /// <summary>指定した時刻へ移動する。</summary>
        void Seek(float time);
    }
}
