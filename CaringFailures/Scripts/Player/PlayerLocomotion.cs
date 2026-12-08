using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーの移動・接地判定・ジャンプ／重力を担当する。
    /// 視点操作（カメラのピッチ／ヨーと一人称時の本体ヨー回転）は PlayerCameraController が持つ。
    ///
    /// コライダーに CapsuleCollider を使うのは、平らな底面と鋭い底辺を持つ BoxCollider だと
    /// 床タイルの継ぎ目に真横から当たって接触法線が水平になり、Move() の速度代入が
    /// ソルバに打ち消されて動けなくなるため。丸い底面なら継ぎ目の微小な段差を乗り越えられる。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class PlayerLocomotion : MonoBehaviour
    {
        public bool CanMove = true;

        /// <summary>
        /// 移動を止めている理由（呼び出し元）。CanMove を直接 true へ戻すと、他の仕組み（気絶演出など）が
        /// 止めていた移動まで戻してしまうため、止める・戻すを対で行う仕組みはこちらを使う。
        /// </summary>
        private readonly HashSet<object> _moveBlockers = new HashSet<object>();

        /// <summary>今、移動できるか（CanMove と、理由ごとの移動停止の両方を見る）。</summary>
        public bool CanMoveNow => CanMove && _moveBlockers.Count == 0;

        /// <summary>移動を止める。必ず同じ owner で UnblockMove と対で呼ぶこと。</summary>
        public void BlockMove(object owner) => _moveBlockers.Add(owner);

        /// <summary>BlockMove で止めた移動を戻す。他の理由で止まっていれば、それが解けるまで動けない。</summary>
        public void UnblockMove(object owner) => _moveBlockers.Remove(owner);

        /// <summary>
        /// 視点を動かせるか。移動不可とは別に扱う。
        /// 掴まれている間は移動だけを封じ、何をされているか見えるよう視点は残す
        /// （仕様書でも「移動不可」であって視線まで奪うとは書かれていない）。
        /// </summary>
        public bool CanLook = true;

        /// <summary>
        /// 移動入力を解釈する基準の向き（ヨー, 度）。null の間は本体の向き基準（一人称）。
        /// 三人称でカメラ基準に動かすため、PlayerCameraController が物理ステップごとに設定する。
        /// </summary>
        public float? MoveReferenceYaw { get; set; }

        /// <summary>ダッシュの速さへの倍率（カフェイン等のバフ用）。歩く速さには掛けない</summary>
        public float SprintSpeedMultiplier { get; set; } = 1.0f;

        [Header("Player")]
        public float MoveSpeed = 4.0f;
        public float SprintSpeed = 6.0f;
        public float SpeedChangeRate = 10.0f;

        [Space(10)]
        public float JumpHeight = 1.2f;

        [Space(10)]
        public float JumpTimeout = 0.1f;
        public float FallTimeout = 0.15f;

        [Header("Player Grounded")]
        public bool Grounded = true;
        [Tooltip("接地判定球をカプセル下端からどれだけずらすか。負の値で下方向へ広げる")]
        public float GroundedOffset = -0.14f;
        public LayerMask GroundLayers;

        [Header("脱力（スタン）")]
        [Tooltip("脱力中の体の摩擦。0だと倒れたまま床を滑り続け、大きいほど転がってすぐ止まる")]
        [SerializeField] private float _limpFriction = 0.6f;

        [Tooltip("脱力中の体の跳ね返り。大きいほど床や壁で弾む")]
        [SerializeField] private float _limpBounciness = 0.1f;

        [Tooltip("脱力中の回転の減衰。小さいほどいつまでも転がる")]
        [SerializeField] private float _limpAngularDamping = 0.5f;

        [Tooltip("体の速さがこれ（m/s）を下回ったら、転がりが落ち着いたとみなして起き上がる")]
        [SerializeField] private float _settleSpeed = 0.3f;

        [Tooltip("転がりが落ち着くのを待つ上限（秒）。坂などで止まらなくても、これを過ぎたら起き上がる")]
        [SerializeField] private float _settleTimeout = 1.5f;

        [Tooltip("倒れた姿勢から立ち上がるまでの時間（秒）")]
        [SerializeField] private float _standUpDuration = 0.4f;

        /// <summary>立っている間の回転ロック。X/Z（転倒）だけ止め、Y（ヨー）は視点操作のために開ける</summary>
        private const RigidbodyConstraints UprightConstraints =
            RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        /// <summary>
        /// 立っている間の慣性（回りにくさ）。
        /// 立っている間の向きは視点操作だけが決める。ヨーは視点操作のために開けてあるので、
        /// 普通の慣性のままだと、物や化け物に押された力でヨーが回り、視点ごと振り回される。
        /// 慣性を極端に大きくして、ぶつかられても回らないようにする（視点操作の MoveRotation は慣性に関係なく効く）。
        /// 脱力中は本来の慣性に戻し、転がりを物理に任せる。
        /// </summary>
        private static readonly Vector3 UprightInertiaTensor = Vector3.one * 1e6f;

        /// <summary>起き上がるときに足元の床を探す距離（m）。体の中心から下へ</summary>
        private const float StandUpGroundProbeDistance = 3f;

        private PhysicsMaterial _frictionlessMaterial;
        private PhysicsMaterial _limpMaterial;
        private float _uprightAngularDamping;

        /// <summary>跳んだ瞬間。音など見た目・聞こえ方の反応用</summary>
        public event Action Jumped;

        /// <summary>空中から着地した瞬間。引数は空中での最大の落下速度（m/s）。小さな段差での着地と区別するため</summary>
        public event Action<float> Landed;

        private bool _wasGrounded = true;
        private float _peakFallSpeed;

        private float _speed;
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;

        private Rigidbody _rigidbody;
        private CapsuleCollider _capsule;
        private PlayerInputReceiver _input;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            _input = GetComponent<PlayerInputReceiver>();
            _uprightAngularDamping = _rigidbody.angularDamping;

            // 物理挙動の設定：X/Z回転（転倒）だけロックする。Y（ヨー）はロックしない。
            // ヨーは PlayerCameraController が Rigidbody.MoveRotation で回すため、
            // freezeRotation = true（全軸ロック）にするとヨーの物理適用そのものが
            // constraintで無効化されてしまう。
            //
            // Interpolate も有効にする。位置移動はFixedUpdateでのみ更新されるため、
            // Noneのままだと物理ステップの合間の描画フレームで位置が据え置きになり、
            // 移動中にカメラ・手・アイテムがガクつく。
            // 以前はヨー回転をtransform.Rotateで直接書き込んでおりInterpolationと競合したため
            // Noneにしていたが、MoveRotation経由に変更したことで競合しなくなった
            // （回転もRigidbody側の状態として扱われ、補間バッファと矛盾しなくなるため）。
            _frictionlessMaterial = CreateFrictionlessMaterial();
            _limpMaterial = CreateLimpMaterial(_limpFriction, _limpBounciness);

            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;
            ApplyUprightPhysics();

            _jumpTimeoutDelta = JumpTimeout;
            _fallTimeoutDelta = FallTimeout;
        }

        /// <summary>
        /// キャラクター側の摩擦をゼロにした物理マテリアルを生成する。
        /// Move() が水平速度を直接代入するため摩擦は不要で、床や壁の摩擦と合成されると
        /// タイルの継ぎ目や壁際で張り付く原因になる。Minimum 合成で相手の摩擦も無効化する。
        /// </summary>
        private static PhysicsMaterial CreateFrictionlessMaterial()
        {
            return new PhysicsMaterial("PlayerFrictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
        }

        /// <summary>
        /// 脱力中の摩擦・反発。0摩擦のままだと倒れたまま床を滑り続け、転がって止まる動きにならない。
        /// 相手の摩擦も効かせるため Average 合成にする。
        /// </summary>
        private static PhysicsMaterial CreateLimpMaterial(float friction, float bounciness)
        {
            return new PhysicsMaterial("PlayerLimp")
            {
                dynamicFriction = friction,
                staticFriction = friction,
                frictionCombine = PhysicsMaterialCombine.Average,
                bounciness = bounciness,
                bounceCombine = PhysicsMaterialCombine.Average,
            };
        }

        private void FixedUpdate()
        {
            // 脱力中は体を物理に預け、掴まれている間は掴んでいる側に預ける。どちらも移動処理は一切しない
            if (IsLimp || IsHeld) 
            {
                _input.jump = false;
                return;
            }
            GroundedCheck();
            JumpAndGravity();
            Move();
        }

        // ---------------- 脱力（スタン） ----------------

        /// <summary>
        /// 脱力しているか。脱力中は回転のロックを外し、吹き飛び・転倒・転がりをすべて物理（重力と衝突）に任せる。
        /// </summary>
        public bool IsLimp { get; private set; }

        /// <summary>
        /// 脱力させる。入力の停止（CanMove / CanLook）は呼び出し側が行う。
        /// </summary>
        public void BeginLimp()
        {
            if (IsLimp) return;

            IsLimp = true;
            _rigidbody.isKinematic = false;
            _rigidbody.constraints = RigidbodyConstraints.None;
            _rigidbody.ResetInertiaTensor();
            _rigidbody.angularDamping = _limpAngularDamping;
            _capsule.sharedMaterial = _limpMaterial;
        }

        /// <summary>立った状態の物理設定（回転ロック・慣性・回転の減衰・摩擦ゼロ）にする</summary>
        private void ApplyUprightPhysics()
        {
            _rigidbody.constraints = UprightConstraints;
            _rigidbody.inertiaTensor = UprightInertiaTensor;
            _rigidbody.angularDamping = _uprightAngularDamping;
            _capsule.sharedMaterial = _frictionlessMaterial;
        }

        /// <summary>
        /// 脱力を解き、起き上がらせる。
        /// 転がっている途中や空中で起こすと宙に浮いた姿勢から立つことになるため、
        /// 体の動きが落ち着く（または待ちきれなくなる）まで待ってから、
        /// 今の向きを保ったまま足元の床の上へ立たせる。
        /// </summary>
        public async UniTask EndLimpAsync(CancellationToken ct)
        {
            if (!IsLimp) return;

            await WaitUntilSettledAsync(ct);
            await StandUpAsync(ct);

            _rigidbody.isKinematic = false;
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            ApplyUprightPhysics();
            IsLimp = false;
        }

        /// <summary>
        /// 起き上がりを経ずに、その場で脱力を解く（物理の設定だけを立った状態へ戻す）。
        /// 化け物に捕まって持ち上げられるときのように、すぐ別の扱いへ移る場合に使う。
        /// </summary>
        public void ExitLimpImmediately()
        {
            if (!IsLimp) return;

            // 起き上がりの途中（キネマティック）で打ち切られた場合も、物理へ戻す
            _rigidbody.isKinematic = false;
            _rigidbody.angularVelocity = Vector3.zero;
            ApplyUprightPhysics();
            IsLimp = false;
        }

        /// <summary>
        /// 化け物に掴まれて持ち上げられた状態にする。移動・視点・物理をすべて止め、
        /// 位置と向きは掴んでいる側が毎フレーム transform へ直接書き込む。
        /// 補間を切るのは、物理側が古い姿勢を書き戻して手からずれていくのを防ぐため。
        /// </summary>
        public void BeginBeingHeld()
        {
            ExitLimpImmediately();

            CanMove = false;
            CanLook = false;
            IsHeld = true;
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            _rigidbody.isKinematic = true;
            _rigidbody.interpolation = RigidbodyInterpolation.None;
            _rigidbody.detectCollisions = false;
        }

        /// <summary>化け物に掴まれて持ち上げられているか</summary>
        public bool IsHeld { get; private set; }

        private async UniTask WaitUntilSettledAsync(CancellationToken ct)
        {
            float waited = 0f;
            float settleSpeedSqr = _settleSpeed * _settleSpeed;

            while (waited < _settleTimeout && _rigidbody.linearVelocity.sqrMagnitude > settleSpeedSqr)
            {
                await UniTask.WaitForFixedUpdate(ct);
                waited += Time.fixedDeltaTime;
            }
        }

        /// <summary>
        /// 倒れた姿勢から、立った姿勢へ補間する。
        /// 物理のままだと起き上がる途中で床に押し返されて暴れるため、その間だけキネマティックにする。
        /// </summary>
        private async UniTask StandUpAsync(CancellationToken ct)
        {
            Vector3 fromPosition = _rigidbody.position;
            Quaternion fromRotation = _rigidbody.rotation;
            GetStandingPose(out Vector3 toPosition, out Quaternion toRotation);

            _rigidbody.isKinematic = true;

            float elapsed = 0f;
            while (elapsed < _standUpDuration)
            {
                await UniTask.WaitForFixedUpdate(ct);
                elapsed += Time.fixedDeltaTime;

                float t = Mathf.SmoothStep(0f, 1f, elapsed / _standUpDuration);
                _rigidbody.MovePosition(Vector3.Lerp(fromPosition, toPosition, t));
                _rigidbody.MoveRotation(Quaternion.Slerp(fromRotation, toRotation, t));
            }

            _rigidbody.position = toPosition;
            _rigidbody.rotation = toRotation;
        }

        /// <summary>
        /// 起き上がった後の姿勢。体の中心の真下の床に足を置き、倒れていた向きのまま正面を決める。
        /// </summary>
        private void GetStandingPose(out Vector3 position, out Quaternion rotation)
        {
            Vector3 center = transform.TransformPoint(_capsule.center);

            // 仰向け・うつ伏せでは体の正面が真上・真下を向いて水平成分が無いので、頭の向きを正面にする
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);

            Vector3 scale = transform.localScale;
            float halfHeight = _capsule.height * 0.5f * scale.y;

            float footY = center.y - halfHeight;
            if (Physics.Raycast(center, Vector3.down, out RaycastHit hit, StandUpGroundProbeDistance,
                    GroundLayers, QueryTriggerInteraction.Ignore))
            {
                footY = hit.point.y;
            }

            // 立った姿勢でカプセルの下端が床に接する位置へ、ルートを置く
            Vector3 standingCenter = new Vector3(center.x, footY + halfHeight, center.z);
            position = standingCenter - rotation * Vector3.Scale(_capsule.center, scale);
        }

        private void GroundedCheck()
        {
            Vector3 center = transform.TransformPoint(_capsule.center);
            float radius = _capsule.radius * Mathf.Max(transform.localScale.x, transform.localScale.z);
            float halfHeight = Mathf.Max(_capsule.height * 0.5f * transform.localScale.y, radius);

            // カプセル下端の球の中心を基準に、GroundedOffset の分だけ足元へ寄せて判定する
            Vector3 bottomSphere = new Vector3(
                center.x,
                center.y - halfHeight + radius + GroundedOffset,
                center.z);

            Grounded = Physics.CheckSphere(bottomSphere, radius, GroundLayers, QueryTriggerInteraction.Ignore);
            NotifyLanding();
        }

        private void NotifyLanding()
        {
            if (!Grounded)
            {
                _peakFallSpeed = Mathf.Max(_peakFallSpeed, -_rigidbody.linearVelocity.y);
            }
            else if (!_wasGrounded)
            {
                Landed?.Invoke(_peakFallSpeed);
                _peakFallSpeed = 0f;
            }

            _wasGrounded = Grounded;
        }

        private void Move()
        {
            if (!CanMoveNow)
            {
                // 移動不可（化け物に掴まれている等）の間はその場に止める。
                // 体の摩擦はゼロなので、物理に任せると直前の移動の勢いのまま床を滑り続ける。
                // 重力・ジャンプの縦の速度は残す。吹き飛ばしは KnockbackReceiver がこの後に上書きするので消えない
                _speed = 0f;
                _rigidbody.linearVelocity = new Vector3(0f, _rigidbody.linearVelocity.y, 0f);
                return;
            }

            float targetSpeed = _input.sprint ? SprintSpeed * Mathf.Max(0.1f, SprintSpeedMultiplier) : MoveSpeed;
            if (_input.move == Vector2.zero) targetSpeed = 0.0f;

            Vector3 currentVelocity = _rigidbody.linearVelocity;
            float currentHorizontalSpeed = new Vector3(currentVelocity.x, 0.0f, currentVelocity.z).magnitude;
            float speedOffset = 0.1f;
            float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

            if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
            {
                _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);
                _speed = Mathf.Round(_speed * 1000f) / 1000f;
            }
            else
            {
                _speed = targetSpeed;
            }

            Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;
            if (_input.move != Vector2.zero)
            {
                Quaternion reference = MoveReferenceYaw.HasValue ? Quaternion.Euler(0f, MoveReferenceYaw.Value, 0f) : transform.rotation;
                inputDirection = reference * Vector3.right * _input.move.x + reference * Vector3.forward * _input.move.y;
            }

            Vector3 targetVelocity = inputDirection.normalized * _speed;
            // 物理演算のY軸速度（重力・ジャンプ）は維持しつつ、水平方向のみ制御する
            _rigidbody.linearVelocity = new Vector3(targetVelocity.x, currentVelocity.y, targetVelocity.z);
        }

        private void JumpAndGravity()
        {
            if (Grounded)
            {
                if (!CanMoveNow) _input.jump = false;

                _fallTimeoutDelta = FallTimeout;

                if (CanMoveNow && _input.jump && _jumpTimeoutDelta <= 0.0f)
                {
                    // Unityの重力を使用して必要な初速を計算
                    float jumpVelocity = Mathf.Sqrt(JumpHeight * -2f * Physics.gravity.y);
                    Vector3 vel = _rigidbody.linearVelocity;
                    vel.y = jumpVelocity;
                    _rigidbody.linearVelocity = vel;
                    Jumped?.Invoke();
                }

                if (_jumpTimeoutDelta >= 0.0f) _jumpTimeoutDelta -= Time.deltaTime;
            }
            else
            {
                _jumpTimeoutDelta = JumpTimeout;
                if (_fallTimeoutDelta >= 0.0f) _fallTimeoutDelta -= Time.deltaTime;
                _input.jump = false;
            }
        }
    }
}
