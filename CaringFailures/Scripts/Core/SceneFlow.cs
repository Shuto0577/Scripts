using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CaringFailures
{
    /// <summary>
    /// タイトル・世話シーン・自室シーンの行き来を担当する。シーンをまたいで存在する。
    ///
    /// シーン名はビルド設定に登録されている必要がある（未登録だとロードに失敗する）。
    /// 二重ロードを防ぐため、読み込み中は新しい要求を受け付けない。
    ///
    /// 世話シーン・自室シーンに入った直後がセーブポイント。
    /// 「その日の開始前」「自室に入った時点」へ戻れるよう、ここで書き出す。
    /// </summary>
    public class SceneFlow : MonoBehaviour
    {
        public static SceneFlow Instance { get; private set; }

        /// <summary>
        /// シーンを離れる直前（暗転し終えた後、読み込みの前）。
        /// シーンごとに作り直されるもの（プレイヤーの体力など）を RunProgress へ預ける機会として使う。
        /// </summary>
        public static event Action OnBeforeSceneChange;

        [Tooltip("タイトルのシーン名。ビルド設定に登録しておくこと")]
        [SerializeField] private string _titleSceneName = "TitleMenu";

        [Tooltip("世話フェーズのシーン名。タイトルから始めていない（検証用に直接再生した）場合だけ使う。" +
                 "タイトルから始めた場合は、選んだ化け物の SpeciesData に設定したシーンへ移る")]
        [SerializeField] private string _caringSceneName = "CareRoom";

        [Tooltip("1日終了後の自室（ショップ・シフト決定）シーン名。ビルド設定に登録しておくこと")]
        [SerializeField] private string _myRoomSceneName = "MyRoom";

        public bool IsLoading { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => OnBeforeSceneChange = null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public UniTask LoadTitleSceneAsync() => LoadAsync(_titleSceneName, () =>
        {
            GameStateMachine.Instance?.ReturnToMainMenu();
            RunProgress.Instance?.Clear();
        });

        public UniTask LoadCaringSceneAsync()
        {
            var progress = RunProgress.Instance;
            string sceneName = progress != null && progress.HasActiveRun ? progress.CareSceneName : _caringSceneName;
            return LoadAsync(sceneName, () => SaveCoordinator.Save(SavePointKind.CareRoomStart));
        }

        public UniTask LoadMyRoomSceneAsync() => LoadAsync(_myRoomSceneName, () =>
        {
            // 自室は買い物とシフト決定の場。日給の集計（DaySummary）のままだとポーズを開けない
            GameStateMachine.Instance?.OpenShop();
            SaveCoordinator.Save(SavePointKind.MyRoomStart);
        });

        /// <summary>「続きから」で、セーブした場面のシーンへ移る。</summary>
        public UniTask ResumeFromSavePointAsync(SavePointKind savePoint)
        {
            switch (savePoint)
            {
                case SavePointKind.CareRoomStart:
                    // 世話シーンは「ステージ準備」から始まる（照明スイッチを押すまで世話は始まらない）
                    GameStateMachine.Instance?.StartGame();
                    return LoadCaringSceneAsync();
                case SavePointKind.MyRoomStart:
                    return LoadMyRoomSceneAsync();
                default:
                    Debug.LogError($"[SceneFlow] 未対応のセーブポイント {savePoint} のため再開できない。", this);
                    return UniTask.CompletedTask;
            }
        }

        private async UniTask LoadAsync(string sceneName, Action onLoaded)
        {
            if (IsLoading) return;

            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogError("[SceneFlow] シーン名が未設定のため移動できない。", this);
                return;
            }

            // ビルド設定に無いシーンは LoadSceneAsync が null を返し、await した時点で落ちるだけで
            // 原因が分からない。ここで理由まで出して止める。
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[SceneFlow] シーン「{sceneName}」がビルド設定に登録されていないため移動できない。" +
                               "File > Build Profiles のシーン一覧へ追加すること。", this);
                return;
            }

            IsLoading = true;
            var token = this.GetCancellationTokenOnDestroy();

            var fader = ScreenFader.Instance;
            if (fader != null) await fader.FadeOutAsync(token);

            OnBeforeSceneChange?.Invoke();

            // ポーズ・死亡・リザルトで止めた時間と音は、次のシーンへ持ち込まない
            GamePause.ClearForSceneChange();
            PlayerControlLock.ClearForSceneChange();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameStateMachine.ResetForSceneChange();

            // 一人称視点のためカーソルを奪ったまま移動すると、移動先でUIを操作できないことがある。
            // 次のシーン側で改めて設定されるよう、ここでは既定（ロック）へ戻す。
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            Debug.Log($"[SceneFlow] シーン「{sceneName}」へ移動する。");
            await SceneManager.LoadSceneAsync(sceneName);

            onLoaded?.Invoke();

            if (fader != null) await fader.FadeInAsync(token);

            IsLoading = false;
        }
    }
}
