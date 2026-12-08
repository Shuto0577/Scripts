using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話シーンで「今なにをすればいいか」を段階ごとに知らせる。
    ///   勤務準備 … 照明スイッチを押して勤務を始める（スイッチに矢印）
    ///   勤務中   … 不満度を溜めないように世話をする
    ///   勤務終了 … 出口から退勤する（出口の扉に矢印）
    /// 見せ方（中央に出して左下へ寄せる・矢印）は ObjectiveGuideView・ObjectiveMarker が担当する。
    /// 矢印で指す物（照明スイッチ・出口の扉）はシーンから自動で探す（1つずつ登録させない）。
    /// 同じオブジェクトに CaringTutorialGuide があり1日目のチュートリアル中なら、準備の案内の前に操作の案内を済ませる。
    /// </summary>
    public class CaringObjectiveGuide : MonoBehaviour
    {
        [Serializable]
        private class GuideMessage
        {
            [Tooltip("大きく出す見出し")]
            public string Title;
            [Tooltip("すること。左下へ寄せた後も、この段階の間ずっと出す")]
            [TextArea] public string Objective;
            [Tooltip("この案内を出すときの音。音素材ができたら割り当てる")]
            public SoundCue Se;
        }

        [SerializeField] private StageSession _stageSession;
        [SerializeField] private ObjectiveGuideView _view;
        [SerializeField] private ObjectiveMarker _marker;

        [Header("文言と音")]
        [SerializeField] private GuideMessage _prepMessage = new GuideMessage
        {
            Title = "勤務準備",
            Objective = "照明スイッチを押して勤務を開始する",
        };
        [SerializeField] private GuideMessage _caringMessage = new GuideMessage
        {
            Title = "勤務開始",
            Objective = "不満度を溜めないように世話をする",
        };
        [SerializeField] private GuideMessage _exitMessage = new GuideMessage
        {
            Title = "勤務時間終了",
            Objective = "出口から退勤する",
        };

        [Tooltip("シーンが明るくなってから、最初の案内を出すまでの時間（秒）")]
        [SerializeField] private float _firstShowDelay = 1f;

        private GameStateMachine _stateMachine;
        private Transform _lightSwitch;
        private Transform _exitDoor;

        private void Awake()
        {
            if (_stageSession == null)
                Debug.LogError("[CaringObjectiveGuide] StageSession が未設定のため、勤務の開始・終了を知らせられない。", this);

            var lightSwitch = FindAnyObjectByType<LightSwitch>();
            var exitDoor = FindAnyObjectByType<ExitDoor>();
            if (lightSwitch == null) Debug.LogError("[CaringObjectiveGuide] 照明スイッチ（LightSwitch）がシーンに無いため、矢印で指せない。", this);
            if (exitDoor == null) Debug.LogError("[CaringObjectiveGuide] 出口の扉（ExitDoor）がシーンに無いため、矢印で指せない。", this);
            _lightSwitch = lightSwitch != null ? lightSwitch.transform : null;
            _exitDoor = exitDoor != null ? exitDoor.transform : null;
        }

        private void OnEnable()
        {
            if (_stageSession == null) return;
            _stageSession.OnCaringStarted += HandleCaringStarted;
            _stageSession.OnExitReady += HandleExitReady;
        }

        private void OnDisable()
        {
            if (_stageSession == null) return;
            _stageSession.OnCaringStarted -= HandleCaringStarted;
            _stageSession.OnExitReady -= HandleExitReady;
        }

        private void Start()
        {
            _stateMachine = GameStateMachine.Instance;
            if (_stateMachine != null) _stateMachine.OnStateChanged += HandleStateChanged;

            // 世話シーンは照明を点けるまでの準備から始まる。検証用に世話中から始めた場合は準備の案内を出さない
            if (_stageSession == null || _stageSession.IsCaringActive) return;

            // 1日目のチュートリアルでは、操作の案内を先に済ませてから照明スイッチの案内を出す
            var tutorial = GetComponent<CaringTutorialGuide>();
            if (tutorial != null && tutorial.IsActive) ShowPrepAfterTutorialAsync(tutorial, this.GetCancellationTokenOnDestroy()).Forget();
            else Show(_prepMessage, _lightSwitch, _firstShowDelay);
        }

        private async UniTaskVoid ShowPrepAfterTutorialAsync(CaringTutorialGuide tutorial, CancellationToken token)
        {
            await tutorial.RunPrepStepsAsync(_view, _marker, _firstShowDelay, token);
            // 途中で照明を点けた場合は、勤務開始の案内がもう出ている
            if (!_stageSession.IsCaringActive) Show(_prepMessage, _lightSwitch, 0f);
        }

        private void OnDestroy()
        {
            if (_stateMachine != null) _stateMachine.OnStateChanged -= HandleStateChanged;
        }

        private void HandleCaringStarted() => Show(_caringMessage, null, 0f);

        private void HandleExitReady() => Show(_exitMessage, _exitDoor, 0f);

        /// <summary>退勤した（集計・リザルト・ゲームオーバーへ進んだ）ら案内と矢印を消す。</summary>
        private void HandleStateChanged(GameStateMachine.GameState state)
        {
            if (state == GameStateMachine.GameState.StagePrep || state == GameStateMachine.GameState.CaringPhase) return;
            _view.Hide();
            _marker.SetTarget(null);
        }

        private void Show(GuideMessage message, Transform target, float delay)
        {
            _view.Show(message.Title, message.Objective, message.Se, delay);
            _marker.SetTarget(target);
        }
    }
}
