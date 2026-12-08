using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 画面まわりの設定（画面モード・解像度・VSync・フレームレート上限）の保持と反映。
    ///
    /// 音量と同じく好みの設定なので、セーブデータではなく PlayerPrefs に保存する。
    /// 一度も変えていない項目は保存されておらず、起動時に何も反映しない（プロジェクトの設定のまま動く）。
    /// ただしフレームレート上限だけは、保存が無くても既定の60を掛ける。
    /// </summary>
    public static class DisplaySettings
    {
        private const string WindowedKey = "Display.Windowed";
        private const string WidthKey = "Display.Width";
        private const string HeightKey = "Display.Height";
        private const string VSyncKey = "Display.VSync";
        private const string FrameRateCapKey = "Display.FrameRateCap";

        public static readonly string[] ScreenModeLabels = { "フルスクリーン", "ウィンドウ" };
        public static readonly string[] VSyncLabels = { "オフ", "オン" };

        /// <summary>
        /// 選べるフレームレート上限。アニメーションを60fpsで作っているため60を下限にし、
        /// 環境によって際限なく回ることがないよう「上限なし」は置かない。
        /// </summary>
        private static readonly int[] FrameRateCaps = { 60, 120, 144, 240 };
        public static readonly string[] FrameRateCapLabels = { "60", "120", "144", "240" };

        /// <summary>一度も変えていないとき・保存値が選択肢に無いとき（以前の「上限なし」等）に使う上限。</summary>
        private const int DefaultFrameRateCap = 60;

        private static List<Vector2Int> _resolutions;
        private static string[] _resolutionLabels;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _resolutions = null;
            _resolutionLabels = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplySavedOnStartup()
        {
            if (PlayerPrefs.HasKey(WindowedKey)) ApplyScreen(PlayerPrefs.GetInt(WindowedKey) == 1, SavedOrCurrentResolution());
            if (PlayerPrefs.HasKey(VSyncKey)) QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey);
            // 上限は保存が無くても必ず掛ける（掛けないと Unity の既定で上限なしになる）
            Application.targetFrameRate = SavedFrameRateCap();
        }

        // ---- 画面モード（0=フルスクリーン, 1=ウィンドウ） ----

        public static int ScreenModeIndex => IsWindowed ? 1 : 0;

        public static void SetScreenMode(int index)
        {
            PlayerPrefs.SetInt(WindowedKey, index);
            ApplyScreen(index == 1, SavedOrCurrentResolution());
        }

        // ---- 解像度 ----

        public static string[] ResolutionLabels
        {
            get
            {
                EnsureResolutions();
                return _resolutionLabels;
            }
        }

        public static int ResolutionIndex
        {
            get
            {
                EnsureResolutions();
                return NearestResolutionIndex(SavedOrCurrentResolution());
            }
        }

        public static void SetResolution(int index)
        {
            EnsureResolutions();
            var resolution = _resolutions[Mathf.Clamp(index, 0, _resolutions.Count - 1)];
            PlayerPrefs.SetInt(WidthKey, resolution.x);
            PlayerPrefs.SetInt(HeightKey, resolution.y);
            // 画面モードは変えない（まだ一度も選んでいなければ、今の状態のまま）
            ApplyScreen(IsWindowed, resolution);
        }

        // ---- VSync（0=オフ, 1=オン） ----

        public static int VSyncIndex => QualitySettings.vSyncCount > 0 ? 1 : 0;

        public static void SetVSync(int index)
        {
            PlayerPrefs.SetInt(VSyncKey, index);
            QualitySettings.vSyncCount = index;
        }

        // ---- フレームレート上限 ----

        /// <summary>VSync がオンの間は Unity がこの上限を無視する（Application.targetFrameRate の仕様）。</summary>
        public static int FrameRateCapIndex => System.Array.IndexOf(FrameRateCaps, SavedFrameRateCap());

        public static void SetFrameRateCap(int index)
        {
            int cap = FrameRateCaps[Mathf.Clamp(index, 0, FrameRateCaps.Length - 1)];
            PlayerPrefs.SetInt(FrameRateCapKey, cap);
            Application.targetFrameRate = cap;
        }

        /// <summary>変えた設定をファイルへ書き出す。スライダーを動かすたびに書き出すと重いため、設定画面を閉じるときに呼ぶ。</summary>
        public static void Save() => PlayerPrefs.Save();

        private static bool IsWindowed => Screen.fullScreenMode == FullScreenMode.Windowed;

        /// <summary>保存されている上限。保存が無い・選択肢に無い値なら既定の60。</summary>
        private static int SavedFrameRateCap()
        {
            int saved = PlayerPrefs.GetInt(FrameRateCapKey, DefaultFrameRateCap);
            return System.Array.IndexOf(FrameRateCaps, saved) >= 0 ? saved : DefaultFrameRateCap;
        }

        /// <summary>
        /// 画面モードと解像度を一緒に反映する。フルスクリーンはボーダーレス（FullScreenWindow）にする。
        /// 排他フルスクリーンはモニターの表示モードごと切り替えるため、起動時や設定変更時に画面が消えたり点いたりして、
        /// タイトルの演出の序盤が映らなかった。ボーダーレスでは解像度を下げると、その解像度で描いた絵を画面いっぱいに引き伸ばす。
        /// 今と同じ画面モード・解像度なら何もしない（起動時の反映で、演出中に余計な切り替えを起こさないため）。
        /// </summary>
        private static void ApplyScreen(bool windowed, Vector2Int resolution)
        {
            var mode = windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            if (Screen.fullScreenMode == mode && Screen.width == resolution.x && Screen.height == resolution.y) return;
            Screen.SetResolution(resolution.x, resolution.y, mode);
        }

        private static Vector2Int SavedOrCurrentResolution()
        {
            if (PlayerPrefs.HasKey(WidthKey) && PlayerPrefs.HasKey(HeightKey))
                return new Vector2Int(PlayerPrefs.GetInt(WidthKey), PlayerPrefs.GetInt(HeightKey));
            return new Vector2Int(Screen.width, Screen.height);
        }

        /// <summary>モニターが対応する解像度を、リフレッシュレート違いをまとめて小さい順に並べる。</summary>
        private static void EnsureResolutions()
        {
            if (_resolutions != null) return;

            var set = new SortedSet<(int width, int height)>();
            foreach (var resolution in Screen.resolutions) set.Add((resolution.width, resolution.height));

            _resolutions = new List<Vector2Int>();
            foreach (var (width, height) in set) _resolutions.Add(new Vector2Int(width, height));

            // 対応する解像度を取れない環境でも、今の解像度は選べるようにする
            if (_resolutions.Count == 0) _resolutions.Add(new Vector2Int(Screen.width, Screen.height));

            _resolutionLabels = new string[_resolutions.Count];
            for (int i = 0; i < _resolutions.Count; i++) _resolutionLabels[i] = $"{_resolutions[i].x} x {_resolutions[i].y}";
        }

        private static int NearestResolutionIndex(Vector2Int target)
        {
            int best = 0;
            long bestDistance = long.MaxValue;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                long dx = _resolutions[i].x - target.x;
                long dy = _resolutions[i].y - target.y;
                long distance = dx * dx + dy * dy;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }
            return best;
        }
    }
}
