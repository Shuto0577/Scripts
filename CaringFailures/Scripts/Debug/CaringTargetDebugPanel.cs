using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の状態と行動を、その場で強制的に切り替えて確認するための開発用パネル。
    ///
    /// 世話対象は確率で気まぐれに動くため、待っているだけでは実装した行動を確認できない。
    /// パラメータを直接与えて狙ったステータスを再現し、任意の行動を即座に実行させるために使う。
    ///
    /// UI のセットアップを不要にするため IMGUI（OnGUI）で描画する。
    /// 空のオブジェクトにこのコンポーネントを付けるだけで動く。製品ビルドには含めないこと。
    /// </summary>
    public class CaringTargetDebugPanel : MonoBehaviour
    {
        [Tooltip("パネルの表示を切り替えるキー")]
        [SerializeField] private Key _toggleKey = Key.F2;

        [Tooltip("起動時からパネルを表示しておく")]
        [SerializeField] private bool _visibleOnStart = false;

        [Tooltip("操作対象の世話対象。未設定ならシーンから自動で探す")]
        [SerializeField] private BaseCaringTargetBehaviour _target;

        [Tooltip("世話フェーズの開始に使う StageSession。未設定ならシーンから自動で探す")]
        [SerializeField] private StageSession _stageSession;

        [Tooltip("「壊せる物」を数える範囲（暴走危機の破壊確認用）")]
        [SerializeField] private float _breakableSearchRadius = 3f;

        [Tooltip("「遊ばせる」で探す遊び道具の範囲")]
        [SerializeField] private float _toySearchRadius = 15f;

        private static readonly float[] TimeScales = { 0.5f, 1f, 2f, 5f };

        /// <summary>パラメータの変動原因を何秒ぶん合計して表示するか</summary>
        private const int ChangeHistorySeconds = 5;

        private readonly ParameterChangeHistory _changeHistory = new ParameterChangeHistory(ChangeHistorySeconds);

        /// <summary>変動原因の記録のために購読中のパラメータ。世話対象を探し直したときに付け替える</summary>
        private CaringTargetParameters _observedParameters;

        /// <summary>IMGUIのウィンドウ識別子。他のウィンドウと重ならなければ値自体に意味はない</summary>
        private const int WindowId = 9210;

        private PlayerInputReceiver _playerInput;
        private PlayerFaintSequence _faintSequence;
        private bool _wasCursorLocked = true;
        private bool _wasCursorInputForLook = true;

        /// <summary>パネルを開いている間、視点操作を止めるか。既定は止めない</summary>
        private bool _freezeLookWhileOpen;

        private bool _isVisible;
        private Vector2 _scroll;
        private Rect _window = new Rect(12f, 12f, 430f, 720f);

        private void Awake()
        {
            // 製品版では開けないようにする（OnDisable で表示・時間の速さも元へ戻る）
            if (!EditorOnlyDebug.IsAvailable) enabled = false;
        }

        private void Start()
        {
            if (!EditorOnlyDebug.IsAvailable) return;

            ResolveReferences();
            SetVisible(_visibleOnStart);

            Debug.Log($"[デバッグ] {_toggleKey} で世話対象デバッグパネルを開閉できる。" +
                                  "世話フェーズを開始しないと世話対象は動かないので、まずパネルから開始すること。");
        }

        private void OnDisable()
        {
            // 速度やカーソルを変えたまま止めると、次に動かしたときに原因が分からなくなる
            Time.timeScale = 1f;
            if (_isVisible) SetVisible(false);
        }

        private void OnDestroy()
        {
            ObserveParameterChanges(null);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[_toggleKey].wasPressedThisFrame) SetVisible(!_isVisible);
        }

        private void ResolveReferences()
        {
            if (_target == null) _target = FindAnyObjectByType<BaseCaringTargetBehaviour>();
            if (_stageSession == null) _stageSession = FindAnyObjectByType<StageSession>();
            if (_playerInput == null) _playerInput = FindAnyObjectByType<PlayerInputReceiver>();
            if (_faintSequence == null) _faintSequence = FindAnyObjectByType<PlayerFaintSequence>();

            ObserveParameterChanges(_target != null ? _target.Parameters : null);
        }

        /// <summary>
        /// パラメータの変動原因の記録先を付け替えます。
        /// パネルを閉じている間も記録するのは、開いた瞬間から直近の原因を見られるようにするため。
        /// </summary>
        private void ObserveParameterChanges(CaringTargetParameters parameters)
        {
            if (_observedParameters == parameters) return;

            if (_observedParameters != null) _observedParameters.OnParameterChangedByCause -= RecordParameterChange;
            _observedParameters = parameters;
            if (_observedParameters != null) _observedParameters.OnParameterChangedByCause += RecordParameterChange;
        }

        private void RecordParameterChange(ParameterType type, float delta, ParameterChangeCause cause)
            => _changeHistory.Record(type, delta, cause, Time.time);

        /// <summary>
        /// パネルの表示を切り替えます。
        /// 一人称視点のためカーソルはロックされており、そのままではボタンを押せないので、
        /// 開いている間はカーソルを解放します。
        /// 視点操作は既定で有効のまま残します（止めると周囲を見渡せず確認しづらいため）。
        /// ボタンを押すたびに視点が動くのが邪魔な場合は、パネル内の「視点を固定」を入れてください。
        /// </summary>
        private void SetVisible(bool visible)
        {
            if (_isVisible == visible) return;
            _isVisible = visible;

            if (visible)
            {
                if (_playerInput != null)
                {
                    _wasCursorLocked = _playerInput.cursorLocked;
                    _wasCursorInputForLook = _playerInput.cursorInputForLook;
                    _playerInput.cursorLocked = false;
                }

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                ApplyLookFreeze();
                return;
            }

            // 結果画面・救急箱などの画面がカーソルを使っている間は奪い返さない。
            // パネルから「ゲームクリア」を押した後に閉じると、カーソルがロックされて「タイトルへ」を押せなくなっていた
            if (PlayerControlLock.IsLocked) return;

            if (_playerInput != null)
            {
                _playerInput.cursorLocked = _wasCursorLocked;
                _playerInput.cursorInputForLook = _wasCursorInputForLook;
            }

            Cursor.lockState = _wasCursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !_wasCursorLocked;
        }

        /// <summary>パネル内の「視点を固定」設定を、実際の入力へ反映します。</summary>
        private void ApplyLookFreeze()
        {
            if (_playerInput == null) return;

            _playerInput.cursorInputForLook = !_freezeLookWhileOpen;
            if (_freezeLookWhileOpen) _playerInput.LookInput(Vector2.zero);
        }

        private void OnGUI()
        {
            DrawPreviewWindow();

            if (!_isVisible) return;

            _window = GUILayout.Window(WindowId, _window, DrawWindow,
                $"世話対象デバッグ（{_toggleKey} で開閉）");
        }

        private void DrawWindow(int windowId)
        {
            if (_target == null)
            {
                GUILayout.Label("世話対象がシーンに見つからない。");
                if (GUILayout.Button("もう一度探す")) ResolveReferences();
                GUI.DragWindow();
                return;
            }

            _scroll = GUILayout.BeginScrollView(_scroll);

            DrawPhaseSection();
            DrawFlowSection();
            DrawInfoSection();
            DrawParameterSection();
            DrawStatusSection();
            DrawActionSection();

            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
        }

        /// <summary>
        /// ゲームの流れ（退勤 → 自室、7日目の退勤 → リザルト、体力0 → ゲームオーバー）を、
        /// 5分待たずに確認するための操作。
        /// </summary>
        private void DrawFlowSection()
        {
            GUILayout.Label("--- ゲームの流れ（確認用） ---");

            int day = DayCycle.Instance != null ? DayCycle.Instance.CurrentDay : 1;
            GUILayout.Label($"日数: {day} / {DayCycle.TotalDays} 日目");

            if (_stageSession == null)
            {
                GUILayout.Label("StageSession がシーンに無いため、退勤の操作はできない。");
            }
            else
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("勤務時間を終える（出口を開ける）")) _stageSession.DebugFinishCaringTime();
                if (GUILayout.Button("今日の勤務を終える（退勤）")) _stageSession.DebugCompleteDay();
                GUILayout.EndHorizontal();

                if (GUILayout.Button($"ゲームクリア（{DayCycle.TotalDays}日目として退勤）"))
                {
                    if (DayCycle.Instance != null) DayCycle.Instance.RestoreDay(DayCycle.TotalDays);
                    _stageSession.DebugCompleteDay();
                }
            }

            if (GUILayout.Button("ゲームオーバー（体力を0にする）"))
            {
                var player = FindPlayer();
                if (player != null)
                {
                    player.Kill();
                    // 倒れる演出がパネルに隠れないよう閉じる
                    SetVisible(false);
                }
                else Debug.LogError("[DebugPanel] PlayerStats がシーンに無いため、ゲームオーバーにできない。", this);
            }

            DrawFaintPreview();
        }

        private PlayerStats FindPlayer() => _target.TargetPlayer != null ? _target.TargetPlayer : FindAnyObjectByType<PlayerStats>();

        /// <summary>
        /// 体力0で気を失う演出の確認用の操作。体力を減らさず、ゲームオーバーにもせずに再生する。
        /// 演出は経過時間で駆動しているので、止めたまま Inspector の値（カーブ・まぶた・ぼかし・音）を変えるとその場で反映される。
        /// </summary>
        private void DrawFaintPreview()
        {
            if (_faintSequence == null) return;

            if (_faintSequence.IsPlaying)
            {
                GUILayout.Label("体力0の演出中。確認用の操作は画面下の小窓で行う。");
                return;
            }

            if (!GUILayout.Button("体力0の演出を確認（ゲームオーバーにしない）")) return;

            var player = FindPlayer();
            if (player == null)
            {
                Debug.LogError("[DebugPanel] PlayerStats がシーンに無いため、体力0の演出を確認できない。", this);
                return;
            }

            _faintSequence.BeginPreview(player);
            // 演出が見えるようにこのパネルは閉じる。確認用の操作は画面下の小窓で行う
            SetVisible(false);
        }

        /// <summary>
        /// 世話フェーズの開始操作。
        /// 世話対象のAIとパラメータ変動は世話フェーズ中しか動かないため、
        /// 照明スイッチの無い検証用シーンではここから開始しないと何も起きない。
        /// </summary>
        private void DrawPhaseSection()
        {
            GUILayout.Label("--- 世話フェーズ ---");

            string state = GameStateMachine.Instance != null
                ? GameStateMachine.Instance.CurrentState.ToString()
                : "GameStateMachine なし（常に世話フェーズ扱い）";

            bool isActive = GameStateMachine.IsCaringPhaseActive;
            GUILayout.Label($"状態: {state} / 行動{(isActive ? "中" : "停止中（開始するまで何もしない）")}");

            if (_stageSession != null && _stageSession.IsCaringActive)
            {
                GUILayout.Label($"残り時間: {_stageSession.RemainingTime:F0} 秒");
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("世話フェーズを開始"))
            {
                if (_stageSession != null) _stageSession.StartCaringPhase();
                else if (GameStateMachine.Instance != null) GameStateMachine.Instance.StartCaringPhase();
            }
            if (GUILayout.Button("一時停止（準備中へ)"))
            {
                GameStateMachine.Instance?.ChangeState(GameStateMachine.GameState.StagePrep);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"再生速度 x{Time.timeScale:0.##}", GUILayout.Width(110f));
            foreach (float scale in TimeScales)
            {
                if (GUILayout.Button($"x{scale:0.##}")) Time.timeScale = scale;
            }
            GUILayout.EndHorizontal();

            bool freeze = GUILayout.Toggle(_freezeLookWhileOpen, " 開いている間は視点を固定する");
            if (freeze != _freezeLookWhileOpen)
            {
                _freezeLookWhileOpen = freeze;
                ApplyLookFreeze();
            }

            GUILayout.Space(6f);
        }

        private void DrawInfoSection()
        {
            GUILayout.Label("--- 現在の状態 ---");

            string stateName = _target.StateMachine.CurrentState != null
                ? _target.StateMachine.CurrentState.GetType().Name
                : "なし";
            GUILayout.Label($"ステート: {stateName}");

            var personalities = _target.Personality.Personalities;
            GUILayout.Label($"性格: {(personalities.Count > 0 ? string.Join(", ", personalities) : "なし")}");

            GUILayout.Label($"攻撃力倍率（プロテイン）: x{_target.AttackDamageMultiplier:0.##}");
            GUILayout.Label($"次の攻撃で与えるダメージ: {_target.CalculateDamageToPlayer():F1}");
            GUILayout.Label($"プレイヤーが射程内: {_target.IsPlayerInRange()}");
            GUILayout.Label($"プレイヤーがお世話部屋内: {_target.IsPlayerOnCareRoomNavMesh()}");

            GUILayout.Label(_target.LookAtRig != null
                ? $"注視: {_target.LookAtRig.CurrentLookTargetName} / weight {_target.LookAtRig.CurrentWeight:0.00}"
                : "注視: CaringTargetLookAtRig 未設置");

            GUILayout.Label(_target.HitResolver == null
                ? "当たり判定: AttackHitResolver 未設置（攻撃も遊びも何にも当たらない）"
                : _target.HitResolver.HasEverActivated
                    ? "当たり判定: 有効化された実績あり"
                    : "当たり判定: 一度も有効化されていない（攻撃アニメにイベント未設定の可能性）");

            GUILayout.Label(_target.GrabRig != null
                ? $"掴みRig: {(_target.GrabRig.IsGrabbing ? "掴み中" : "解除")} / weight {_target.GrabRig.CurrentWeight:0.00}"
                : "掴みRig: CaringTargetGrabRig 未設置（腕は動かない）");

            GUILayout.Label($"周囲 {_breakableSearchRadius:0.#}m の壊せる物: {CountBreakablesNearby()} 個");

            GUILayout.Space(6f);
        }

        private void DrawParameterSection()
        {
            GUILayout.Label("--- パラメータ（直接設定・性格倍率なし） ---");

            foreach (ParameterType type in System.Enum.GetValues(typeof(ParameterType)))
            {
                if (type == ParameterType.PlayerHealth) continue;

                float current = _target.Parameters.GetParameter(type);

                GUILayout.BeginHorizontal();
                GUILayout.Label($"{type}", GUILayout.Width(110f));
                GUILayout.Label($"{current:F0}", GUILayout.Width(40f));

                float next = GUILayout.HorizontalSlider(current, CaringTargetParameters.MinValue, CaringTargetParameters.MaxValue);
                if (!Mathf.Approximately(next, current)) _target.Parameters.SetParameter(type, next);

                if (GUILayout.Button("0", GUILayout.Width(28f))) _target.Parameters.SetParameter(type, CaringTargetParameters.MinValue);
                if (GUILayout.Button("Max", GUILayout.Width(40f))) _target.Parameters.SetParameter(type, CaringTargetParameters.MaxValue);
                GUILayout.EndHorizontal();

                DrawChangeCauses(type);
            }

            GUILayout.Space(6f);
        }

        /// <summary>
        /// パラメータのすぐ下に、直近数秒の変動量を原因ごとに出します（大きい順）。
        /// 例：「  直近5秒: 部屋のゴミ・排泄物 +5.0 / 時間経過 -2.5」
        /// </summary>
        private void DrawChangeCauses(ParameterType type)
        {
            var parts = _changeHistory.GetTotals(type, Time.time)
                .Select(entry => $"{GameTermLabels.Of(entry.cause)} {entry.total:+0.0;-0.0}")
                .ToList();
            if (parts.Count == 0) return;

            GUILayout.Label($"  直近{ChangeHistorySeconds}秒: {string.Join(" / ", parts)}");
        }

        /// <summary>
        /// ステータスの強制付与・解除。
        /// パラメータ由来のステータス（噴火・空腹など）は閾値判定で毎フレーム上書きされるため、
        /// そちらは上のパラメータを動かして再現すること。
        /// </summary>
        private void DrawStatusSection()
        {
            GUILayout.Label("--- ステータス（パラメータ由来のものは閾値で上書きされる） ---");

            foreach (StatusType status in System.Enum.GetValues(typeof(StatusType)))
            {
                bool has = _target.StatusController.HasStatus(status);
                bool next = GUILayout.Toggle(has, $" {status}{(IsParameterDriven(status) ? "（パラメータ由来）" : "")}");

                if (next == has) continue;

                if (next) _target.StatusController.AddStatus(status);
                else _target.StatusController.RemoveStatus(status);
            }

            if (GUILayout.Button("すべて解除")) _target.StatusController.ClearAll();

            GUILayout.Space(6f);
        }

        /// <summary>
        /// 行動の強制実行。世話対象の種類ごとに持っている行動が違うため、
        /// 種類を判別して並べる（デバッグ用途に限った分岐で、製品側の処理には持ち込まない）。
        /// </summary>
        private void DrawActionSection()
        {
            GUILayout.Label("--- 行動を強制実行 ---");

            int column = 0;
            GUILayout.BeginHorizontal();
            foreach (var action in GetDebugActions())
            {
                if (GUILayout.Button(action.Label)) _target.StateMachine.ChangeState(action.State);

                if (++column % 3 != 0) continue;
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            if (GUILayout.Button("最寄りの遊び道具で遊ばせる")) PlayWithNearestToy();
            if (GUILayout.Button("ゲームオーバー（不満度Maxの追跡から）")) _target.BeginGameOver();
            if (_target is StillHumanBehaviour catcher) DrawGameOverPreview(catcher);

            GUILayout.Space(4f);

            DrawIdleGestureButtons();

            GUILayout.Space(4f);

            DrawJumpscareButtons();
        }

        /// <summary>
        /// ゲームオーバー演出（捕獲→叫び→突き刺し）の確認用の操作。
        /// 演出は経過時間で駆動しているので、止めたまま Inspector の値（カメラの揺れ・アングル等）を変えると
        /// その場で絵に反映される。スライダーで好きな時刻へ移動できる。
        /// </summary>
        private void DrawGameOverPreview(StillHumanBehaviour stillHuman)
        {
            var sequence = stillHuman.GameOverSequence;
            if (sequence == null) return;

            GUILayout.Space(4f);
            GUILayout.Label("■ ゲームオーバー演出の確認");

            sequence.PreviewWithoutGameOver = GUILayout.Toggle(sequence.PreviewWithoutGameOver,
                " 突き刺しても暗転・ゲームオーバーにしない（確認用）");

            if (!sequence.IsPlaying)
            {
                if (GUILayout.Button("捕獲演出を再生（追跡を飛ばす）"))
                {
                    stillHuman.DebugPlayCatchSequence();
                    // 演出が見えるようにこのパネルは閉じる。確認用の操作は画面下の小窓で行う
                    if (sequence.PreviewWithoutGameOver) SetVisible(false);
                }
                return;
            }

            GUILayout.Label("演出中。確認用の操作は画面下の小窓で行う。");
        }

        /// <summary>
        /// 確認用の設定で演出を再生している間だけ、画面下に出す小窓。
        /// 本番（確認用の設定がオフ）では出さない。
        /// </summary>
        private void DrawPreviewWindow()
        {
            if (_target is StillHumanBehaviour stillHuman)
            {
                var sequence = stillHuman.GameOverSequence;
                if (sequence != null && sequence.IsPlaying && sequence.PreviewWithoutGameOver)
                {
                    DrawPreviewWindow(sequence, "ゲームオーバー演出の確認", null);
                    return;
                }
            }

            if (_faintSequence != null && _faintSequence.IsPreview)
                DrawPreviewWindow(_faintSequence, "体力0の演出の確認", DrawFaintPreviewExtras);
        }

        private void DrawPreviewWindow(IScrubbablePerformance performance, string title, System.Action drawExtras)
        {
            // 演出中はプレイヤーが操作できないので、スライダーやボタンを触れるようにカーソルを出しておく
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            float width = Mathf.Min(560f, Screen.width - 20f);
            _previewWindow = new Rect((Screen.width - width) * 0.5f, Screen.height - 190f, width, 0f);
            _previewWindow = GUILayout.Window(PreviewWindowId, _previewWindow, _ =>
            {
                DrawPreviewControls(performance);
                drawExtras?.Invoke();
            }, title);
        }

        private const int PreviewWindowId = 0x6A0E;
        private Rect _previewWindow;

        private static void DrawPreviewControls(IScrubbablePerformance performance)
        {
            GUILayout.Label($"{performance.Time:0.00} / {performance.Length:0.00} 秒　{performance.PhaseName}" +
                            $"{(performance.IsPaused ? "　（停止中）" : "")}");

            float scrubbed = GUILayout.HorizontalSlider(performance.Time, 0f, performance.Length);
            if (!Mathf.Approximately(scrubbed, performance.Time))
            {
                performance.IsPaused = true;
                performance.Seek(scrubbed);
            }
            GUILayout.Space(8f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(performance.IsPaused ? "▶ 再生" : "‖ 一時停止")) performance.IsPaused = !performance.IsPaused;
            if (GUILayout.Button("最初から")) performance.Seek(0f);
            if (GUILayout.Button("◀ 1コマ")) JumpPreview(performance, performance.Time - PreviewFrame);
            if (GUILayout.Button("1コマ ▶")) JumpPreview(performance, performance.Time + PreviewFrame);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("移動：", GUILayout.Width(40f));
            foreach (var marker in performance.Markers)
            {
                if (GUILayout.Button(marker.Label)) JumpPreview(performance, marker.Time);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("速度：", GUILayout.Width(40f));
            foreach (float speed in PreviewSpeeds)
            {
                string label = Mathf.Approximately(performance.PlaybackSpeed, speed) ? $"[x{speed:0.##}]" : $"x{speed:0.##}";
                if (GUILayout.Button(label)) performance.PlaybackSpeed = speed;
            }
            GUILayout.EndHorizontal();

            performance.PreviewLoop = GUILayout.Toggle(performance.PreviewLoop, " 最後まで行ったら最初からくり返す");
        }

        /// <summary>1コマ送りの長さ（秒）。クリップのサンプルレート（30fps）に合わせる</summary>
        private const float PreviewFrame = 1f / 30f;

        private static readonly float[] PreviewSpeeds = { 0.1f, 0.25f, 0.5f, 1f };

        private static void JumpPreview(IScrubbablePerformance performance, float time)
        {
            performance.IsPaused = true;
            performance.Seek(time);
        }

        /// <summary>体力0の演出の確認は、本番と違って元へ戻せるので、終える操作を出す。</summary>
        private void DrawFaintPreviewExtras()
        {
            if (!GUILayout.Button("確認を終える（操作を戻す）")) return;

            _faintSequence.StopPreview();

            // 小窓のために出していたカーソルを、遊んでいるときの状態へ戻す
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>
        /// 待機中に割り込む仕草（IdleAction）を、確率抽選を待たずに直接再生するボタン。
        /// 本番と同じく待機中に出すため、待機ステートへ入って移動を止めてからトリガーを引く。
        /// </summary>
        private void DrawIdleGestureButtons()
        {
            if (_target is not StillHumanBehaviour stillHuman) return;

            GUILayout.Label("--- 待機中の仕草（IdleAction） ---");

            int column = 0;
            GUILayout.BeginHorizontal();
            foreach (var (label, hash) in StillHumanIdleGestures)
            {
                if (GUILayout.Button(label)) stillHuman.PlayGestureInPlace(hash);

                if (++column % 3 != 0) continue;
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>StillHumanBehaviour.PlayIdleGesture で再生されうる仕草の一覧</summary>
        private static readonly (string Label, int Hash)[] StillHumanIdleGestures =
        {
            ("声", CommonAnimHashes.Action_Voice),
            ("目玉を動かす", StillHumanAnimHashes.Action_EyeMove),
            ("首を伸ばす", StillHumanAnimHashes.Action_NeckStretches),
            ("顎を震わせる", StillHumanAnimHashes.Action_JawShaking),
            ("寝かけ（寝不足）", StillHumanAnimHashes.Action_Rowing),
            ("体を掻く（不潔）", StillHumanAnimHashes.Dirty_Scratch),
            ("地団太（暴走危機）", StillHumanAnimHashes.Action_Stomp),
        };

        private IEnumerable<(string Label, CaringTargetState State)> GetDebugActions()
        {
            if (_target is not StillHumanBehaviour stillHuman) yield break;

            yield return ("待機", stillHuman.IdleState);
            yield return ("徘徊/追従", stillHuman.WanderState);
            yield return ("噴火追跡", stillHuman.EruptionState);
            yield return ("正面攻撃", stillHuman.PunchState);
            yield return ("小突き", stillHuman.NudgeState);
            yield return ("掴み", stillHuman.GrabState);
            yield return ("喜びの舞", stillHuman.DanceState);
            yield return ("居眠り", stillHuman.NappingState);
            yield return ("物を壊す", stillHuman.SmashState);
            yield return ("食事", stillHuman.EatingState);
            yield return ("排泄", stillHuman.ExcreteState);

            // ジャンプスケアはここに載せない。ステートだけ切り替えると
            // カメラ演出もテレポートも走らず、解除もされないまま構えたきりになる。
            // 専用のボタン（PlayJumpscare）から JumpscareDirector 経由で実行すること。
        }

        /// <summary>
        /// ジャンプスケア演出を一式（カメラ演出・テレポート・部屋の封鎖・照明）実行します。
        /// 出現回数の制限は確認せず、確認用に必ず再生します。
        /// 演出の種類を指定しない場合は、本番と同じ重み付き抽選で選ばれます。
        /// </summary>
        private void PlayJumpscare(JumpscarePerformance performance = null)
        {
            if (JumpscareDirector.Instance == null)
            {
                Debug.Log("[デバッグ] JumpscareDirector がシーンに無いため、ジャンプスケア演出を再生できない。");
                return;
            }

            bool started = performance != null
                ? JumpscareDirector.Instance.TryPlay(performance)
                : JumpscareDirector.Instance.TryPlay();

            if (!started)
                Debug.Log("[デバッグ] すでに演出中、または世話フェーズ中でないため再生しなかった。");
        }

        /// <summary>
        /// 演出の種類ごとの実行ボタンを描画します。
        /// 抽選任せだと狙った演出を確認できないため、1種類ずつ指定して再生できるようにしている。
        /// </summary>
        private void DrawJumpscareButtons()
        {
            GUILayout.Label("--- ジャンプスケア演出 ---");

            if (GUILayout.Button("抽選で実行")) PlayJumpscare();

            var director = JumpscareDirector.Instance;
            if (director == null) return;

            foreach (var performance in director.Performances)
            {
                if (performance == null) continue;
                if (GUILayout.Button(performance.name)) PlayJumpscare(performance);
            }
        }

        private void PlayWithNearestToy()
        {
            var toy = FindObjectsByType<BaseToyBehaviour>(FindObjectsInactive.Exclude)
                .Where(t => Vector3.Distance(t.transform.position, _target.transform.position) <= _toySearchRadius)
                .OrderBy(t => Vector3.Distance(t.transform.position, _target.transform.position))
                .FirstOrDefault();

            if (toy == null)
            {
                Debug.Log($"[デバッグ] 周囲 {_toySearchRadius}m に遊び道具が無い。");
                return;
            }

            // 必ずステートマシンを通す。
            // 直接モーションだけ再生すると、徘徊などの移動中のステートが動いたまま
            // 叩くモーションが重なり、歩きながら攻撃する状態になる。
            if (_target is StillHumanBehaviour stillHuman)
            {
                stillHuman.ToyPlayState.SetPlayTarget(toy);
                stillHuman.StateMachine.ChangeState(stillHuman.ToyPlayState);
            }
            else
            {
                toy.OnTargetPlay(_target);
            }

            Debug.Log($"[デバッグ] {toy.name} で遊ばせた。", toy);
        }

        private int CountBreakablesNearby()
        {
            Collider[] hits = Physics.OverlapSphere(_target.transform.position, _breakableSearchRadius);

            int count = 0;
            foreach (var hit in hits)
            {
                if (hit.GetComponentInParent<IBreakable>() != null) count++;
            }
            return count;
        }

        /// <summary>
        /// パラメータの閾値で自動的に付け外しされるステータスかどうか。
        /// 手で付けても次のフレームで戻されるため、パネル上で区別できるようにする。
        /// </summary>
        private bool IsParameterDriven(StatusType status)
        {
            var species = _target.Parameters.SpeciesData;
            return species != null && species.TryGetParameterThreshold(status, out _, out _, out _);
        }
    }
}
