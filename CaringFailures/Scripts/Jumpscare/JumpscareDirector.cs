using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア演出の進行役。世話対象の種類や演出の中身によらない共通の流れをここで完結させる。
    ///
    /// 流れ：
    ///   1. 出す演出を1つ抽選し、カメラ演出（砂嵐・グリッチ＋音）を始める
    ///   2. 画が乱れている間に、その演出が決めた位置へプレイヤーと世話対象をテレポートし、
    ///      部屋を封鎖して照明を変え、世話対象を演出用の行動へ移す
    ///   3. 決められた時間だけ演出を続ける
    ///   4. 開始時とまったく同じカメラ演出を出し、その最中に全部を元へ戻す
    ///
    /// 演出中は世話時間に含めないため、GameStateMachine の世話フェーズを一時停止する。
    ///
    /// 「いつ演出を出すか」は JumpscareScheduler が、
    /// 「その演出ならではの見せ方」は JumpscarePerformance が持つ。
    /// </summary>
    public class JumpscareDirector : MonoBehaviour
    {
        public static JumpscareDirector Instance { get; private set; }

        [Header("参照")]
        [Tooltip("カメラ演出（グリッチ＋音）")]
        [SerializeField] private JumpscareCameraEffect _cameraEffect;

        [Tooltip("テレポートと部屋の封鎖")]
        [SerializeField] private JumpscareStage _stage;

        [Tooltip("演出中に部屋の照明をちらつかせる担当")]
        [SerializeField] private JumpscareRoomLighting _roomLighting;

        [Tooltip("演出中に画面を赤く染める担当（ColorAdjustments の Color Filter）")]
        [SerializeField] private JumpscareColorGrading _colorGrading;

        [Tooltip("演出させる世話対象。未設定ならシーンから探す")]
        [SerializeField] private BaseCaringTargetBehaviour _caringTarget;

        [Tooltip("テレポートさせるプレイヤーの Rigidbody。未設定ならシーンから探す")]
        [SerializeField] private Rigidbody _playerRigidbody;

        [Tooltip("演出中に行動を封じるプレイヤーの入力。未設定なら Rigidbody と同じオブジェクトから探す")]
        [SerializeField] private PlayerInputReceiver _playerInput;

        [Header("演出")]
        [Tooltip("抽選対象の演出。シーンに置いた JumpscarePerformance をすべて登録する")]
        [SerializeField] private JumpscarePerformance[] _performances;

        [Header("時間（秒）")]
        [Tooltip("カメラ演出が明けてから演出を続ける時間")]
        [SerializeField] private float _performanceDuration = 10f;

        /// <summary>演出中かどうか。重ねて再生しないための判定に使う</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>抽選対象の演出。開発用パネルから個別に再生するために公開している</summary>
        public IReadOnlyList<JumpscarePerformance> Performances => _performances;

        private JumpscarePerformance _currentPerformance;
        private CancellationTokenSource _cts;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            Assert.IsNotNull(_cameraEffect, $"[{name}] JumpscareCameraEffect が未設定のため、ジャンプスケアのカメラ演出が出ない。");
            Assert.IsNotNull(_stage, $"[{name}] JumpscareStage が未設定のため、演出位置へのテレポートができない。");
            Assert.IsNotNull(_roomLighting, $"[{name}] JumpscareRoomLighting が未設定のため、部屋の照明が変わらない。");
            Assert.IsNotNull(_colorGrading, $"[{name}] JumpscareColorGrading が未設定のため、演出中に画面が赤くならない。");
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            _cts?.Cancel();
            _cts?.Dispose();

            // 演出の途中でシーンが壊れても、世話時間が止まったままにならないようにする
            if (IsPlaying) GameStateMachine.ResumeCaring();
        }

        /// <summary>
        /// 演出を1つ抽選して開始する。すでに演出中、または世話フェーズ中でない場合は何もしない。
        /// </summary>
        /// <returns>演出を開始できた場合は true</returns>
        public bool TryPlay() => TryPlay(PickPerformance());

        /// <summary>
        /// 世話対象が割り込めない行動（攻撃・掴み・喜びの舞など）の途中か。
        /// JumpscareScheduler が、演出をその行動の終わりまで待たせるのに使う。
        /// </summary>
        public bool IsCaringTargetBusy
        {
            get
            {
                if (_caringTarget == null) _caringTarget = FindAnyObjectByType<BaseCaringTargetBehaviour>();
                return _caringTarget != null && !_caringTarget.AllowsJumpscareInterrupt;
            }
        }

        /// <summary>
        /// 演出を指定して開始。抽選を通さないため、開発用パネルからの確認に使う。
        /// </summary>
        /// <returns>演出を開始できた場合は true</returns>
        public bool TryPlay(JumpscarePerformance performance)
        {
            if (IsPlaying) return false;
            if (!GameStateMachine.IsCaringPhaseActive) return false;
            if (performance == null)
            {
                Debug.LogError($"[{name}] 再生できる演出が無いため、ジャンプスケアを再生できない。" +
                               "シーンの JumpscarePerformance を Performances へ登録すること。", this);
                return false;
            }
            if (!TryResolveReferences()) return false;
            if (!_caringTarget.AllowsJumpscareInterrupt)
            {
                Debug.Log($"[JumpscareDirector] 世話対象が割り込めない行動中（{_caringTarget.StateMachine.CurrentState?.GetType().Name}）のため、演出を始めない。");
                return false;
            }

            _currentPerformance = performance;
            _cts = new CancellationTokenSource();
            PlayAsync(_cts.Token).Forget();
            return true;
        }

        /// <summary>
        /// 再生中の演出をその場で打ち切り、プレイヤーと世話対象を演出前の位置へ戻す。
        /// 不満度Maxのゲームオーバーを優先するために使う（演出の位置のまま追跡が始まり、
        /// 後から演出の後始末で瞬間移動させられるのを防ぐ）。再生中でなければ何もしない。
        /// </summary>
        public void AbortForGameOver()
        {
            if (!IsPlaying) return;

            Debug.Log("[JumpscareDirector] ゲームオーバーが始まったため、ジャンプスケア演出を打ち切る。");

            // 後始末は何度呼んでも同じ結果になる。ここで先に済ませ、キャンセルされた PlayAsync の finally ではもう何も変わらない
            ExitPerformance();
            SetPlayerActionsEnabled(true);
            _cts?.Cancel();
        }

        /// <summary>
        /// 重み付きの抽選で演出を1つ選ぶ。
        /// イースターエッグのような「たまにしか出したくない」演出の重みを下げて使う。
        /// </summary>
        private JumpscarePerformance PickPerformance()
        {
            if (_performances == null || _performances.Length == 0) return null;

            float totalWeight = 0f;
            foreach (JumpscarePerformance performance in _performances)
            {
                if (performance != null) totalWeight += performance.SelectionWeight;
            }

            if (totalWeight <= 0f)
            {
                Debug.LogError($"[{name}] すべての演出の抽選の重みが0のため、演出を選べない。", this);
                return null;
            }

            float roll = Random.Range(0f, totalWeight);
            foreach (JumpscarePerformance performance in _performances)
            {
                if (performance == null) continue;

                roll -= performance.SelectionWeight;
                if (roll <= 0f) return performance;
            }

            // 浮動小数の誤差で選ばれなかった場合の保険
            return _performances[^1];
        }

        /// <summary>
        /// 演出に必要な参照を解決します。
        /// Start ではなくここで解決するのは、世話対象がプレイヤーを見つけるのも Start で、
        /// どちらが先に走るか決まっていないため。
        /// </summary>
        private bool TryResolveReferences()
        {
            if (_caringTarget == null) _caringTarget = FindAnyObjectByType<BaseCaringTargetBehaviour>();
            if (_caringTarget == null)
            {
                Debug.LogError($"[{name}] 世話対象が見つからないため、ジャンプスケア演出を再生できない。", this);
                return false;
            }

            // プレイヤーの位置は Rigidbody が持つため、テレポートもそこへ書き込む必要がある
            if (_playerRigidbody == null)
            {
                var player = FindAnyObjectByType<PlayerStats>();
                if (player != null) _playerRigidbody = player.GetComponent<Rigidbody>();
            }

            if (_playerRigidbody == null)
            {
                Debug.LogError($"[{name}] プレイヤーの Rigidbody が見つからないため、ジャンプスケア演出を再生できない。", this);
                return false;
            }

            if (_playerInput == null) _playerInput = _playerRigidbody.GetComponent<PlayerInputReceiver>();
            if (_playerInput == null)
            {
                Debug.LogError($"[{name}] プレイヤーの PlayerInputReceiver が見つからないため、" +
                               "演出中もインタラクトや使用ができてしまう。", this);
            }

            return true;
        }

        /// <summary>
        /// 演出中は移動と視点操作だけを許し、インタラクト・使用・回収・ドロップ・
        /// スロット切り替えを止める。演出の最中に世話を続けられると演出にならない。
        /// </summary>
        private void SetPlayerActionsEnabled(bool isEnabled)
        {
            if (_playerInput != null) _playerInput.actionInputEnabled = isEnabled;
        }

        private async UniTaskVoid PlayAsync(CancellationToken ct)
        {
            IsPlaying = true;

            // 世話対象のAI・パラメータ変動・残り時間をまとめて止める（演出中は世話時間に含めない）
            GameStateMachine.SuspendCaring();

            // 演出が明ける前のグリッチ中から封じる。画が戻ってから封じると、
            // 切り替わりの瞬間に押した入力が通ってしまう
            SetPlayerActionsEnabled(false);

            Debug.Log($"[JumpscareDirector] ジャンプスケア演出開始（{_currentPerformance.name}）。");

            try
            {
                await _cameraEffect.PlayTransitionAsync(EnterPerformance, ct);

                await UniTask.Delay(System.TimeSpan.FromSeconds(_performanceDuration), cancellationToken: ct);

                await _cameraEffect.PlayTransitionAsync(ExitPerformance, ct);
            }
            finally
            {
                // 中断された場合でも必ず元の状態へ戻す。
                // ここを飛ばすと部屋の照明が変わったまま・封鎖されたまま・世話時間が止まったままになる。
                // ただしシーンごと破棄されて中断した場合は、戻す相手（プレイヤー・部屋）も破棄済みなので触らない
                // （世話時間の再開は OnDestroy で済ませている）。
                if (this != null)
                {
                    ExitPerformance();
                    SetPlayerActionsEnabled(true);
                    GameStateMachine.ResumeCaring();
                }
                IsPlaying = false;
                _currentPerformance = null;

                _cts?.Dispose();
                _cts = null;

                Debug.Log("[JumpscareDirector] ジャンプスケア演出終了。");
            }
        }

        /// <summary>
        /// 画が乱れている間に呼ばれ、演出の状態へ切り替えます。
        /// テレポートと同じ瞬間に演出用の行動へ移すことで、画が戻ったときには構えが完成している。
        /// </summary>
        private void EnterPerformance()
        {
            _stage.EnterStage(_caringTarget, _playerRigidbody, _currentPerformance);

            if (_currentPerformance.UsesDefaultRoomEffects)
            {
                _colorGrading.ApplyJumpscareTint();
                _roomLighting.ApplyFlickerLighting();
            }

            _caringTarget.BeginJumpscare();
            _currentPerformance.Begin(_caringTarget);
        }

        /// <summary>
        /// 画が乱れている間に呼ばれ、演出前の状態へ戻します。
        /// 何度呼ばれても同じ結果になるようにしてある（中断時の後始末からも呼ばれるため）。
        /// </summary>
        private void ExitPerformance()
        {
            if (_currentPerformance != null)
            {
                _currentPerformance.End();
                if (_currentPerformance.UsesDefaultRoomEffects)
                {
                    _colorGrading.RestoreTint();
                    _roomLighting.RestoreLighting();
                }
            }

            if (_caringTarget != null && _caringTarget.StateMachine.CurrentState == _caringTarget.JumpscareState)
                _caringTarget.EndJumpscare();

            _stage.ExitStage();
        }
    }
}
