using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CaringFailures
{
    /// <summary>
    /// 一人称／三人称の視点切り替えと、視点操作入力の適用を担当する。
    /// 切り替えは CinemachineCamera の Priority を入れ替え、CinemachineBrain に選ばせる。
    ///
    /// 一人称：ヨーでプレイヤー本体を回し、ピッチを一人称ターゲットへ入れる（従来の挙動）。
    /// 三人称：視点操作は三人称ピボットだけをヨー／ピッチさせるフリールック（本体は回さない）。
    ///         移動はカメラの向き基準で、本体は移動している方向へ向きを変える。
    ///         ピボットは本体の子だが、向きはワールド基準で毎フレーム書くので、本体が向きを変えてもカメラは回らない。
    ///
    /// 一人称のヨー回転は Rigidbody.MoveRotation で適用する。transform.Rotate を直接呼ぶと、
    /// Rigidbody の Interpolation（PlayerLocomotion側でON。移動中に手/アイテムがガクつくのを防ぐ）と
    /// 競合して視点そのものがガクつくため。入力は毎フレーム（Update）受け取って蓄積し、
    /// 実際の適用は物理ステップに合わせて FixedUpdate で行う。
    /// [DefaultExecutionOrder(-1)] は、この FixedUpdate が PlayerLocomotion.FixedUpdate
    /// （transform.forward/right を移動方向に使う）より必ず先に走るようにするため。
    /// 順序が逆だと、回転が1物理ステップ遅れて移動方向に反映される。
    /// </summary>
    [DefaultExecutionOrder(-1)]
    [RequireComponent(typeof(PlayerInput))]
    [RequireComponent(typeof(PlayerInputReceiver))]
    [RequireComponent(typeof(PlayerLocomotion))]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class PlayerCameraController : MonoBehaviour
    {
        public enum ViewMode { FirstPerson, ThirdPerson }

        [Header("入力")]
        [Tooltip("一人称／三人称を切り替えるキー")]
        [SerializeField] private Key _toggleKey = Key.F5;
        [SerializeField] private float _rotationSpeed = 1.0f;

        [Header("一人称")]
        [Tooltip("ピッチを適用する一人称カメラの追従先（FPSCameraRoot）")]
        [SerializeField] private Transform _firstPersonTarget;
        [SerializeField] private CinemachineCamera _firstPersonCamera;

        [Header("三人称（無いシーンでは空でよい）")]
        [Tooltip("ヨー／ピッチを適用する三人称カメラのピボット（TPSCameraTarget の親）")]
        [SerializeField] private Transform _thirdPersonPivot;
        [Tooltip("三人称カメラ。自室など三人称カメラを置いていないシーンでは空にする（三人称への切り替えが無効になる）")]
        [SerializeField] private CinemachineCamera _thirdPersonCamera;
        [Tooltip("三人称で歩くとき、移動方向へ体が向きを変える速さ（度/秒）")]
        [SerializeField, Min(1f)] private float _thirdPersonTurnSpeed = 720f;

        [Header("ピッチ制限")]
        [SerializeField] private float _topClamp = 90.0f;
        [SerializeField] private float _bottomClamp = -90.0f;

        [Header("優先度")]
        [SerializeField] private int _activePriority = 20;
        [SerializeField] private int _inactivePriority = 0;

        public ViewMode CurrentView { get; private set; } = ViewMode.FirstPerson;

        private const float LookThreshold = 0.01f;

        private PlayerInput _playerInput;
        private PlayerInputReceiver _input;
        private PlayerLocomotion _locomotion;
        private Rigidbody _rigidbody;

        private float _firstPersonPitch;
        private float _thirdPersonPitch;
        private float _thirdPersonYaw;

        /// <summary>まだ物理へ反映していない、一人称ヨーの蓄積値（度）。FixedUpdateで消費される</summary>
        private float _pendingFirstPersonYaw;

        /// <summary>立っている間の本体の向き（ヨー, 度）。物理ステップごとに本体へ書き込む</summary>
        private float _bodyYaw;

        /// <summary>
        /// 前の物理ステップで本体の向きを手放していたか。
        /// 初期値を true にして、最初のステップでシーンに置かれた向きから始める
        /// </summary>
        private bool _wasBodyReleased = true;

        /// <summary>演出のために三人称へ切り替えている最中か</summary>
        private bool _isForcedThirdPerson;

        /// <summary>演出で切り替える前の視点。演出が終わったらここへ戻す</summary>
        private ViewMode _viewBeforeForced;

        private Vector3 _pivotLocalPositionBeforeForced;
        private float _forcedPivotHeight;

        /// <summary>
        /// 三人称に切り替えた瞬間の水平の向き（ヨー, 度）。三人称の視点操作（_thirdPersonYaw）はここからの回転として足す。
        /// 本体の回転に引きずられないよう、ピボットの向きはこれを基準にワールドで書く
        /// </summary>
        private float _thirdPersonBaseYaw;

        /// <summary>三人称カメラの水平の向き（ワールドのヨー, 度）</summary>
        private float ThirdPersonCameraYaw => _thirdPersonBaseYaw + _thirdPersonYaw;
        private CapsuleCollider _capsule;

        /// <summary>
        /// 一人称では影だけ（Shadows Only）にして隠している自分の体（Body・目など）。
        /// 起動時に影だけになっている描画を集め、三人称の間だけ普通に描く（一人称のままだと三人称で体が消える）
        /// </summary>
        private Renderer[] _hiddenInFirstPerson;

        private bool IsCurrentDeviceMouse => _playerInput.currentControlScheme == "KeyboardMouse";

        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
            _input = GetComponent<PlayerInputReceiver>();
            _locomotion = GetComponent<PlayerLocomotion>();
            _rigidbody = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            _hiddenInFirstPerson = CollectShadowsOnlyRenderers();

            Assert.IsNotNull(_firstPersonTarget, "[Camera] 一人称ターゲット（FPSCameraRoot）が未設定。");
            Assert.IsNotNull(_firstPersonCamera, "[Camera] 一人称CinemachineCameraが未設定。");

            if (!HasThirdPerson)
            {
                // 一人称と同じカメラを三人称にも入れると、一人称にした直後に三人称側の「非選択」の優先度で
                // 上書きされ、一人称カメラが最低の優先度になる。PC画面などから戻れなくなるため、三人称なしとして扱う
                Debug.Log("[Camera] 三人称カメラが無い（または一人称と同じ）ため、このシーンでは三人称へ切り替えない。", this);
            }
            else
            {
                Assert.IsNotNull(_thirdPersonPivot, "[Camera] 三人称ピボットが未設定。");
            }
        }

        /// <summary>このシーンに三人称カメラがあるか。自室など、三人称カメラを置いていないシーンもある。</summary>
        private bool HasThirdPerson => _thirdPersonCamera != null && _thirdPersonCamera != _firstPersonCamera;

        private void Start()
        {
            ApplyView(ViewMode.FirstPerson);
        }

        /// <summary>
        /// 視点入力の適用は Update で行う。Animation RiggingのRig評価は Update と LateUpdate の
        /// 間に走るため、ここでピッチまで確定させておかないと、
        /// アイテムを掴んでいる手が視点の動きに1フレーム遅れて追従することになる。
        /// </summary>
        private void Update()
        {
            HandleViewToggle();
            HandleLook();
        }

        /// <summary>
        /// 演出の間だけ三人称へ切り替える（スタン中に自分の体の様子を見せる等）。
        /// 三人称カメラが無いシーンでは何もしない。EndForcedThirdPerson で元の視点へ戻す。
        /// </summary>
        public void BeginForcedThirdPerson()
        {
            if (!HasThirdPerson || _isForcedThirdPerson) return;

            _isForcedThirdPerson = true;
            _viewBeforeForced = CurrentView;
            ApplyView(ViewMode.ThirdPerson);

            // 脱力して転がる体にピボットが付いて回ると、カメラまで一緒に回転して何も見えなくなる。
            // 向きは手動の三人称と同じく切り替えた瞬間の水平の向き基準で書く（ApplyView で控えている）。
            // 位置も体の中心からの高さを覚えておき、体の回転から切り離す
            _pivotLocalPositionBeforeForced = _thirdPersonPivot.localPosition;
            _forcedPivotHeight = _thirdPersonPivot.position.y - BodyCenter.y;
        }

        /// <summary>BeginForcedThirdPerson の前の視点へ戻す。</summary>
        public void EndForcedThirdPerson()
        {
            if (!_isForcedThirdPerson) return;

            _isForcedThirdPerson = false;
            _thirdPersonPivot.localPosition = _pivotLocalPositionBeforeForced;
            ApplyView(_viewBeforeForced);
        }

        /// <summary>
        /// 一人称へ戻す（演出による三人称も、手動で切り替えた三人称も）。
        /// 体力0で気を失う演出など、自分の目から見せる演出で使う。三人称のままだと体が描かれ、目の位置から頭の内側が見えてしまう。
        /// </summary>
        public void ReturnToFirstPerson()
        {
            EndForcedThirdPerson();
            if (CurrentView != ViewMode.FirstPerson) ApplyView(ViewMode.FirstPerson);
        }

        /// <summary>体（カプセル）の中心。補間済みの transform から取るので描画とずれない</summary>
        private Vector3 BodyCenter => transform.TransformPoint(_capsule.center);

        /// <summary>
        /// 三人称の間、ピボットの向きを体の回転から切り離してワールド基準で書く。
        /// 向きは「切り替えた瞬間の水平の向き」に、視点操作で回した分（RotateThirdPerson）を足したもの。
        /// 演出の間は位置も体の中心から置き直す（転がる体の回転に位置まで引きずられないように）。
        /// Cinemachine がカメラ位置を決める前（LateUpdate）に済ませる。
        /// </summary>
        private void LateUpdate()
        {
            if (CurrentView != ViewMode.ThirdPerson) return;

            var rotation = Quaternion.Euler(_thirdPersonPitch, ThirdPersonCameraYaw, 0f);
            if (_isForcedThirdPerson) _thirdPersonPivot.SetPositionAndRotation(BodyCenter + Vector3.up * _forcedPivotHeight, rotation);
            else _thirdPersonPivot.rotation = rotation;
        }

        private void HandleViewToggle()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard[_toggleKey].wasPressedThisFrame) return;
            if (!HasThirdPerson) return;

            // 演出で切り替えている間に手動で戻されると、演出の終わりに視点がずれる
            if (_isForcedThirdPerson) return;

            // 視点まで奪う演出（掴まれる・気を失う）の間も切り替えさせない。体が描かれて演出の絵が崩れる
            if (!_locomotion.CanLook) return;

            ApplyView(CurrentView == ViewMode.FirstPerson ? ViewMode.ThirdPerson : ViewMode.FirstPerson);
        }

        private void HandleLook()
        {
            // 視点まで奪う演出の間だけ止める。
            // 移動不可（掴まれている等）と視点不可は別物なので CanMove では判定しない。
            if (!_locomotion.CanLook) return;
            if (_input.look.sqrMagnitude < LookThreshold) return;

            float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;
            Vector2 look = _input.look * (_rotationSpeed * LookSensitivitySettings.Multiplier * deltaTimeMultiplier);

            if (CurrentView == ViewMode.FirstPerson) RotateFirstPerson(look);
            else RotateThirdPerson(look);
        }

        private void RotateFirstPerson(Vector2 look)
        {
            _firstPersonPitch = ClampAngle(_firstPersonPitch + look.y, _bottomClamp, _topClamp);
            _firstPersonTarget.localRotation = Quaternion.Euler(_firstPersonPitch, 0.0f, 0.0f);

            // ここではRigidbodyへ触れない。次のFixedUpdateでMoveRotationとしてまとめて適用する
            // （理由はクラスコメント参照）。同じ物理ステップ内で複数フレーム分の入力が
            // 溜まることがあるため加算式にしている。
            _pendingFirstPersonYaw += look.x;
        }

        /// <summary>
        /// 本体の向きを、視点操作で決めた向き（_bodyYaw）へ物理ステップごとに合わせる。
        ///
        /// 立っている間の本体の向きを決めるのは視点操作だけ。入力が無いステップでも毎回書き込み、
        /// 衝突などで少しでも向きが変わっていたら次のステップで必ず元へ戻す
        /// （回りにくさは PlayerLocomotion が慣性で抑えている。こちらはその上での保証）。
        /// 脱力中（転がりを物理に任せる）と掴まれている間（掴んでいる側が向きを書く）は手放し、
        /// 戻ってきた最初のステップで、その時点の本体の向きから再開する。
        ///
        /// PlayerLocomotion.FixedUpdate（移動方向の計算にtransform.forward/rightを使う）より
        /// 先に実行される必要がある（[DefaultExecutionOrder(-1)]で保証）。
        /// </summary>
        private void FixedUpdate()
        {
            // 手動の三人称ではカメラ基準で動かす（演出の三人称は移動できないので対象外）
            bool steerByCamera = CurrentView == ViewMode.ThirdPerson && !_isForcedThirdPerson;
            _locomotion.MoveReferenceYaw = steerByCamera ? ThirdPersonCameraYaw : (float?)null;

            if (IsBodyReleased)
            {
                _pendingFirstPersonYaw = 0f;
                _wasBodyReleased = true;
                return;
            }

            if (_wasBodyReleased)
            {
                SyncYawToBody();
                _wasBodyReleased = false;
            }

            _bodyYaw = Mathf.Repeat(_bodyYaw + _pendingFirstPersonYaw, 360f);
            _pendingFirstPersonYaw = 0f;
            if (steerByCamera) TurnBodyTowardMove();

            _rigidbody.angularVelocity = Vector3.zero;
            _rigidbody.MoveRotation(Quaternion.Euler(0f, _bodyYaw, 0f));
        }

        /// <summary>三人称で歩いている間、本体の向きを移動方向（カメラ基準の入力方向）へ回していく。</summary>
        private void TurnBodyTowardMove()
        {
            if (!_locomotion.CanMoveNow || _input.move.sqrMagnitude < LookThreshold) return;

            float targetYaw = ThirdPersonCameraYaw + Mathf.Atan2(_input.move.x, _input.move.y) * Mathf.Rad2Deg;
            _bodyYaw = Mathf.Repeat(Mathf.MoveTowardsAngle(_bodyYaw, targetYaw, _thirdPersonTurnSpeed * Time.fixedDeltaTime), 360f);
        }

        /// <summary>本体の向きを視点操作から手放しているか（脱力中・掴まれている間・起き上がりの途中）</summary>
        private bool IsBodyReleased => _locomotion.IsLimp || _locomotion.IsHeld || _rigidbody.isKinematic;

        /// <summary>
        /// 視点操作で保っている向きを、今の本体の向きに合わせ直す。
        /// 本体を瞬間移動させて向きも変えた処理（JumpscareStage 等）は、その直後に必ず呼ぶこと。
        /// 呼ばないと、次の物理ステップで瞬間移動前の向きへ戻される。
        /// </summary>
        public void SyncYawToBody()
        {
            _bodyYaw = _rigidbody.rotation.eulerAngles.y;
            _pendingFirstPersonYaw = 0f;
        }

        /// <summary>
        /// 三人称ではプレイヤー本体を回さず、カメラだけを周回させる。
        /// ピボットへの反映は LateUpdate で行う（本体の向きが変わった後にワールド基準で書くため）。
        /// </summary>
        private void RotateThirdPerson(Vector2 look)
        {
            _thirdPersonPitch = ClampAngle(_thirdPersonPitch + look.y, _bottomClamp, _topClamp);
            _thirdPersonYaw = Mathf.Repeat(_thirdPersonYaw + look.x, 360f);
        }

        private void ApplyView(ViewMode view)
        {
            CurrentView = view;
            bool isFirstPerson = view == ViewMode.FirstPerson;

            _firstPersonCamera.Priority = isFirstPerson ? _activePriority : _inactivePriority;
            if (HasThirdPerson) _thirdPersonCamera.Priority = isFirstPerson ? _inactivePriority : _activePriority;

            // 三人称へ入る時はプレイヤーの正面から始めたいので、ピボットの回転を毎回リセットする
            if (!isFirstPerson)
            {
                _thirdPersonPitch = 0.0f;
                _thirdPersonYaw = 0.0f;
                _thirdPersonPivot.localRotation = Quaternion.identity;
                _thirdPersonBaseYaw = _thirdPersonPivot.eulerAngles.y;
            }

            SetBodyVisible(!isFirstPerson);
        }

        /// <summary>起動時に影だけ（Shadows Only）になっている、自分の体の描画を集める</summary>
        private Renderer[] CollectShadowsOnlyRenderers()
        {
            var renderers = new List<Renderer>();
            foreach (Renderer bodyRenderer in GetComponentsInChildren<Renderer>(true))
            {
                if (bodyRenderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    renderers.Add(bodyRenderer);
            }
            return renderers.ToArray();
        }

        /// <summary>三人称では自分の体を普通に描き、一人称では影だけに戻す（視界を体が塞がないように）</summary>
        private void SetBodyVisible(bool visible)
        {
            var mode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            foreach (Renderer bodyRenderer in _hiddenInFirstPerson) bodyRenderer.shadowCastingMode = mode;
        }

        private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
        {
            if (lfAngle < -360f) lfAngle += 360f;
            if (lfAngle > 360f) lfAngle -= 360f;
            return Mathf.Clamp(lfAngle, lfMin, lfMax);
        }
    }
}
