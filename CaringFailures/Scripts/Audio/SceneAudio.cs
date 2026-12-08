using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// このシーンで流す BGM と部屋の環境音を決める。シーンに1つ置く。
    /// 空欄にした方は止める（前のシーンの音を持ち込まない）。
    ///
    /// 世話部屋・自室は BGM を空欄にして環境音だけを入れ、タイトルは BGM だけを入れる。
    /// 重ねて鳴らす曲（Overlay：タイトルの Press Start 後の曲、ジャンプスケアの曲）は場面限りなので、ここで必ず止める。
    /// </summary>
    public class SceneAudio : MonoBehaviour
    {
        [Tooltip("このシーンの BGM（音楽）。空ならBGMを止める")]
        [SerializeField] private SoundCue _bgm;

        [Tooltip("このシーンの部屋全体の環境音。空なら環境音を止める")]
        [SerializeField] private SoundCue _ambience;

        // Awake で行う。Overlay を鳴らす側（タイトルの Press Start 後など）は Start 以降に鳴らすため、それを止めてしまわない
        private void Awake()
        {
            BgmPlayer.Stop(BgmLayer.Overlay);

            if (_bgm != null) BgmPlayer.Play(_bgm);
            else BgmPlayer.Stop();

            if (_ambience != null) AmbiencePlayer.Play(_ambience);
            else AmbiencePlayer.Stop();
        }
    }
}
