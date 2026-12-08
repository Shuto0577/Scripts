using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーの手のまとめ役。外からの操作要求（拾う・置く・使う・触れる・なぞる・資料を読む・スロット切替）を受け、
    /// 両手にまたがる一連の動作（各 Sequence）を1つずつ起動する。
    /// 持っている物（実体・データ・GripPoint）と置き場所（HeldItemMount）を管理し、
    /// 左右の手（HandController）へ状態（IHandState）を渡す。動作そのものの中身は各 Sequence と各手の状態が持つ。
    ///
    /// 【基本方針：動かすのはアイテム。手はGripPointを掴みに行く】
    /// 姿勢の起点はアイテム自身であり、手はアイテムプレハブの ItemGripPoints へ毎フレーム追従する。
    /// アイテムを手ボーンの子にしないので、手→アイテム→手 という循環参照がなくなる。
    ///
    /// 【実行タイミング】
    /// 毎フレーム Update で「アイテムの姿勢 → 左右の手」の順に適用する。Rigの評価は Update と LateUpdate の間に走るため、
    /// 同じフレームのうちに手ボーンへ反映される。Sequence がアイテムの姿勢を決めたときも、
    /// その場で手の追従先だけ合わせ直す（時間は進めない）ので、どの時点で呼ばれても手が1フレーム遅れない。
    ///
    /// 動作中（IsBusy）は拾う/置く/スロット切替などの新しい要求を受け付けない。移動・カメラ操作は常に自由。
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerHands : MonoBehaviour
    {
        [Header("参照")]
        [Tooltip("視点（FPSCameraRoot等）。上下の向き（ピッチ）を Item Hold Anchor へ写す元。\n" +
                 "Item Hold Anchor / Action Pivot が未設定のときは、従来どおりこれが保持中のアイテムの親になる。\n" +
                 "実際に描画するCameraを指定してはいけない。CinemachineBrainが三人称へブレンドする際に" +
                 "そのCameraのtransformが三人称の位置まで動き、手とアイテムがそこへ飛んでしまう")]
        [SerializeField] private Transform _viewAnchor;
        [Tooltip("View Anchor 未設定時のフォールバック。これも未設定ならCamera.mainを自動取得する")]
        [SerializeField] private Camera _playerCamera;

        [Tooltip("体（Bodyボーン）の子に置いた、持ち物の基準点。歩きの揺れは体から、上下の向きは視点から受け取る。\n" +
                 "プレハブ上で View Anchor と同じ位置・プレイヤーと同じ向き（ピッチ0）に置いておくこと")]
        [SerializeField] private Transform _itemHoldAnchor;
        [Tooltip("Item Hold Anchor の子。保持中のアイテムはこの子になる。振る・投げるのアニメーションはここを動かす")]
        [SerializeField] private Transform _actionPivot;

        [Header("右手Rig")]
        [SerializeField] private HandController _rightHand = new HandController();

        [Header("左手Rig（両手持ちのアイテムを持っている間だけ介入する）")]
        [SerializeField] private HandController _leftHand = new HandController();

        [Header("手")]
        [Tooltip("手放してから手がベースアニメーションへ戻りきるまでの時間。持ち替えた直後に掴みに行く時間も兼ねる")]
        [SerializeField] private float _releaseDuration = 0.2f;

        [Header("傾ける（Tilt）")]
        [Tooltip("Tiltの傾け角度をブレンドしきるまでの秒数")]
        [SerializeField] private float _tiltBlendDuration = 0.15f;
        [Tooltip("Tiltの要求が途切れてから戻り始めるまでの猶予。単押しでも一瞬で戻らないようにする")]
        [SerializeField] private float _tiltReleaseDelay = 0.1f;

        [Header("面に当てる（なぞる・触れる）")]
        [Tooltip("面からどれだけ浮かせるか。手やスポンジが面へめり込むのを防ぐ")]
        [SerializeField] private float _surfaceOffset = 0.05f;
        [Tooltip("なぞる姿勢へブレンドしきるまでの秒数")]
        [SerializeField] private float _surfaceBlendDuration = 0.15f;
        [Tooltip("なぞる要求が途切れてから戻り始めるまでの猶予")]
        [SerializeField] private float _surfaceReleaseDelay = 0.1f;
        [Tooltip("面へ手を当てる時の向き補正。素手でなぞる／触れる時に使う" +
                 "（手のボーンの基準がモデルによって違うため、手のひらが面を向くよう調整する）")]
        [SerializeField] private Vector3 _handSurfaceEulerOffset = Vector3.zero;

        [Header("一連の動作")]
        [SerializeField] private PickUpSequence _pickUp = new PickUpSequence();
        [SerializeField] private DropSequence _drop = new DropSequence();
        [SerializeField] private ThrustSequence _thrust = new ThrustSequence();
        [SerializeField] private TouchSequence _touch = new TouchSequence();
        [SerializeField] private ReadingSequence _reading = new ReadingSequence();

        /// <summary>動作中かどうか。true の間は拾う/置く/スロット切替などの新しい要求を受け付けない。</summary>
        public bool IsBusy => RunningSequence != null;

        /// <summary>実行中の動作の名前（ログ用）。何もしていなければ null</summary>
        public string RunningSequence { get; private set; }

        /// <summary>現在の対象アイテムのデータ。何も持っていなければ null</summary>
        public ItemData HeldData => _heldData;

        /// <summary>
        /// 現在の対象アイテムの実体。何も持っていなければ null。
        /// 拾う動作では「手を伸ばし始めた時点」から入る。
        /// </summary>
        public GameObject HeldInstance => _heldInstance;

        /// <summary>
        /// 保持姿勢の基準にしている視点。ItemData の Held Local Position / Rotation は、この座標系の値。
        /// 持ち位置の調整ツール（エディタ）が、ワールド座標と ItemData の値を行き来するのに使う。
        /// </summary>
        public Transform HeldPoseAnchor => _anchor;

        /// <summary>
        /// 面をなぞる座標系の向き（上＝面の法線、前＝なぞる方向）。ItemData の Using Local Rotation はこの向きが基準。
        /// </summary>
        public Quaternion SurfaceFrameRotation => ItemSurfaceResolver.FrameRotation(_surface.Normal, _anchor);

        /// <summary>面へ寄せる強さ。0＝保持中の姿勢、1＝面に当てた姿勢</summary>
        public float SurfaceWeight => _surface.Weight;

        /// <summary>資料を持ち上げきって読んでいる間か</summary>
        public bool IsReading => _reading.IsReading;

        /// <summary>ページの角へ寄りきるまでの時間。めくる側はこれを待ってからページを回し始める</summary>
        public float PageHandBlendDuration => _reading.PageHandBlendDuration;

        private PlayerInventory _inventory;

        /// <summary>保持中のアイテムの親で、アイテムの姿勢の基準。体に付いた Action Pivot（未設定なら視点）</summary>
        private Transform _anchor;

        /// <summary>上下の向きを読む視点</summary>
        private Transform _view;

        /// <summary>Item Hold Anchor のプレハブ上の向き。毎フレームこれに視点のピッチを重ねる</summary>
        private Quaternion _holdAnchorRestRotation;
        private bool _followsBody;
        private HeldItemMount _mount;
        private ItemPoseResolver _poses;
        private PlayerItemPoseResolver _playerPoses;
        private readonly SurfaceFollowRequest _surface = new SurfaceFollowRequest();
        private CancellationTokenSource _cts;

        private GameObject _heldInstance;
        private ItemData _heldData;
        private bool _isTwoHanded;

        /// <summary>アイテムの目標姿勢。動作中は Sequence が、持っているだけの間は ItemData から毎フレーム決める</summary>
        private ItemPose _itemPose;

        private float _tiltWeight;
        private float _tiltHoldUntil = -1f;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _view = ResolveView();
            _anchor = ResolveItemParent();
            _mount = new HeldItemMount(_anchor, transform);
            _poses = new ItemPoseResolver(_anchor, transform);
            _playerPoses = new PlayerItemPoseResolver(_poses, _anchor);

            // 何も持っていない状態から始まるので、左右ともベースアニメーションのまま
            _rightHand.Initialize(CreateBareRightHand());
            _leftHand.Initialize(new IdleHandState(_releaseDuration));

            if (!_rightHand.IsAssigned)
            {
                Debug.LogError("[PlayerHands] 右手Rigの Target / Constraint が未設定。" +
                               "右手がアイテムのGripPointを掴めない。", this);
            }
            if (!_leftHand.IsAssigned)
            {
                Debug.LogWarning("[PlayerHands] 左手Rigの Target / Constraint が未設定。" +
                                 "両手持ち（TwoHanded）のアイテムでも左手が介入しない。", this);
            }
        }

        /// <summary>
        /// 保持中のアイテムの親。体に付いた Action Pivot を使う（手の Rig ターゲットも体の子なので、歩きの揺れで手とアイテムがずれない）。
        /// 未設定なら機能を止めずに視点へフォールバックする（その場合、歩くと手だけ揺れる）。
        /// </summary>
        private Transform ResolveItemParent()
        {
            if (_itemHoldAnchor != null && _actionPivot != null && _actionPivot.IsChildOf(_itemHoldAnchor))
            {
                _holdAnchorRestRotation = _itemHoldAnchor.localRotation;
                _followsBody = true;
                return _actionPivot;
            }

            Debug.LogError("[PlayerHands] Item Hold Anchor / Action Pivot が未設定、または Action Pivot が Item Hold Anchor の子ではない。" +
                           "アイテムを視点の子にするため、歩くと手だけが上下してアイテムが動かない。", this);
            return _view;
        }

        /// <summary>
        /// 視点のTransform。View Anchor を優先し、未設定なら Player Camera（無ければ Camera.main）、
        /// それも無ければ自身へフォールバックする。
        /// </summary>
        private Transform ResolveView()
        {
            if (_viewAnchor != null) return _viewAnchor;

            Debug.LogError("[PlayerHands] View Anchor が未設定。" +
                           "描画用Cameraを基準にするため、三人称へ切り替えると手とアイテムが" +
                           "三人称カメラの位置へ移動してしまう。FPSCameraRoot等を割り当てること。", this);

            if (_playerCamera == null) _playerCamera = Camera.main;
            return _playerCamera != null ? _playerCamera.transform : transform;
        }

        private void Start()
        {
            _inventory.OnSlotChanged += HandleSlotChanged;
            _inventory.OnSlotItemChanged += HandleSlotItemChanged;

            UpdateDisplayForCurrentSelection();
        }

        private void OnDestroy()
        {
            if (_inventory != null)
            {
                _inventory.OnSlotChanged -= HandleSlotChanged;
                _inventory.OnSlotItemChanged -= HandleSlotItemChanged;
            }
            _cts?.Cancel();
            _cts?.Dispose();
        }

        private void Update()
        {
            FollowViewPitch();
            UpdateTiltWeight();
            _surface.UpdateWeight(_surfaceBlendDuration, IsBusy);

            // 持っているだけの間は毎フレーム ItemData から姿勢を作り直す。
            // Play中にItemDataを編集した結果がその場で反映されるため、持ち方の数値合わせがしやすい。
            if (!IsBusy && _heldData != null)
                _itemPose = _playerPoses.HoldingPose(_heldData, _tiltWeight, _surface, _surfaceOffset);

            _mount.ApplyPose(_itemPose);
            _rightHand.Tick(Time.deltaTime);
            _leftHand.Tick(Time.deltaTime);
        }

        /// <summary>
        /// 視点の上下の向きを Item Hold Anchor へ写す。
        /// ワールドの向きを直接書かず「プレハブ上の向き × プレイヤーから見た視点の傾き」をローカルに書く。
        /// ワールドで書くと、このあとアニメーションが Body を動かした分のうち前フレームとの差しか乗らず、歩きの揺れが消えるため。
        /// 視点のピッチは PlayerCameraController.Update（実行順 -1）で決まるので、ここでは同じフレームの値を読める。
        /// </summary>
        private void FollowViewPitch()
        {
            if (!_followsBody) return;

            Quaternion viewFromPlayer = Quaternion.Inverse(transform.rotation) * _view.rotation;
            _itemHoldAnchor.localRotation = _holdAnchorRestRotation * viewFromPlayer;
        }

        /// <summary>
        /// ワールドに置かれたアイテムを拾う動作を開始する。
        /// 成功した場合、動作の最後に inventory.TryAddItemAndSelect が呼ばれる。
        /// </summary>
        public bool BeginPickUp(GameObject worldObject, ItemData data, PlayerInventory inventory)
        {
            if (worldObject == null || data == null || inventory == null) return false;
            return TryRun("拾う", ct => _pickUp.RunAsync(this, worldObject, data, inventory, ct));
        }

        /// <summary>
        /// 現在持っているアイテムを置く動作を開始する。
        /// 手放した時点で onReleased が呼ばれる（インベントリのスロット確定用）。
        /// </summary>
        public bool BeginDrop(GameObject instance, ItemData data, Action onReleased)
        {
            if (instance == null || data == null) return false;
            return TryRun("置く", ct => _drop.RunAsync(this, instance, data, onReleased, ct));
        }

        /// <summary>
        /// 保持中のアイテムを視線先の対象へ突き出して戻す。突き出しの先端に届いた時点で onContact が呼ばれる。
        /// </summary>
        /// <returns>開始できた場合は true。何も持っていない・別の動作中なら false</returns>
        public bool BeginThrust(Vector3 worldPoint, Action onContact = null)
        {
            if (_mount.Item == null || _heldData == null) return false;
            return TryRun("突き出す", ct => _thrust.RunAsync(this, worldPoint, onContact, ct));
        }

        /// <summary>
        /// 設置物のスイッチ等へ手を伸ばして触れる。届いた時点で onContact が呼ばれる。
        /// </summary>
        /// <returns>開始できた場合は true。別の動作中なら false</returns>
        public bool BeginTouch(Vector3 worldPoint, Vector3 worldNormal, Action onContact = null)
            => TryRun("触れる", ct => _touch.RunAsync(this, worldPoint, worldNormal, onContact, ct));

        /// <summary>
        /// 資料（紙）を両手で持って読む動作を始める。しまうときは EndReading を呼ぶ。
        /// </summary>
        /// <param name="sheet">持つ物。非アクティブのままでよい（動作の中で表示する）</param>
        /// <param name="storedLocal">しまっているときの姿勢（視点アンカー基準）</param>
        /// <param name="readLocal">読むときの姿勢（視点アンカー基準）</param>
        /// <returns>始められた場合は true。別の動作中なら false</returns>
        public bool BeginReading(GameObject sheet, Pose storedLocal, Pose readLocal)
        {
            if (sheet == null) return false;
            return TryRun("資料を読む", ct => _reading.RunAsync(this, sheet, storedLocal, readLocal, ct));
        }

        /// <summary>
        /// 資料をしまい、下ろしていたアイテムを持ち直す。しまい終えた（紙が見えなくなった）時点で onStored が呼ばれる。
        /// </summary>
        /// <returns>資料を出している途中・読んでいる間でなければ false</returns>
        public bool EndReading(Action onStored) => _reading.RequestPutAway(onStored);

        /// <summary>読んでいる間、右手をページの角へ付いていかせる。null で持っている位置へ戻る</summary>
        public void SetPageHand(Transform corner) => _reading.SetPageHand(corner);

        /// <summary>
        /// 保持中のアイテムを傾ける要求。押している間、毎フレーム呼び続けること
        /// （呼ばれなくなった時点で自動的に元の持ち方へ戻る）。
        /// </summary>
        public void RequestTilt() => _tiltHoldUntil = Time.time + _tiltReleaseDelay;

        /// <summary>
        /// 視線先の面を手／アイテムでなぞる要求。押している間、毎フレーム呼び続けること
        /// （呼ばれなくなった時点で自動的に元の姿勢へ戻る）。
        /// 素手なら右手そのものが面へ向かい、アイテムを持っていればアイテムが面へ寄る（手はGripPointごと付いていく）。
        /// </summary>
        public void RequestSurfaceFollow(Vector3 worldPoint, Vector3 worldNormal)
            => _surface.Request(worldPoint, worldNormal, _surfaceReleaseDelay);

        // 以下は動作（Sequence）が使う

        internal Transform Anchor => _anchor;
        internal HeldItemMount Mount => _mount;
        internal ItemPoseResolver Poses => _poses;
        internal HandController RightHand => _rightHand;
        internal HandController LeftHand => _leftHand;
        internal PlayerInventory Inventory => _inventory;
        internal float ReleaseDuration => _releaseDuration;
        internal float SurfaceOffset => _surfaceOffset;
        internal Vector3 PalmEulerOffset => _handSurfaceEulerOffset;

        /// <summary>両手持ちとして左手も掴んでいるか</summary>
        internal bool IsTwoHanded => _isTwoHanded;

        /// <summary>持っている物を決める（置き場所への取り付けは別）。傾きは元に戻す</summary>
        internal void SetHeld(GameObject instance, ItemData data)
        {
            _heldInstance = instance;
            _heldData = data;
            ResetTilt();
        }

        /// <summary>
        /// 持つ物の GripPoint を解決し、傾ける支点と面をなぞる形を求める。手の状態はまだ変えない。
        /// </summary>
        /// <param name="leftGrip">片手持ちなら null</param>
        /// <param name="forceTwoHanded">ItemData を持たない物（資料の紙）を両手で持つときに true</param>
        internal void ResolveGrips(GameObject instance, ItemData data, out Transform rightGrip, out Transform leftGrip,
            bool forceTwoHanded = false)
        {
            ItemGripResolver.Resolve(instance, data, _leftHand.IsAssigned, forceTwoHanded, this,
                out rightGrip, out leftGrip);
            _isTwoHanded = leftGrip != null;
            _playerPoses.SetItem(instance, data, rightGrip, leftGrip);
        }

        /// <summary>両手を GripPoint を掴む状態にする。片手持ち（leftGrip が null）なら左手は何も持たない</summary>
        internal void GripWithHands(Transform rightGrip, Transform leftGrip)
        {
            _rightHand.ChangeState(new HoldGripHandState(rightGrip, _releaseDuration));
            _leftHand.ChangeState(leftGrip != null
                ? new HoldGripHandState(leftGrip, _releaseDuration)
                : new IdleHandState(_releaseDuration));
        }

        /// <summary>何も持っていない状態にする。手は離れてベースアニメーションへ戻る（素手の右手は面をなぞれる）</summary>
        internal void ClearHeld()
        {
            SetHeld(null, null);
            _mount.Release();
            _isTwoHanded = false;
            _rightHand.ChangeState(CreateBareRightHand());
            _leftHand.ChangeState(new IdleHandState(_releaseDuration));
        }

        /// <summary>インベントリの実体を表示して持つ（素早いスロット切替用。演出なし）</summary>
        internal void ShowHeldInstance(GameObject instance, ItemData data)
        {
            instance.SetActive(true);
            _mount.Attach(instance);
            SetHeld(instance, data);
            ResolveGrips(instance, data, out Transform rightGrip, out Transform leftGrip);
            GripWithHands(rightGrip, leftGrip);

            // 切替直後の1フレームだけ前の姿勢が見えることのないよう、その場で確定させる
            SetItemPose(HeldPose(data));
        }

        /// <summary>持っている実体を隠し、何も持っていない状態にする</summary>
        internal void HideHeldInstance()
        {
            if (_heldInstance != null) _heldInstance.SetActive(false);
            ClearHeld();
        }

        /// <summary>今の傾きを含めた保持姿勢</summary>
        internal ItemPose HeldPose(ItemData data) => _playerPoses.HeldPose(data, _tiltWeight);

        /// <summary>
        /// アイテムの目標姿勢を決め、その場でアイテムへ書き込み、手の追従先も合わせ直す（時間は進めない）。
        /// </summary>
        internal void SetItemPose(ItemPose pose)
        {
            _itemPose = pose;
            _mount.ApplyPose(pose);
            _rightHand.Tick(0f);
            _leftHand.Tick(0f);
        }

        /// <summary>
        /// アイテムの目標姿勢を from から to へ補間する。
        /// to は毎フレーム取り直すため、Play中のItemData編集も、プレイヤーの向きから決まる
        /// 設置姿勢も、補間の途中で置き去りにならない。
        /// </summary>
        /// <param name="ease">進み方。既定は等速</param>
        internal async UniTask LerpItemPoseAsync(ItemPose from, Func<ItemPose> to, float duration, CancellationToken ct,
            Ease ease = Ease.Linear)
        {
            if (duration <= 0f)
            {
                SetItemPose(to());
                return;
            }

            float t = 0f;
            while (t < duration)
            {
                ct.ThrowIfCancellationRequested();
                t += Time.deltaTime;
                float progress = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(t / duration), ease);
                SetItemPose(ItemPose.Lerp(from, to(), progress, _anchor));
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
            SetItemPose(to());
        }

        /// <summary>動作を1つ起動する。別の動作中なら起動しない。終わったら選択中のスロットと手元の表示を合わせる</summary>
        private bool TryRun(string sequenceName, Func<CancellationToken, UniTask> run)
        {
            if (IsBusy) return false;

            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            RunAsync(sequenceName, run, _cts.Token).Forget();
            return true;
        }

        private async UniTaskVoid RunAsync(string sequenceName, Func<CancellationToken, UniTask> run,
            CancellationToken ct)
        {
            RunningSequence = sequenceName;
            try
            {
                await run(ct);
            }
            catch (OperationCanceledException)
            {
                // 破棄による中断。何もしない
                return;
            }
            finally
            {
                RunningSequence = null;
            }

            UpdateDisplayForCurrentSelection();
        }

        private BareHandSurfaceState CreateBareRightHand()
            => new BareHandSurfaceState(_surface, _anchor, _surfaceOffset, _handSurfaceEulerOffset, _releaseDuration);

        private void HandleSlotChanged(int index) => UpdateDisplayForCurrentSelection();

        private void HandleSlotItemChanged(int index, ItemData data)
        {
            if (index == _inventory.SelectedIndex) UpdateDisplayForCurrentSelection();
        }

        /// <summary>
        /// 現在選択中のスロットの内容に合わせて、手に表示するアイテムを即座に切り替える。
        /// 切り替え前の実体は必ず先に隠す。隠さないと手に接続されたまま残り、
        /// 選択していないアイテムまで手元に見えてしまう。
        /// </summary>
        private void UpdateDisplayForCurrentSelection()
        {
            if (IsBusy) return;

            var data = _inventory.SelectedItem;
            var instance = _inventory.GetSlotInstance(_inventory.SelectedIndex);

            if (instance == _heldInstance && data == _heldData) return; // 既に表示中

            if (_heldInstance != null) HideHeldInstance();

            if (data != null && instance != null) ShowHeldInstance(instance, data);
        }

        /// <summary>
        /// RequestTilt が呼ばれ続けている間、Tiltの重みを上げる。
        /// 最後に要求された時刻で判定するため、ボタンを離した通知が届かなくても必ず戻る。
        /// </summary>
        private void UpdateTiltWeight()
        {
            if (_heldData == null)
            {
                _tiltWeight = 0f;
                return;
            }

            bool requested = Time.time <= _tiltHoldUntil;
            float step = _tiltBlendDuration > 0f ? Time.deltaTime / _tiltBlendDuration : 1f;
            _tiltWeight = Mathf.MoveTowards(_tiltWeight, requested ? 1f : 0f, step);
        }

        private void ResetTilt()
        {
            _tiltWeight = 0f;
            _tiltHoldUntil = -1f;
        }
    }
}
