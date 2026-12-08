using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 体力0（化け物の攻撃）で気を失う演出の進行役。
    /// 致命傷でもいつも通り吹き飛ばされ（PlayerStunReceiver.KnockDown）、一人称カメラは転がる体の目にそのまま付いていく。
    /// 転がる様子をしばらく素のまま見せてから、視界と音がぼやけ、まぶたが重たく閉じていく。閉じきって暗い間を置いたら終わる。
    /// ゲームオーバーの確定（暗転・停止・画面）は GameOverHandler が行う。
    ///
    /// 【時間で駆動する】
    /// 倒れてからの経過時間を持ち、効果開始までの間を過ぎたら、毎フレームその時刻の値をカーブから読んで各部品へ渡す。
    ///   まぶた：FaintEyelidOverlay　視界のぼやけ：FaintScreenBlur　音のこもり：FaintAudioMuffle
    /// 視界と音は同じ「ぼやけ具合」のカーブで動かし、一緒にぼやけるようにする。
    /// デバッグパネルの確認小窓から、止める・巻き戻す・コマ送りして、止めたまま Inspector の値を変えて見え方を確かめられる。
    /// </summary>
    [RequireComponent(typeof(FaintEyelidOverlay))]
    [RequireComponent(typeof(FaintScreenBlur))]
    [RequireComponent(typeof(FaintAudioMuffle))]
    public class PlayerFaintSequence : MonoBehaviour, IScrubbablePerformance
    {
        [Header("流れ")]
        [Tooltip("倒れてから、視界・音のぼやけとまぶたが始まるまでの時間（秒）。" +
                 "この間は吹き飛ばされて転がる様子を素の視界と音のまま見せ、何が起きたか分かるようにする")]
        [SerializeField, Min(0f)] private float _effectStartDelay = 2f;

        // 欄名は、横軸を「効果が始まってからの秒数」に変えたときに改めた（以前の保存値を引き継がず、この初期値から始めるため）
        [Tooltip("まぶたの開き具合（1＝開いている、0＝閉じきった）。横軸は効果が始まってからの秒数。" +
                 "最後のキーの時刻で閉じきり、そこまでが演出の長さになる。" +
                 "途中で少し開き直すキーを入れると、重たいまぶたに抗っているように見える")]
        [SerializeField] private AnimationCurve _eyelidOpennessCurve = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(2.0f, 0.85f), new Keyframe(3.0f, 0.5f), new Keyframe(3.6f, 0.7f),
            new Keyframe(5.0f, 0.3f), new Keyframe(5.6f, 0.45f), new Keyframe(7.5f, 0f));

        [Tooltip("視界と音のぼやけ具合（0＝素のまま、1＝ぼやけきった）。横軸は効果が始まってからの秒数。" +
                 "どこまでぼやけるかは Faint Screen Blur（視界）と Faint Audio Muffle（音）で決める")]
        [SerializeField] private AnimationCurve _blurCurve = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(1.5f, 0.35f), new Keyframe(5.0f, 0.8f), new Keyframe(7.0f, 1f));

        [Tooltip("効果が始まってから、まぶたが閉じきるまでの長さ（秒。効果開始までの間と、閉じきった後の暗い間は含まない）。" +
                 "上の2つのカーブ（まぶた・ぼかし）は、最後のキーがこの時刻になるよう時間方向に伸縮して使う")]
        [SerializeField, Min(0.1f)] private float _effectDuration = 7.5f;

        [Tooltip("目を閉じきってから、ゲームオーバー画面を出し始めるまでの暗い間（秒）")]
        [SerializeField, Min(0f)] private float _holdAfterClosed = 1f;

        [Header("確認用（デバッグパネルから再生する）")]
        [Tooltip("確認中、最後まで再生したら最初に戻ってくり返す")]
        [SerializeField] private bool _previewLoop = true;

        private FaintEyelidOverlay _eyelids;
        private FaintScreenBlur _screenBlur;
        private FaintAudioMuffle _audioMuffle;

        private PlayerLocomotion _locomotion;
        private PlayerInput _playerInput;
        private PlayerStunReceiver _stunReceiver;

        /// <summary>演出中か（目を閉じきった後、効果を外すまでを含む）</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>デバッグパネルからの確認で再生しているか（ゲームオーバーにはならない）</summary>
        public bool IsPreview { get; private set; }

        // ---------------- 経過時間（確認用の操作口） ----------------

        public float Time { get; private set; }

        /// <summary>効果開始までの間＋まぶたが閉じきるまで（秒）</summary>
        public float Length => _effectStartDelay + _effectDuration;

        public bool IsPaused { get; set; }

        public float PlaybackSpeed { get; set; } = 1f;

        public bool PreviewLoop
        {
            get => _previewLoop;
            set => _previewLoop = value;
        }

        public string PhaseName
        {
            get
            {
                if (Time >= Length) return "閉じきった";
                return Time >= _effectStartDelay ? "目を閉じていく" : "倒れる（効果開始前）";
            }
        }

        public IReadOnlyList<(string Label, float Time)> Markers => new[] { ("効果開始", _effectStartDelay), ("閉じきる", Length) };

        public void Seek(float time) => Time = Mathf.Clamp(time, 0f, Length);

        private void Awake()
        {
            _eyelids = GetComponent<FaintEyelidOverlay>();
            _screenBlur = GetComponent<FaintScreenBlur>();
            _audioMuffle = GetComponent<FaintAudioMuffle>();
        }

        // ---------------- 本番 ----------------

        /// <summary>
        /// 演出を最後まで再生し、目を閉じきって暗い間を置いたら返る。
        /// 効果（まぶた・ぼかし・音のこもり）は付けたまま返るので、暗転させてから EndEffects で外すこと。
        /// 先に外すと、暗転する前の一瞬だけ素の画面と音が戻ってしまう。
        /// </summary>
        public async UniTask PlayAsync(PlayerStats player, CancellationToken ct)
        {
            Begin(player, isPreview: false);
            await UniTask.WaitUntil(() => Time >= Length, cancellationToken: ct);
            await UniTask.Delay(TimeSpan.FromSeconds(_holdAfterClosed), cancellationToken: ct);
        }

        /// <summary>まぶた・ぼかし・音のこもりを外す。</summary>
        public void EndEffects()
        {
            IsPlaying = false;
            _eyelids.End();
            _screenBlur.End();
            _audioMuffle.End();
        }

        // ---------------- 確認用 ----------------

        /// <summary>
        /// ゲームオーバーにせずに演出を再生する（デバッグパネルから使う）。体力は減らさない。
        /// 確認中に化け物の攻撃でゲームオーバーにならないよう、世話時間と化け物の行動を止めておく。
        /// </summary>
        public void BeginPreview(PlayerStats player)
        {
            if (IsPlaying) return;

            GameStateMachine.SuspendCaring();
            Begin(player, isPreview: true);
        }

        /// <summary>確認をやめて、効果を外し、プレイヤーの操作と世話時間を戻す。</summary>
        public void StopPreview()
        {
            if (!IsPreview) return;

            EndEffects();
            IsPreview = false;

            if (_locomotion != null)
            {
                _locomotion.CanMove = true;
                _locomotion.CanLook = true;
            }
            if (_playerInput != null) _playerInput.ActivateInput();
            if (_stunReceiver != null) _stunReceiver.UnlockRecovery();

            GameStateMachine.ResumeCaring();
        }

        // ---------------- 共通 ----------------

        private void Begin(PlayerStats player, bool isPreview)
        {
            if (IsPlaying || player == null) return;

            Transform eye = PlayerEyePoint.Find(player);
            if (eye == null)
            {
                Debug.LogError($"[{name}] プレイヤーに {PlayerEyePoint.Tag} タグの視点基準が無いため、" +
                               "気を失う演出のカメラ位置を決められない。プレイヤーの原点から見る。", this);
                eye = player.transform;
            }

            IsPlaying = true;
            IsPreview = isPreview;
            Time = 0f;
            IsPaused = false;
            PlaybackSpeed = 1f;

            FreezePlayerForFaint(player);
            _eyelids.Begin();
            _screenBlur.Begin();
            _audioMuffle.Begin();
            Evaluate();
        }

        /// <summary>
        /// 入力を止め、一人称へ戻し、スタン中なら回復できないようにする。
        /// スタンの解除は StopPreview で行う（本番はゲームオーバー後にシーンを読み直すので不要）。
        /// </summary>
        private void FreezePlayerForFaint(PlayerStats player)
        {
            _stunReceiver = player.GetComponent<PlayerStunReceiver>();
            if (_stunReceiver != null) _stunReceiver.LockRecovery();

            var cameraController = player.GetComponent<PlayerCameraController>();
            if (cameraController != null) cameraController.ReturnToFirstPerson();

            _locomotion = player.GetComponent<PlayerLocomotion>();
            if (_locomotion != null)
            {
                _locomotion.CanMove = false;
                _locomotion.CanLook = false;
            }

            _playerInput = player.GetComponent<PlayerInput>();
            if (_playerInput != null) _playerInput.DeactivateInput();

            // 入力を止めても、止める直前の移動・視点の入力値は残るため消しておく
            var receiver = player.GetComponent<PlayerInputReceiver>();
            if (receiver != null)
            {
                receiver.MoveInput(Vector2.zero);
                receiver.LookInput(Vector2.zero);
            }
        }

        private void Update()
        {
            if (!IsPlaying) return;

            if (!IsPaused) Advance(UnityEngine.Time.deltaTime * PlaybackSpeed);
            Evaluate();
        }

        private void Advance(float deltaTime)
        {
            Time += deltaTime;
            if (Time < Length) return;

            Time = IsPreview && _previewLoop ? 0f : Length;
        }

        /// <summary>今の時刻の値をカーブから読み、各部品へ渡す。止めている間も毎フレーム呼び、Inspector の変更をすぐ反映する。</summary>
        private void Evaluate()
        {
            float effectTime = Mathf.Max(0f, Time - _effectStartDelay);
            float progress = Mathf.Clamp01(effectTime / _effectDuration);
            float blur = Mathf.Clamp01(EvaluateStretched(_blurCurve, progress));
            _eyelids.Apply(Mathf.Clamp01(EvaluateStretched(_eyelidOpennessCurve, progress)));
            _screenBlur.Apply(blur);
            _audioMuffle.Apply(blur);
        }

        /// <summary>カーブの最後のキーを演出の終わり（progress=1）に合わせて読む。</summary>
        private static float EvaluateStretched(AnimationCurve curve, float progress)
        {
            if (curve.length == 0) return 0f;
            return curve.Evaluate(progress * curve[curve.length - 1].time);
        }
    }
}
