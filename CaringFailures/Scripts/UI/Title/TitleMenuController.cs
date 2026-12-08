using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// タイトル画面のメニューの状態と遷移を一元管理する。
    /// メインメニュー（ゲーム開始・設定・終了）→ ゲーム開始でカメラが化け物のファイルへ移り、世話する化け物を選ぶ。
    /// 選んだ化け物のセーブがあれば「続きから／はじめから」を選ばせる（セーブは化け物ごとに1つ）。
    /// はじめからのときは、1日目にチュートリアルを行うかも聞く。
    ///
    /// タイトル文字と説明文はメインメニューが出ているときだけ表示し、出し入れはフェードで行う。
    /// メニューのボタンは左寄せの縦並びなので、横にずらしながら出し入れする。
    /// カメラはメニューで決定したとき（化け物選択・設定）だけ動かす。
    /// 遷移の演出中は状態を Busy にして、操作を一切受け付けない（連打による二重遷移を防ぐ）。
    /// </summary>
    public class TitleMenuController : MonoBehaviour
    {
        private enum MenuState { Hidden, Main, MonsterSelect, Settings, Busy }

        [Header("タイトル文字・説明文")]
        [SerializeField] private CanvasGroup _logoGroup;
        [Tooltip("画面下の説明文。メニューと一緒に横へずらさず、その場でフェードさせる")]
        [SerializeField] private CanvasGroup _descriptionGroup;

        [Header("メインメニュー")]
        [SerializeField] private CanvasGroup _mainMenuGroup;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _exitButton;

        [Header("カメラ")]
        [SerializeField] private TitleCameraRig _cameraRig;
        [Tooltip("設定を選んだときにカメラを寄せる場所（PC）")]
        [SerializeField] private Transform _settingsFocusPoint;

        [Header("化け物選択")]
        [SerializeField] private MonsterSelectController _monsterSelect;

        [Header("入力")]
        [Tooltip("1つ前の画面へ戻るキー。UI/Cancel を割り当てる")]
        [SerializeField] private InputActionReference _cancelAction;

        [Header("確認メッセージ")]
        [SerializeField, TextArea] private string _saveChoiceMessage = "この化け物のセーブデータがあります。";
        [SerializeField] private string _continueLabel = "続きから";
        [SerializeField] private string _newGameLabel = "はじめから";
        [SerializeField, TextArea] private string _overwriteConfirmMessage = "はじめからにすると、この化け物のセーブデータは消えます。\nよろしいですか？";
        [SerializeField, TextArea] private string _exitConfirmMessage = "ゲームを終了しますか？";
        [SerializeField, TextArea] private string _tutorialConfirmMessage = "1日目にチュートリアルを行いますか？";
        [Tooltip("1つ目（左）のボタン。開いた直後は2つ目（行う）が選ばれている")]
        [SerializeField] private string _skipTutorialLabel = "行わない";
        [SerializeField] private string _doTutorialLabel = "行う";

        [Header("アニメーション")]
        [SerializeField] private float _fadeDuration = 0.4f;
        [Tooltip("メニューが出入りするときに横へずれる量")]
        [SerializeField] private float _slideDistance = 300f;
        [SerializeField] private float _slideDuration = 0.4f;
        [SerializeField] private Ease _slideEase = Ease.OutCubic;

        private MenuState _state = MenuState.Hidden;
        private float _mainMenuBaseX;
        private CancellationToken _token;

        private void Awake()
        {
            _token = this.GetCancellationTokenOnDestroy();
            _mainMenuBaseX = ((RectTransform)_mainMenuGroup.transform).anchoredPosition.x;

            SetGroupVisible(_logoGroup, false);
            SetGroupVisible(_descriptionGroup, false);
            SetGroupVisible(_mainMenuGroup, false);

            _startButton.onClick.AddListener(() => RunIn(MenuState.Main, StartGameAsync));
            _settingsButton.onClick.AddListener(() => RunIn(MenuState.Main, OpenSettingsAsync));
            _exitButton.onClick.AddListener(() => RunIn(MenuState.Main, ConfirmExitAsync));
        }

        private void Start()
        {
            // 一人称のシーンから戻ってくるとカーソルがロックされたままなので、タイトルでは必ず解放する
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnEnable()
        {
            if (_cancelAction == null) return;
            _cancelAction.action.Enable();
            _cancelAction.action.performed += OnCancelPerformed;
        }

        private void OnDisable()
        {
            if (_cancelAction == null) return;
            _cancelAction.action.performed -= OnCancelPerformed;
        }

        /// <summary>起動時の演出から呼ぶ。タイトル文字だけを出す。</summary>
        public void ShowLogo() => SetGroupVisible(_logoGroup, true);

        public UniTask FadeLogo(CancellationToken token) => FadeAsync(_logoGroup, false, token);

        /// <summary>起動時の演出の後（またはゲームから戻ったとき）に呼び、メインメニューを操作できるようにする。</summary>
        public async UniTask OpenMainMenuAsync(CancellationToken token)
        {
            _state = MenuState.Busy;
            await ShowMainMenuAsync(_startButton);
        }

        private void OnCancelPerformed(InputAction.CallbackContext context)
        {
            if (ConfirmPopup.Instance != null && ConfirmPopup.Instance.IsOpen) return;
            if (_state != MenuState.Settings) return;
            UISounds.PlayBack(this);
            RunIn(MenuState.Settings, CloseSettingsAsync);
        }

        /// <summary>指定の状態のときだけ処理を始める。始めたら終わるまで Busy にする。</summary>
        private void RunIn(MenuState requiredState, System.Func<UniTask> action)
        {
            if (_state != requiredState) return;
            _state = MenuState.Busy;
            action().Forget();
        }

        // ── ゲーム開始（化け物選択）──

        private async UniTask StartGameAsync()
        {
            await HideMainMenuAsync();

            bool keepLastSelection = false;
            while (true)
            {
                _state = MenuState.MonsterSelect;
                var species = await _monsterSelect.RunAsync(keepLastSelection, _token);
                _state = MenuState.Busy;
                keepLastSelection = true;

                if (species == null)
                {
                    await _cameraRig.ReturnHomeAsync(_token);
                    await ShowMainMenuAsync(_startButton);
                    return;
                }

                if (await TryLaunchAsync(species)) return;
                // 続きから／はじめからの選択をやめた場合は、同じ化け物を選んでいる状態から選び直す
            }
        }

        /// <summary>
        /// 選んだ化け物でゲームを始める。セーブがあれば続きからかはじめからかを選ばせる。
        /// 選択をやめた場合は false を返し、化け物の選択へ戻る。
        /// </summary>
        private async UniTask<bool> TryLaunchAsync(CaringTargetSpeciesData species)
        {
            if (SaveCoordinator.HasSave(species))
            {
                var choice = await ConfirmPopup.Instance.ShowChoiceAsync(_saveChoiceMessage, _continueLabel, _newGameLabel, _token);
                if (choice == ConfirmPopup.Result.Cancelled) return false;

                if (choice == ConfirmPopup.Result.First)
                {
                    if (SaveCoordinator.TryRestore(species, out var savePoint))
                    {
                        TutorialSession.SetRequested(false);
                        UINavigationHelper.Instance?.ClearSelection();
                        await SceneFlow.Instance.ResumeFromSavePointAsync(savePoint);
                        return true;
                    }
                    // 読めないセーブは続きから始められないので、はじめからの確認へ進む
                }

                if (!await ConfirmPopup.Instance.ShowAsync(_overwriteConfirmMessage, _token)) return false;
            }

            // 2つ目（行う）が最初に選ばれているので、初めての人が決定を連打してもチュートリアルを受けられる
            var tutorialChoice = await ConfirmPopup.Instance.ShowChoiceAsync(_tutorialConfirmMessage, _skipTutorialLabel, _doTutorialLabel, _token);
            if (tutorialChoice == ConfirmPopup.Result.Cancelled) return false;
            TutorialSession.SetRequested(tutorialChoice == ConfirmPopup.Result.Second);

            UINavigationHelper.Instance?.ClearSelection();
            SaveCoordinator.StartNewRun(species);
            GameStateMachine.Instance.StartGame();
            await SceneFlow.Instance.LoadCaringSceneAsync();
            return true;
        }

        // ── 設定 ──

        private async UniTask OpenSettingsAsync()
        {
            await HideMainMenuAsync();
            await _cameraRig.MoveToAsync(_settingsFocusPoint, _token);

            // 設定画面が無い場合は、PCを映した状態で戻る入力だけを受け付ける（OnCancelPerformed）
            if (SettingsPanel.Instance == null)
            {
                Debug.LogError("[タイトル] 設定画面（SettingsPanel）が共通オーバーレイに無いため開けない。" +
                               "共通オーバーレイのプレハブ（Prefabs/UI/SystemOverlay）に SettingsPanel があるか確認すること。", this);
                _state = MenuState.Settings;
                return;
            }

            // 開いている間は Busy のままにして、設定画面を閉じた Esc をここで二重に受けないようにする
            await SettingsPanel.Instance.ShowAsync(_token);
            await CloseSettingsAsync();
        }

        private async UniTask CloseSettingsAsync()
        {
            await _cameraRig.ReturnHomeAsync(_token);
            await ShowMainMenuAsync(_settingsButton);
        }

        // ── 終了 ──

        private async UniTask ConfirmExitAsync()
        {
            bool confirmed = await ConfirmPopup.Instance.ShowAsync(_exitConfirmMessage, _token);
            if (confirmed)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return;
            }

            await SelectAsync(_exitButton, _token);
            _state = MenuState.Main;
        }

        // ── 共通 ──

        private async UniTask HideMainMenuAsync()
        {
            UINavigationHelper.Instance?.ClearSelection();
            UINavigationHelper.ResetAnims(_mainMenuGroup);
            await UniTask.WhenAll(
                FadeAsync(_descriptionGroup, false, _token),
                SlideAsync(_mainMenuGroup, _mainMenuBaseX, false, _token));
        }

        private async UniTask ShowMainMenuAsync(Button selectTarget)
        {
            await UniTask.WhenAll(
                FadeAsync(_descriptionGroup, true, _token),
                SlideAsync(_mainMenuGroup, _mainMenuBaseX, true, _token));
            await SelectAsync(selectTarget, _token);
            _state = MenuState.Main;
        }

        /// <summary>
        /// 左寄せの縦メニューを横にずらしながら出し入れする。出すときは左から、しまうときは左へ抜ける。
        /// </summary>
        private async UniTask SlideAsync(CanvasGroup group, float baseX, bool show, CancellationToken token)
        {
            var rect = (RectTransform)group.transform;
            group.interactable = false;
            group.blocksRaycasts = show;

            if (show) rect.anchoredPosition = new Vector2(baseX - _slideDistance, rect.anchoredPosition.y);

            float targetX = show ? baseX : baseX - _slideDistance;
            await DOTween.Sequence()
                .Join(rect.DOAnchorPosX(targetX, _slideDuration).SetEase(_slideEase))
                .Join(group.DOFade(show ? 1f : 0f, _slideDuration))
                .SetUpdate(true)
                .SetLink(group.gameObject)
                .ToUniTask(cancellationToken: token);

            group.interactable = show;
        }

        private async UniTask FadeAsync(CanvasGroup group, bool show, CancellationToken token)
        {
            await group.DOFade(show ? 1f : 0f, _fadeDuration)
                .SetUpdate(true)
                .SetLink(group.gameObject)
                .ToUniTask(cancellationToken: token);
        }

        private static async UniTask SelectAsync(Button button, CancellationToken token)
        {
            if (UINavigationHelper.Instance != null)
                await UINavigationHelper.Instance.ForceSelectAsync(button.gameObject, token);
        }

        private static void SetGroupVisible(CanvasGroup group, bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}
