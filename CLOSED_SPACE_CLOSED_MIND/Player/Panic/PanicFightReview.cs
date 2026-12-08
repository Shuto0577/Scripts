using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 1戦ごとの振り返り（PanicSessionLogger が付けて使う）。戦闘が終わったら、選んだ場面の前後の録画を見せて
    /// 「焦っていたか」と「一番焦った場面」を答えてもらい、ログと同じフォルダの「&lt;ログ名&gt;_review.csv」に書く。
    ///
    /// 振り返りを出す時:
    ///   - 倒れた時・ボスを倒した時（演出を見せてから少し待って出す）
    ///   - やり直し・ボスの切り替えでシーンを離れる時（<see cref="PanicReviewGate"/> から呼ばれる）
    ///   - ゲームを終了する時（ビルドのみ。エディターでは再生を止められなくなるため使わない）
    /// 1回の記録（=1戦）につき1回だけ出す。押し忘れや時間の経過で思い出せなくなるのを避けるため、戦闘の直後に聞く。
    /// </summary>
    public sealed class PanicFightReview : MonoBehaviour
    {
        // 倒れた・倒した演出を見せてから振り返りを出すまでの時間（秒、実時間）
        private const float DelayAfterFightEnd = 2.5f;

        // 場面の前後に見せる録画の長さ（秒）。前を長めにして、何が起きてその瞬間になったかを見せる
        private const float ClipSecondsBefore = 3f;
        private const float ClipSecondsAfter = 2f;

        private const string QuestionPanicked = "焦っていたか";
        private const string QuestionBest = "一番焦った場面";
        private const string AnswerChosen = "選んだ";

        private PanicMomentRecorder _momentRecorder;
        private PanicFrameRecorder _frameRecorder;
        private PlayerStatus _playerStatus;
        private PlayerInput _playerInput;
        private GameModeManager _gameMode;
        private string _reviewPath;
        private int _momentsPerFight;
        private bool _hasReviewed;
        private float _openAt = -1f;
        private GameMode _lastMode;

        /// <summary>まだ答えていない振り返りがあるか。</summary>
        public bool HasPendingReview => !_hasReviewed && _momentRecorder.Moments.Count > 0;

        /// <summary>振り返りの準備をする。frameRecorder は録画しない時は null。</summary>
        public void Begin(
            PanicMomentRecorder momentRecorder,
            PanicFrameRecorder frameRecorder,
            PlayerStatus playerStatus,
            PlayerInput playerInput,
            string reviewPath,
            int momentsPerFight,
            bool reviewOnQuit
        )
        {
            _momentRecorder = momentRecorder;
            _frameRecorder = frameRecorder;
            _playerStatus = playerStatus;
            _playerInput = playerInput;
            _reviewPath = reviewPath;
            _momentsPerFight = momentsPerFight;

            PanicReviewGate.Register(this);
            _playerStatus.Died += ScheduleReview;

            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
            {
                _lastMode = _gameMode.Mode;
                _gameMode.Changed += OnModeChanged;
            }
            else
            {
                Debug.LogWarning(
                    "[焦り度ログ] GameModeManager が無いため、ボスを倒した時の振り返りは出しません"
                );
            }

            if (reviewOnQuit && !Application.isEditor)
                Application.wantsToQuit += OnWantsToQuit;
        }

        private void OnDestroy()
        {
            if (_playerStatus != null)
                _playerStatus.Died -= ScheduleReview;
            if (_gameMode != null)
                _gameMode.Changed -= OnModeChanged;
            Application.wantsToQuit -= OnWantsToQuit;
            PanicReviewGate.Unregister(this);
        }

        private void Update()
        {
            if (_openAt < 0f || Time.unscaledTime < _openAt)
                return;

            _openAt = -1f;
            if (PanicReviewGate.IsReviewing)
                return;

            // 振り返る場面が無い短い戦闘でも、戦闘が終わったことは知らせる（次の戦闘へ進めるため）
            if (HasPendingReview)
                Open(PanicReviewGate.NotifyFightFinished);
            else
                PanicReviewGate.NotifyFightFinished();
        }

        // 戦闘モードからフィールドモードへ戻った＝敵を全員倒した（倒れて戻った時は Died で扱う）
        private void OnModeChanged()
        {
            GameMode mode = _gameMode.Mode;
            bool wonFight =
                _lastMode == GameMode.Battle && mode == GameMode.Field && !_playerStatus.IsDead;
            _lastMode = mode;
            if (wonFight)
                ScheduleReview();
        }

        private void ScheduleReview()
        {
            if (_openAt < 0f)
                _openAt = Time.unscaledTime + DelayAfterFightEnd;
        }

        /// <summary>
        /// ゲームを終了しようとした時に呼ばれる。答えていない振り返りがあれば終了を一度止めて振り返りを出し、
        /// 答え終わったら改めて終了する。振り返りの途中で終了する時は止めない（答えた分は書いてある）。
        /// </summary>
        private bool OnWantsToQuit()
        {
            if (!HasPendingReview || PanicReviewGate.IsReviewing)
                return true;

            Open(Application.Quit);
            return false;
        }

        /// <summary>振り返りを開く。閉じたら onFinished を呼ぶ。</summary>
        public void Open(Action onFinished)
        {
            if (PanicReviewGate.IsReviewing)
                return;

            // 開いた時点で答えたことにする（倒れた後とシーンを離れる時の両方から呼ばれても、2回出さないため）
            _hasReviewed = true;
            List<PanicMoment> moments = PanicReviewSelection.Select(
                _momentRecorder.Moments,
                _momentsPerFight,
                ClipSecondsBefore + ClipSecondsAfter,
                new System.Random()
            );

            // 振り返りの 1・2・3 キーで武器が切り替わらないよう、ゲームの操作を止めておく
            bool wasInputActive = _playerInput != null && _playerInput.inputIsActive;
            if (wasInputActive)
                _playerInput.DeactivateInput();

            PanicReviewGate.IsReviewing = true;
            var panel = gameObject.AddComponent<PanicReviewPanel>();
            panel.hideFlags = HideFlags.DontSave;
            panel.Open(
                moments,
                GetClip,
                AppendAnswer,
                AppendBest,
                () =>
                {
                    Destroy(panel);
                    PanicReviewGate.IsReviewing = false;
                    if (wasInputActive)
                        _playerInput.ActivateInput();
                    onFinished?.Invoke();
                }
            );
        }

        private List<PanicRecordedFrame> GetClip(PanicMoment moment) =>
            _frameRecorder == null
                ? new List<PanicRecordedFrame>()
                : _frameRecorder.GetFrames(
                    moment.Time - ClipSecondsBefore,
                    moment.Time + ClipSecondsAfter
                );

        private void AppendAnswer(PanicMoment moment, string answer) =>
            AppendRow(moment, QuestionPanicked, answer);

        // 見せた場面から選んだ時はその場面の情報を、選ばなかった時は答えだけを書く
        private void AppendBest(PanicMoment moment, string answer) =>
            AppendRow(moment, QuestionBest, moment != null ? AnswerChosen : answer);

        // 答えを1つずつ書き足す（途中で強制終了しても、答えた分は残るように）
        private void AppendRow(PanicMoment moment, string question, string answer)
        {
            try
            {
                bool isNew = !File.Exists(_reviewPath);
                using var writer = new StreamWriter(_reviewPath, true, new UTF8Encoding(true));
                if (isNew)
                {
                    writer.WriteLine(
                        "moment,time,kind,signal,active_signals,panic_score,question,answer"
                    );
                }
                writer.WriteLine(
                    string.Join(
                        ",",
                        moment != null
                            ? moment.Index.ToString(CultureInfo.InvariantCulture)
                            : string.Empty,
                        moment != null ? Format(moment.Time) : string.Empty,
                        moment != null ? moment.Kind.ToDisplayName() : string.Empty,
                        moment != null ? moment.Signal : string.Empty,
                        moment != null ? string.Join("/", moment.ActiveSignals) : string.Empty,
                        moment != null ? Format(moment.PanicScore) : string.Empty,
                        question,
                        answer
                    )
                );
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(
                    $"[焦り度ログ] 振り返りの答えを書けませんでした: {_reviewPath}\n{e.Message}"
                );
            }
        }

        // 端末の地域設定で小数点がカンマになると列がずれるため、常に InvariantCulture で書く
        private static string Format(float value) =>
            value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
