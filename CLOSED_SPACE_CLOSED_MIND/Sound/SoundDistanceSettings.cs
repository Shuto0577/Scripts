using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 立体音の距離（SoundCue の「最大音量で聞こえる距離」「それ以上小さくならない距離」）に、全体で掛ける倍率。
    /// SoundCue の距離は人の大きさを基準（1 = 人の大きさの世界での 1m）に書いておき、鳴らす時にこの倍率を掛ける。
    /// キャラクターや物の大きさを世界ごと拡大した時に、SoundCue を1つずつ直さずに、ここを変えるだけで聞こえ方の距離が合うようにするため。
    ///
    /// 鳴らす側はシーンをまたいで使う static なため、Resources から1つだけ読み込んで参照する。
    /// ファイルはどこかの Resources フォルダ直下に SoundDistanceSettings という名前で置く。無い時は倍率 1 で鳴らし、初回にエラーで知らせる。
    /// </summary>
    [CreateAssetMenu(
        menuName = "SoundKit/SoundDistanceSettings（Resources 直下に置く）",
        fileName = ResourcePath
    )]
    public sealed class SoundDistanceSettings : ScriptableObject
    {
        private const string ResourcePath = "SoundDistanceSettings";

        [Tooltip(
            "世界の大きさの倍率。キャラクターや物を人の大きさの何倍で作っているか（このゲームは 2.5 倍）。立体音の距離にこの倍率を掛ける"
        )]
        [SerializeField]
        [Min(0.01f)]
        private float _worldScale = 2.5f;

        private static SoundDistanceSettings _instance;
        private static bool _loadAttempted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _loadAttempted = false;
        }

        /// <summary>立体音の距離に掛ける倍率。設定が無ければ 1。</summary>
        public static float WorldScale
        {
            get
            {
                if (!_loadAttempted)
                {
                    _loadAttempted = true;
                    _instance = Resources.Load<SoundDistanceSettings>(ResourcePath);
                    if (_instance == null)
                        Debug.LogError(
                            $"[音] Resources/{ResourcePath}.asset が見つからない。立体音の距離は倍率 1（人の大きさ基準のまま）で鳴らす。"
                        );
                }
                return _instance != null ? _instance._worldScale : 1f;
            }
        }
    }
}
