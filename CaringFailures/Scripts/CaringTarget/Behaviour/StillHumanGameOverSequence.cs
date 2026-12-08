using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 不満度Maxで捕まえたプレイヤーを、掴んで持ち上げ、突き刺して殺すゲームオーバー演出。
    /// StillHuman のルート（Animator と同じオブジェクト）に付ける。
    ///
    /// 演出は1本のアニメーション（Animator の GameOver ステート）の中に
    ///   1. 掴んでプレイヤーに叫ぶ  2. 突き刺し行動開始  3. 突き刺し
    /// の3つが入っている。区切りの時刻は、クリップに置いたアニメーションイベント
    ///   GameOver_Scream / GameOver_PierceStart / GameOver_Pierced
    /// の時刻を起動時に読み取って使う（タイミングの定義元はクリップのイベントだけ）。
    ///
    /// 【時間で駆動する】
    /// アニメーションは Animator に任せて流すのではなく、こちらが経過時間を持ち、毎フレームその時刻の姿勢を指定する。
    /// カメラ（GameOverCameraDirector）も同じ経過時間から絵を作る。これにより、演出を一時停止・巻き戻し・
    /// コマ送り・ループして、止めたまま Inspector の値を変えて見え方を確かめられる（デバッグパネルから操作する）。
    ///
    /// 突き刺さった時刻を過ぎたら即座に暗転し、後から入れる音を聞かせる間を置いてからプレイヤーを殺す。
    /// ゲームオーバーの確定（セーブ削除・時間停止・画面の表示）は、体力0を受けた GameOverHandler が行う。
    /// </summary>
    [RequireComponent(typeof(StillHumanBehaviour))]
    [RequireComponent(typeof(StillHumanVisuals))]
    [RequireComponent(typeof(GameOverCameraDirector))]
    public class StillHumanGameOverSequence : MonoBehaviour, IScrubbablePerformance
    {
        public const string ScreamEventName = "GameOver_Scream";
        public const string PierceStartEventName = "GameOver_PierceStart";
        public const string PiercedEventName = "GameOver_Pierced";

        // 未設定のときに探すボーン名。モデルのボーン構成が変わったら Inspector で直接指定すること
        private const string DefaultHoldBoneName = "Hand.L";
        private const string DefaultFaceBoneName = "Head";
        private const string DefaultNeedleBoneName = "Extra bone.R";

        /// <summary>首でプレイヤーを追い続けるため、毎フレーム延長する注視時間（秒）</summary>
        private const float LookRefreshDuration = 0.5f;

        [Header("アニメーション")]
        [Tooltip("Animator（Base Layer）の演出用ステートの名前")]
        [SerializeField] private string _stateName = "GameOver";

        [Header("掴む位置・見る先")]
        [Tooltip("掴んだプレイヤーの体の中心を置く位置。掴む手のボーンの子に空のオブジェクトを作って指定する。" +
                 "未設定なら左手（" + DefaultHoldBoneName + "）そのものを使う")]
        [SerializeField] private Transform _holdPoint;

        [Tooltip("叫ぶフェーズでカメラが見る先（顔）。未設定なら " + DefaultFaceBoneName + " ボーン")]
        [SerializeField] private Transform _faceTarget;

        [Tooltip("突き刺し開始でカメラを寄せる先（右腕の針）。未設定なら " + DefaultNeedleBoneName + " ボーン")]
        [SerializeField] private Transform _needleTarget;

        [Header("タイミング")]
        [Tooltip("捕まえてから、掴む位置まで持ち上げきるまでの時間（秒）")]
        [SerializeField] private float _liftDuration = 0.35f;

        [Tooltip("暗転してからゲームオーバー画面を出し始めるまでの時間（秒）。後から入れる音を聞かせる間")]
        [SerializeField] private float _delayBeforeGameOverScreen = 2.5f;

        [Header("音")]
        [Tooltip("プレイヤーを捕まえて演出が始まった瞬間の音")]
        [SerializeField] private SoundCue _caughtSound;

        [Tooltip("突き刺さって暗転した瞬間の音。鳴り終わるまではゲームオーバー画面を出さない")]
        [SerializeField] private SoundCue _blackoutSound;

        [Header("確認用（デバッグパネルからも切り替えられる）")]
        [Tooltip("オンにすると、突き刺さっても暗転・ゲームオーバーにしない。演出の見え方を確認するためのもの。" +
                 "確認が終わったら必ずオフに戻すこと")]
        [SerializeField] private bool _previewWithoutGameOver;

        [Tooltip("確認中、最後まで再生したら最初に戻ってくり返す")]
        [SerializeField] private bool _previewLoop = true;

        private StillHumanBehaviour _behaviour;
        private StillHumanVisuals _visuals;
        private GameOverCameraDirector _cameraDirector;
        private int _stateHash;

        private PlayerStats _player;
        private CapsuleCollider _playerCapsule;
        private Vector3 _liftStartPosition;
        private Quaternion _liftStartRotation;
        private bool _hasPierced;

        /// <summary>
        /// Animator ウィンドウで GameOver ステートに設定された再生速度（Speed × Multiplier）。読み取るまでは負の値。
        /// 演出の最初だけ Animator を普通に再生して読み取り、その後は Animator を止めてこの速さで時間を進める
        /// </summary>
        private float _stateSpeed = -1f;

        /// <summary>再生速度を読み取れないまま待った時間（秒）</summary>
        private float _stateSpeedWait;

        /// <summary>
        /// 再生速度を読み取れるまで待つ上限（秒）。ステートの名前が違うなどで読み取れなくても、演出を止めないため
        /// </summary>
        private const float StateSpeedReadTimeout = 0.5f;

        /// <summary>演出中か</summary>
        public bool IsPlaying => _player != null;

        // ---------------- 経過時間（確認用の操作口） ----------------

        /// <summary>演出の経過時間（秒）</summary>
        public float Time { get; private set; }

        /// <summary>演出（クリップ）の長さ（秒）</summary>
        public float Length { get; private set; }

        public float ScreamTime { get; private set; }
        public float PierceStartTime { get; private set; }
        public float PiercedTime { get; private set; }

        /// <summary>止めているか。止めている間も姿勢とカメラは毎フレーム作り直すので、Inspector の変更がすぐ見える</summary>
        public bool IsPaused { get; set; }

        /// <summary>再生速度（1＝等速）</summary>
        public float PlaybackSpeed { get; set; } = 1f;

        public bool PreviewWithoutGameOver
        {
            get => _previewWithoutGameOver;
            set => _previewWithoutGameOver = value;
        }

        public bool PreviewLoop
        {
            get => _previewLoop;
            set => _previewLoop = value;
        }

        public string PhaseName
        {
            get
            {
                if (Time >= PiercedTime) return "突き刺し後";
                if (Time >= PierceStartTime) return "2. 突き刺し行動";
                if (Time >= ScreamTime) return "1. 叫び";
                return "掴む";
            }
        }

        public IReadOnlyList<(string Label, float Time)> Markers => new[]
        {
            ("叫び", ScreamTime), ("突き刺し開始", PierceStartTime), ("突き刺し", PiercedTime),
        };

        /// <summary>指定した時刻へ移動する。突き刺さった時刻を飛び越えても暗転はしない（確認用）。</summary>
        public void Seek(float time)
        {
            Time = Mathf.Clamp(time, 0f, Length);
            _hasPierced = Time >= PiercedTime;
        }

        // ---------------- 開始 ----------------

        private void OnDestroy() => GamePause.RemoveBlocker(this);

        private void Awake()
        {
            _behaviour = GetComponent<StillHumanBehaviour>();
            _visuals = GetComponent<StillHumanVisuals>();
            _cameraDirector = GetComponent<GameOverCameraDirector>();
            _stateHash = Animator.StringToHash(_stateName);

            if (_holdPoint == null) _holdPoint = FindBone(DefaultHoldBoneName, "掴む位置");
            if (_faceTarget == null) _faceTarget = FindBone(DefaultFaceBoneName, "叫ぶフェーズで見る顔");
            if (_needleTarget == null) _needleTarget = FindBone(DefaultNeedleBoneName, "右腕の針");
        }

        /// <summary>捕まえたプレイヤーで演出を始める。</summary>
        public void Begin(PlayerStats player)
        {
            if (IsPlaying || player == null) return;
            if (!ResolveTimeline()) return;

            _player = player;
            _playerCapsule = player.GetComponent<CapsuleCollider>();
            _hasPierced = false;
            Time = 0f;
            IsPaused = false;
            _stateSpeed = -1f;
            _stateSpeedWait = 0f;

            HoldPlayer();
            WorldSoundPlayer.Play(_caughtSound, transform.position, this);

            // 演出中はポーズを開けなくする。暗転後の待ちは時間の停止を無視して進むため、
            // ポーズ画面の裏でゲームオーバーになってしまう
            GamePause.AddBlocker(this);

            // 演出の絵を、撫でる・状態異常の表情などで書き換えられないようロックする
            _behaviour.Visuals.LockForPerformance();
            // 掴んだ相手を首で追い続ける。顔の前に持ち上げるので、普段の角度・距離の制限は外す
            _behaviour.SetIgnoreLookRestrictions(true);

            // ステートの再生速度を読み取るため、最初だけ Animator を止めずに頭から再生する（Update で読み取る）
            _visuals.PlayPerformanceState(_stateHash);

            Transform eye = PlayerEyePoint.Find(player);
            if (eye == null)
            {
                Debug.LogError($"[{name}] プレイヤーに {PlayerEyePoint.Tag} タグの視点基準が無いため、" +
                               "演出カメラの位置を決められない。プレイヤーの原点から見る。", this);
                eye = player.transform;
            }
            _cameraDirector.Begin(eye, _faceTarget, _needleTarget);
        }

        /// <summary>
        /// クリップと、区切りの時刻（イベントの時刻）を読み取る。
        /// </summary>
        private bool ResolveTimeline()
        {
            AnimationClip clip = _visuals.FindClipWithEvent(PiercedEventName);
            if (clip == null)
            {
                Debug.LogError($"[{name}] Animator に {PiercedEventName} イベントを持つクリップが無いため、" +
                               "ゲームオーバー演出を再生できない。GameOver ステートとクリップのイベントを確認すること。", this);
                return false;
            }

            Length = clip.length;
            ScreamTime = 0f;
            PierceStartTime = PiercedTime = Length;

            bool hasScream = false, hasPierceStart = false;
            foreach (AnimationEvent clipEvent in clip.events)
            {
                switch (clipEvent.functionName)
                {
                    case ScreamEventName: ScreamTime = clipEvent.time; hasScream = true; break;
                    case PierceStartEventName: PierceStartTime = clipEvent.time; hasPierceStart = true; break;
                    case PiercedEventName: PiercedTime = clipEvent.time; break;
                }
            }

            if (!hasScream) Debug.LogError($"[{name}] {clip.name} に {ScreamEventName} イベントが無い。叫びの揺れは最初から始める。", this);
            if (!hasPierceStart) Debug.LogError($"[{name}] {clip.name} に {PierceStartEventName} イベントが無い。針へ視線を寄せない。", this);
            return true;
        }

        /// <summary>
        /// プレイヤーを動けなくする。スタン中に捕まった場合は、スタンの回復で操作が戻らないよう先に打ち切る。
        /// </summary>
        private void HoldPlayer()
        {
            var stun = _player.GetComponent<PlayerStunReceiver>();
            if (stun != null) stun.CancelStun();

            var locomotion = _player.GetComponent<PlayerLocomotion>();
            if (locomotion != null) locomotion.BeginBeingHeld();

            _liftStartPosition = _player.transform.position;
            _liftStartRotation = _player.transform.rotation;
        }

        /// <summary>
        /// 時間を進めて、その時刻の姿勢を Animator に指定する。
        /// アニメーションの評価（Update と LateUpdate の間）より前に済ませるため Update で行う。
        /// </summary>
        private void Update()
        {
            if (!IsPlaying) return;

            // ステートの再生速度を読み取るまでは、Animator に普通に再生させたまま待つ（時刻は進めない）
            if (!ResolveStateSpeed()) return;

            // 時刻はクリップの時間で数える（イベントの時刻と揃えるため）。Animator ウィンドウのステートの Speed もここで掛ける
            if (!IsPaused) Advance(UnityEngine.Time.deltaTime * PlaybackSpeed * _stateSpeed);

            float normalized = Length > 0f ? Mathf.Clamp01(Time / Length) : 0f;
            _visuals.PosePerformanceStateAt(_stateHash, Mathf.Min(normalized, 0.9999f));
            _behaviour.LookAtPlayer(LookRefreshDuration, lockTarget: true);
        }

        /// <summary>アニメーションで動いた手に合わせてプレイヤーを置き、その位置からカメラの絵を作る。</summary>
        private void LateUpdate()
        {
            if (!IsPlaying) return;

            if (_holdPoint != null)
            {
                GetHeldPose(out Vector3 position, out Quaternion rotation);
                float lift = _liftDuration > 0f ? Mathf.SmoothStep(0f, 1f, Time / _liftDuration) : 1f;
                _player.transform.SetPositionAndRotation(
                    Vector3.Lerp(_liftStartPosition, position, lift),
                    Quaternion.Slerp(_liftStartRotation, rotation, lift));
            }

            _cameraDirector.Evaluate(Time, ScreamTime, PierceStartTime);
        }

        /// <summary>
        /// GameOver ステートの再生速度を読み取る（読み取り済みなら何もしない）。読み取れたら true。
        /// Animator が GameOver ステートを普通に再生している間に読むので、Animator を止めた影響を受けない。
        /// 読み取れないまま上限を過ぎたら、等速として進める（演出が止まって進行不能になるのを防ぐ）。
        /// </summary>
        private bool ResolveStateSpeed()
        {
            if (_stateSpeed >= 0f) return true;

            if (_visuals.TryGetPlayingStateSpeed(_stateHash, out float speed))
            {
                _stateSpeed = Mathf.Max(0f, speed);
                if (_stateSpeed <= 0f)
                    Debug.LogError($"[{name}] {_stateName} ステートの Speed が 0 のため、演出が進まない。Animator で Speed を確認すること。", this);
                return true;
            }

            _stateSpeedWait += UnityEngine.Time.deltaTime;
            if (_stateSpeedWait < StateSpeedReadTimeout) return false;

            Debug.LogError($"[{name}] Animator の Base Layer に {_stateName} ステートが再生されないため、再生速度を読めない。" +
                           "等速で進める。State Name と Animator のステート名を確認すること。", this);
            _stateSpeed = 1f;
            return true;
        }

        private void Advance(float deltaTime)
        {
            float previous = Time;
            Time += deltaTime;

            if (!_hasPierced && previous < PiercedTime && Time >= PiercedTime) OnPierced();

            if (Time < Length) return;

            if (_previewWithoutGameOver && _previewLoop)
            {
                Time = 0f;
                _hasPierced = false;
            }
            else
            {
                Time = Length;
            }
        }

        /// <summary>
        /// 掴まれている間のプレイヤーの姿勢。体の中心を掴む位置に置き、化け物の方を向かせる。
        /// </summary>
        private void GetHeldPose(out Vector3 position, out Quaternion rotation)
        {
            Vector3 toMonster = transform.position - _holdPoint.position;
            toMonster.y = 0f;
            rotation = toMonster.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toMonster.normalized, Vector3.up)
                : _player.transform.rotation;

            Vector3 centerOffset = _playerCapsule != null
                ? Vector3.Scale(_playerCapsule.center, _player.transform.localScale)
                : Vector3.zero;
            position = _holdPoint.position - rotation * centerOffset;
        }

        // ---------------- 突き刺さった後 ----------------

        private void OnPierced()
        {
            _hasPierced = true;

            if (_previewWithoutGameOver)
            {
                Debug.Log($"[{name}] 確認用の設定（Preview Without Game Over）が有効なため、暗転・ゲームオーバーにしない。", this);
                return;
            }

            FinishAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>
        /// 即座に暗転し、音を聞かせる間を置いてからプレイヤーを殺す。
        /// 殺すと GameOverHandler がゲームオーバーを確定し、GameOverScreen がフェードインで表示する。
        /// 待つ間も時間は止めない（後から入れる音が鳴り続けるように。暗転しているので画面には何も映らない）。
        /// </summary>
        private async UniTaskVoid FinishAsync(CancellationToken ct)
        {
            if (ScreenFader.Instance != null) ScreenFader.Instance.CutToBlack();
            else Debug.LogError($"[{name}] ScreenFader が無いため、突き刺さった瞬間に暗転できない。", this);

            // プレイヤーを殺すとゲームオーバーの確定で音が止まる（WorldFreeze）。暗転の音を途中で切らないよう、鳴り終わるまでは待つ
            float blackoutLength = WorldSoundPlayer.Play(_blackoutSound, transform.position, this);
            float wait = Mathf.Max(_delayBeforeGameOverScreen, blackoutLength);
            await UniTask.Delay(TimeSpan.FromSeconds(wait), ignoreTimeScale: true, cancellationToken: ct);

            _player.Kill();
        }

        // ---------------- アニメーションイベントの受け口 ----------------
        // 演出はイベントの「時刻」だけを使い、時間で駆動している（Animator の再生は止めている）ため、
        // 通常これらは呼ばれない。クリップにイベントがある以上、受け手が無いと Unity がエラーを出すので置いておく。

        public void GameOver_Scream() { }
        public void GameOver_PierceStart() { }
        public void GameOver_Pierced() { }

        private Transform FindBone(string boneName, string purpose)
        {
            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == boneName) return child;
            }

            Debug.LogError($"[{name}] {purpose}のボーン「{boneName}」が見つからない。Inspector で直接指定すること。", this);
            return null;
        }

        private void OnValidate()
        {
            _liftDuration = Mathf.Max(0f, _liftDuration);
            _delayBeforeGameOverScreen = Mathf.Max(0f, _delayBeforeGameOverScreen);
        }
    }
}
