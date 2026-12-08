using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// プレイの終わり（ゲームオーバー・クリア）に暗転した画面の上へ出す画面の共通部分。
    /// 決まったゲームの状態になったら表示し、「タイトルへ」でタイトルへ戻る。
    /// 何を表示するかは派生クラスが決める。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class RunEndScreen : MonoBehaviour
    {
        [SerializeField] private Button _titleButton;
        [SerializeField] private float _fadeDuration = 0.5f;

        [Tooltip("この画面が出るときの音（クリアのジングル・ゲームオーバーの音）。音素材ができたら割り当てる")]
        [SerializeField] private SoundCue _showSe;

        private CanvasGroup _canvasGroup;
        private GameStateMachine _stateMachine;

        /// <summary>この画面を出すゲームの状態。</summary>
        protected abstract GameStateMachine.GameState TargetState { get; }

        /// <summary>表示の直前に呼ばれる。暗転や内容の書き込みを行う。</summary>
        protected abstract UniTask PrepareAsync(CancellationToken token);

        /// <summary>画面が出た後、ボタンを押せるようになる前に呼ばれる。中身を順に見せる演出に使う。</summary>
        protected virtual UniTask RevealAsync(CancellationToken token) => UniTask.CompletedTask;

        protected virtual void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            SetVisible(false);

            // 参照が外れていると、ここで例外になって画面の準備が止まり、プレイの終わりに何も出ず進行不能になる。
            // 外れていても画面は出し、原因が分かるようにする
            if (_titleButton == null)
            {
                Debug.LogError($"[{GetType().Name}] Title Button が未設定のため「タイトルへ」で戻れない。" +
                               "SystemOverlay プレハブの子の TitleButton を割り当てること。", this);
                return;
            }
            _titleButton.onClick.AddListener(OnTitlePressed);
        }

        private void Start()
        {
            _stateMachine = GameStateMachine.Instance;
            if (_stateMachine == null)
            {
                Debug.LogError($"[{GetType().Name}] GameStateMachine が無いため、プレイの終わりに画面を出せない。", this);
                return;
            }
            _stateMachine.OnStateChanged += HandleStateChanged;
        }

        private void OnEnable() => SceneFlow.OnBeforeSceneChange += Hide;

        private void OnDisable() => SceneFlow.OnBeforeSceneChange -= Hide;

        private void OnDestroy()
        {
            if (_stateMachine != null) _stateMachine.OnStateChanged -= HandleStateChanged;
        }

        private void HandleStateChanged(GameStateMachine.GameState state)
        {
            if (state == TargetState) ShowAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid ShowAsync(CancellationToken token)
        {
            await PrepareAsync(token);

            SoundEffectPlayer.Play(_showSe, this);

            // 一人称視点でロックされたカーソルのままだと、ボタンを押せない。
            // カーソルを直接解放するだけでは、フォーカスが戻った瞬間にプレイヤー側が再ロックしてしまうため、
            // 他の画面と同じく PlayerControlLock で止める（タイトルへ移るときに SceneFlow が状態を捨てる）
            PlayerControlLock.Acquire(this);

            SetVisible(true);
            _canvasGroup.interactable = false;
            _canvasGroup.alpha = 0f;
            await _canvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true).SetLink(gameObject)
                .ToUniTask(cancellationToken: token);
            await RevealAsync(token);
            _canvasGroup.interactable = true;

            if (_titleButton != null && UINavigationHelper.Instance != null)
                await UINavigationHelper.Instance.ForceSelectAsync(_titleButton.gameObject, token);
        }

        private void OnTitlePressed()
        {
            if (SceneFlow.Instance == null)
            {
                Debug.LogError($"[{GetType().Name}] SceneFlow が存在しないためタイトルへ戻れない。", this);
                return;
            }

            _canvasGroup.interactable = false;
            SceneFlow.Instance.LoadTitleSceneAsync().Forget();
        }

        private void Hide()
        {
            SetVisible(false);
            UINavigationHelper.Instance?.ClearSelection();
            UINavigationHelper.ResetAnims(this);
        }

        private void SetVisible(bool visible)
        {
            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;
        }
    }
}
