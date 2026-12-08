using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 視線先のオブジェクトを判定し、インタラクト／回収の入力を対象へ渡す。
    ///
    /// 【対象かどうかの判定】
    /// 「インタラクトできるか」は対象が IInteractable / IPickupable を持っているかで決まり、
    /// さらに「この道具で使えるか」は対象側の CanInteract が決める。
    /// レイヤーはあくまで視線を遮る物を除外するためだけに使い、判定条件には使わない。
    ///
    /// 以前は特定レイヤーのみを対象にしていたが、プレハブのルートだけレイヤーを変えて
    /// コライダーを持つ子が既定レイヤーのまま残っていると、
    /// 「レイヤーは設定したのに反応しない」という無言の失敗になっていた。
    /// </summary>
    [RequireComponent(typeof(PlayerInputReceiver))]
    public class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] private float _interactDistance = 2.5f;

        [Tooltip("視線判定で無視するレイヤー。プレイヤー自身が持つ物や、視線を遮ってはいけない演出用の" +
                 "コライダーだけを外す。インタラクト対象を特定のレイヤーへ置く必要はない" +
                 "（プレイヤー自身の階層にある物は自動的に無視される）")]
        [SerializeField] private LayerMask _ignoreLayers;

        [Tooltip("インベントリに空きが無いのに回収しようとしたときに出す通知")]
        [SerializeField] private string _inventoryFullMessage = "インベントリがいっぱいで回収できない";

        [Tooltip("視線判定の結果をConsoleへ出す。反応しない原因を調べる時に使う")]
        [SerializeField] private bool _logInteractDiagnostics = true;

        [Header("面をなぞる動き（撫でる・スポンジ・モップ）")]
        [Tooltip("使用ボタンを押している間、なぞる点を視線先の点のまわりで自動で動かす（視点を振ってこすらなくてよい）")]
        [SerializeField] private SurfaceStrokeMotion _surfaceStroke = new SurfaceStrokeMotion();

        /// <summary>なぞる点を面の上に置き直すとき、視線の長さに足す余裕（m）。視線先より奥の面も拾えるようにする</summary>
        private const float StrokeProbeMargin = 0.5f;

        /// <summary>
        /// 視線判定のレイキャスト結果バッファ。毎フレーム確保し直さないよう使い回す。
        /// 化け物の体は部位ごとに当たり判定が2つずつあり、1本の視線で何個も当たるため多めに取る
        /// </summary>
        private static readonly RaycastHit[] HitBuffer = new RaycastHit[32];

        private PlayerInputReceiver _input;
        private Camera _mainCamera;

        /// <summary>視線先の設置物（スイッチ等）。インタラクトボタンの対象</summary>
        private IInteractable _currentInteractable;

        /// <summary>視線先の「手の中の物を使う」対象（世話対象・汚れ・餌容器等）。使用ボタンの対象</summary>
        private IItemTarget _currentItemTarget;

        private IPickupable _currentPickupable;

        /// <summary>視線先で最も近かったコライダー。対象が見つからなかった理由の説明に使う</summary>
        private Collider _currentHitCollider;

        private bool _wasInteractPressed;
        private bool _wasUsePressed;
        private bool _wasPickUpPressed;
        private bool _warnedNoCamera;

        private PlayerInventory _inventory;
        private PlayerHands _hand;

        /// <summary>視線先のヒット位置。使用モーションで手やアイテムを向かわせる先に使う</summary>
        public Vector3 CurrentHitPoint { get; private set; }

        /// <summary>視線先の面の法線。表面をなぞる動き（撫でる・洗う）で使う</summary>
        public Vector3 CurrentHitNormal { get; private set; } = Vector3.up;

        /// <summary>視線先に何かしらの面を捉えているか</summary>
        public bool HasSurfaceTarget => _currentHitCollider != null;

        /// <summary>
        /// 手の中の物を実際に当てている位置。面をなぞる道具を使っている間は、視線先の点のまわりを自動で動く
        /// （SurfaceStrokeMotion）。それ以外は視線先の位置（CurrentHitPoint）と同じ。
        /// 掃除・洗う・撫でるの効果は、この位置に掛けること。
        /// </summary>
        public Vector3 UsePoint { get; private set; }

        /// <summary>UsePoint の面の法線</summary>
        public Vector3 UseNormal { get; private set; } = Vector3.up;

        /// <summary>目から UsePoint へ向かう線。体の汚れ（UV）や気持ちのいいところを、当てている位置で調べるのに使う</summary>
        public Ray UseRay { get; private set; }

        /// <summary>
        /// 手のアイテムを使った瞬間（使用ボタンの単発押し）。引数は使ったアイテムと使った位置。
        /// 音など、使ったことへの反応用。素手のときは呼ばれない。
        /// </summary>
        public event Action<ItemData, Vector3> ItemUsed;

        /// <summary>手のアイテムを長押しで使い続けている間、毎フレーム呼ばれる。引数は ItemUsed と同じ。</summary>
        public event Action<ItemData, Vector3> ItemUsing;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReceiver>();
            _inventory = GetComponent<PlayerInventory>();
            _hand = GetComponent<PlayerHands>();
        }

        /// <summary>
        /// 視線の基準。Camera.main は起動順によっては Start 時点でまだ取得できないことがあるため、
        /// 取れるまで毎回取り直す（一度だけ取得して null のまま放置すると、
        /// 以降インタラクトが全く効かなくなる）。
        ///
        /// 一人称／三人称の切り替えは CinemachineBrain が実カメラ1つに対してブレンド先を
        /// 切り替える方式（PlayerCameraController参照）なので、ここで取得したカメラは
        /// 視点モードによらず常に正しい。他の道具が独自に Camera.main を取得すると
        /// 二重管理になり取得タイミングの差でバグりやすいため、視線方向が要る側は
        /// このプロパティを参照する（LaserPointerTool等）。
        /// </summary>
        public Transform ViewTransform
        {
            get
            {
                if (_mainCamera == null) _mainCamera = Camera.main;
                if (_mainCamera != null) return _mainCamera.transform;

                if (!_warnedNoCamera)
                {
                    _warnedNoCamera = true;
                    Debug.LogError("[Interact] MainCameraタグの付いたCameraが見つからないため、" +
                                   "視線判定ができない（インタラクトも回収も一切反応しない）。", this);
                }
                return null;
            }
        }

        private void Update()
        {
            DetectInteractable();
            HandleInteractInput();
            HandleUseInput();
            HandlePickUpInput();
        }

        /// <summary>
        /// 視線上で最も近い、プレイヤー自身以外のコライダーを探し、
        /// そこから IInteractable / IPickupable を解決する。
        /// 持っているアイテムはプレイヤーの階層下にあるため自動的に無視される。
        /// </summary>
        private void DetectInteractable()
        {
            // 視線を外した瞬間に対象を必ず手放す。
            // ここで _currentItemTarget を消し忘れると、一度でも世話対象を撫で始めた後は
            // どれだけ離れても視線を外しても長押しが効き続け、手が伸び続けてしまう。
            _currentInteractable = null;
            _currentItemTarget = null;
            _currentPickupable = null;
            _currentHitCollider = null;

            var view = ViewTransform;
            if (view == null) return;

            var ray = new Ray(view.position, view.forward);
            if (!TryRaycastNearest(ray, _interactDistance, out RaycastHit nearestHit)) return;

            _currentHitCollider = nearestHit.collider;
            CurrentHitPoint = nearestHit.point;
            CurrentHitNormal = nearestHit.normal;

            // なぞる道具を使っていない間は、当てる位置＝視線先
            UsePoint = CurrentHitPoint;
            UseNormal = CurrentHitNormal;
            UseRay = ray;

            // 破片は壊れた元オブジェクトの子として残るため、親を辿ると元の道具の役割まで拾ってしまう。
            // （破片を狙っているのに素手で拾えて、手元には元の道具が入る）
            // 破片を狙っているときは、破片自身が持つ役割だけを見る。
            bool isDebris = DebrisPiece.IsDebris(_currentHitCollider);

            // 同じ対象が両方のボタンに反応しないよう、役割で振り分ける。
            // IItemTarget（世話対象・汚れ・破片等）は使用ボタン専用、それ以外の IInteractable
            // （ラジカセ・テレビ・扉等）はインタラクトボタン専用。
            var interactable = isDebris
                ? _currentHitCollider.GetComponentInParent<DebrisPiece>()
                : _currentHitCollider.GetComponentInParent<IInteractable>();

            _currentItemTarget = interactable as IItemTarget;
            _currentInteractable = _currentItemTarget == null ? interactable : null;

            // 破片は「拾えるアイテム」ではない。回収はゴミ袋で行う
            _currentPickupable = isDebris ? null : _currentHitCollider.GetComponentInParent<IPickupable>();
        }

        /// <summary>
        /// 線上で最も近い、プレイヤー自身以外のコライダーを探す。
        /// プレイヤー自身と、手に持っているアイテム（視点アンカーの子）は視線を遮らない。
        /// トリガーも視線を遮らない。自動ドアの判定範囲のような見えない箱に当たると、その奥の物を操作できなくなるため
        /// （物理設定の Queries Hit Triggers はオンなので、明示的に外す）。
        /// </summary>
        private bool TryRaycastNearest(Ray ray, float distance, out RaycastHit nearestHit)
        {
            nearestHit = default;
            int count = Physics.RaycastNonAlloc(ray, HitBuffer, distance, ~_ignoreLayers.value, QueryTriggerInteraction.Ignore);

            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = HitBuffer[i];
                if (hit.collider == null) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                // 化け物の体は、視線用の箱ではなく見た目の表面に当てる（手やスポンジをめり込ませない）
                if (!SkinnedBodyColliders.TryResolveRayHit(ray, distance, ref hit)) continue;
                if (hit.distance >= nearest) continue;

                nearest = hit.distance;
                nearestHit = hit;
            }

            return nearestHit.collider != null;
        }

        /// <summary>
        /// 面をなぞる道具を使っている間、当てる位置（UsePoint）を視線先の点のまわりで自動で動かす。
        /// 動かした点へ目から線を引き直して、実際の面の上に置く（体の曲面にも沿う）。
        /// 動かした先が同じ対象から外れた（体の端からはみ出した等）ときは、視線先の点のままにする。
        /// </summary>
        private void UpdateStrokeUsePoint(ItemData item)
        {
            if (item != null && item.UseMotion != ItemUseMotion.Surface) return;

            var view = ViewTransform;
            if (view == null) return;

            SurfaceStrokePattern pattern = item != null ? item.SurfaceStrokePattern : SurfaceStrokePattern.Circle;
            Vector3 target = CurrentHitPoint + _surfaceStroke.Advance(pattern, CurrentHitNormal, view);

            var ray = new Ray(view.position, (target - view.position).normalized);
            if (!TryRaycastNearest(ray, _interactDistance + StrokeProbeMargin, out RaycastHit hit)) return;

            var hitTarget = hit.collider.GetComponentInParent<IInteractable>();
            if (!ReferenceEquals(hitTarget, _currentItemTarget)) return;

            UsePoint = hit.point;
            UseNormal = hit.normal;
            UseRay = ray;
        }

        private void HandleInteractInput()
        {
            bool isPressed = _input.interact;
            bool wasPressed = _wasInteractPressed;

            // インタラクト先の処理で例外が発生しても押下状態がズレないよう、
            // 分岐の判定材料を取得したあと先に状態を更新する。
            _wasInteractPressed = isPressed;

            if (isPressed && !wasPressed)
                TryInteract(); // 単発押し
            else if (isPressed && wasPressed)
                TryInteractHold(); // 長押し
        }

        /// <summary>
        /// 回収は選択中アイテムに関係なく行える独立した操作。
        /// インベントリに空きがあれば、道具を持っていても回収できる。
        /// </summary>
        private void HandlePickUpInput()
        {
            bool isPressed = _input.pickUp;
            bool wasPressed = _wasPickUpPressed;
            _wasPickUpPressed = isPressed;

            if (isPressed && !wasPressed) TryPickUp();
        }

        private void TryPickUp()
        {
            if (_currentPickupable == null) return;
            // 拾う/置く演出中は新たな回収を受け付けない
            if (_hand != null && _hand.IsBusy) return;

            // 案内（〜を回収する）が出ているのに押しても何も起きないと混乱するため、拾えない理由は押したときに伝える
            if (_inventory != null && !_inventory.HasFreeSlot())
            {
                ScreenToast.Show(_inventoryFullMessage, ScreenToast.Kind.Warning);
                return;
            }

            _currentPickupable.TryPickUp(this);
        }

        /// <summary>
        /// 使用ボタン。手に持っている物（素手を含む）を使う。
        /// 視線先に対象が無くても成立する場合があるため、インタラクトとは別入力にしている。
        /// </summary>
        private void HandleUseInput()
        {
            bool isPressed = _input.use;
            bool wasPressed = _wasUsePressed;
            _wasUsePressed = isPressed;

            if (isPressed && !wasPressed) TryUse();
            else if (isPressed && wasPressed) TryUseHold();
        }

        /// <summary>
        /// 単発押しでのインタラクト（設置物のスイッチ操作）。
        /// 手を伸ばして触れ、届いた時点で効果を適用する。手の中の物は関係しない。
        /// 押したのに何も起きない場合に原因が分かるよう、弾いた理由をログへ出す
        /// （押した瞬間だけなので毎フレーム流れ続けることはない）。
        /// </summary>
        private void TryInteract()
        {
            if (_currentInteractable == null)
            {
                LogNoTarget(isUse: false);
                return;
            }

            ItemData selectedItem = GetSelectedItem();
            if (!_currentInteractable.CanInteract(selectedItem))
            {
                LogRejected(_currentInteractable, selectedItem);
                return;
            }

            var target = _currentInteractable;
            Action apply = () => { if (IsAlive(target)) target.OnInteract(this); };

            // 手を伸ばせない場合（別の演出中）でも入力は捨てず、その場で効果を適用する
            if (_hand == null || !_hand.BeginTouch(TouchPointOf(target), CurrentHitNormal, apply)) apply();
        }

        private void TryInteractHold()
        {
            if (_currentInteractable == null) return;

            ItemData selectedItem = GetSelectedItem();
            if (!_currentInteractable.CanInteract(selectedItem)) return;

            if (IsAlive(_currentInteractable)) _currentInteractable.OnInteractHold(this);
        }

        /// <summary>
        /// 単発押しでの使用。まずアイテム自身に入力を渡し（レーザーポインターのオンオフ等）、
        /// 次に「対象を取らずその場で使う」アイテム（サプリメント等）へ渡し、
        /// どちらでも処理されなければ視線先の対象へ使う。
        /// </summary>
        private void TryUse()
        {
            ItemData selectedItem = GetSelectedItem();

            if (UseHeldItemItself())
            {
                NotifyItemUsed(selectedItem, SelfUsePosition);
                return;
            }

            // サプリメントのように対象が自分自身のアイテムは、視線先を見ずにここで使い切る
            if (selectedItem != null && selectedItem.TryUseOnSelf(this))
            {
                NotifyItemUsed(selectedItem, SelfUsePosition);
                return;
            }

            if (_currentItemTarget == null)
            {
                LogNoTarget(isUse: true);
                return;
            }

            if (!CanUseOn(_currentItemTarget, selectedItem))
            {
                LogRejected(_currentItemTarget, selectedItem);
                return;
            }

            UpdateStrokeUsePoint(selectedItem);
            RequestSurfaceFollowIfNeeded(selectedItem);

            var target = _currentItemTarget;
            InvokeWithUseMotion(selectedItem, () =>
            {
                if (!IsAlive(target)) return;
                target.OnInteract(this);
                NotifyItemUsed(selectedItem, UsePoint);
            }, isHold: false);
        }

        private void TryUseHold()
        {
            var usable = HeldItemUsable();
            if (usable != null)
            {
                usable.OnUseHeld(this);
                return;
            }

            if (_currentItemTarget == null) return;

            ItemData selectedItem = GetSelectedItem();
            if (!CanUseOn(_currentItemTarget, selectedItem)) return;

            UpdateStrokeUsePoint(selectedItem);
            RequestSurfaceFollowIfNeeded(selectedItem);

            var target = _currentItemTarget;
            InvokeWithUseMotion(selectedItem, () =>
            {
                if (!IsAlive(target)) return;
                target.OnInteractHold(this);
                if (selectedItem != null) ItemUsing?.Invoke(selectedItem, UsePoint);
            }, isHold: true);
        }

        private void NotifyItemUsed(ItemData item, Vector3 position)
        {
            if (item != null) ItemUsed?.Invoke(item, position);
        }

        /// <summary>自分に使う・その場で使うアイテムの音を鳴らす位置。目の位置（＝手元の近く）</summary>
        private Vector3 SelfUsePosition
        {
            get
            {
                var view = ViewTransform;
                return view != null ? view.position : transform.position;
            }
        }

        /// <summary>
        /// 素手、または表面をなぞる道具（スポンジ・モップ等）の場合、当てる位置（UsePoint）へ手／道具を寄せ続ける。
        /// 当てる位置は自動で動くため（UpdateStrokeUsePoint）、視点を動かさなくても表面を滑る動きになる。
        /// </summary>
        private void RequestSurfaceFollowIfNeeded(ItemData item)
        {
            if (_hand == null) return;
            if (item != null && item.UseMotion != ItemUseMotion.Surface) return;

            _hand.RequestSurfaceFollow(UsePoint, UseNormal);
        }

        /// <summary>
        /// 持っているアイテム自身が使用入力を処理したか（レーザーポインターのオンオフ等）。
        /// </summary>
        private bool UseHeldItemItself()
        {
            var usable = HeldItemUsable();
            return usable != null && usable.OnUsePressed(this);
        }

        private IHeldItemUsable HeldItemUsable() => GetHeldItemComponent<IHeldItemUsable>();

        /// <summary>
        /// 手に持っているアイテムの実体から、指定のコンポーネントを取得する。無ければ null。
        ///
        /// 餌袋の残量や遊び道具の耐久度のように、種類データ（ItemData）ではなく実体側が持つ
        /// ランタイム状態へ、使われる側（餌容器等）から触るために使う。
        /// ItemData は同じ種類のアイテムすべてで共有されるアセットなので、
        /// そこへ個体ごとの状態を書いてはいけない。
        /// </summary>
        public T GetHeldItemComponent<T>() where T : class
        {
            var instance = _hand != null ? _hand.HeldInstance : null;
            return instance != null ? instance.GetComponentInChildren<T>(true) : null;
        }

        /// <summary>
        /// 触れに行く位置。対象が InteractTouchPoint を持っていればその位置、
        /// 無ければ視線が当たった位置そのものへ手を伸ばす。
        /// </summary>
        private Vector3 TouchPointOf(IInteractable target)
        {
            var point = InteractTouchPoint.Of(target as Component);
            return point != null ? point.position : CurrentHitPoint;
        }

        /// <summary>
        /// 対象が見つからなかった理由を、実際に視線が当たっている物まで含めて報告する。
        /// 「何も当たっていない」のか「当たっているが必要なコンポーネントが無い」のか、
        /// 「役割が逆（使用対象をインタラクトしようとした等）」なのかで直し方が変わるため、その区別まで出す。
        /// </summary>
        private void LogNoTarget(bool isUse)
        {
            if (!_logInteractDiagnostics) return;

            string label = isUse ? "使用" : "インタラクト";

            if (_currentHitCollider == null)
            {
                Debug.Log($"[{label}] 視線先 {_interactDistance}m 以内に何も当たっていない" +
                          "（近づく、またはコライダーの有無を確認）。");
                return;
            }

            var hitObject = _currentHitCollider.gameObject;

            // 役割違いは間違えやすいので、そうと分かる形で伝える
            if (isUse && _currentInteractable != null)
            {
                Debug.Log($"[使用] {hitObject.name} は設置物（スイッチ操作）なので、" +
                          "使用ボタンではなくインタラクトボタンで操作する。", hitObject);
                return;
            }
            if (!isUse && _currentItemTarget != null)
            {
                Debug.Log($"[インタラクト] {hitObject.name} は手に持った物を使う対象なので、" +
                          "インタラクトボタンではなく使用ボタンで操作する。", hitObject);
                return;
            }

            Debug.Log($"[{label}] 視線先の {hitObject.name}" +
                      $"（レイヤー: {LayerMask.LayerToName(hitObject.layer)}）と、その親に " +
                      "IInteractable / IItemTarget を実装したコンポーネントが無いため反応しない。", hitObject);
        }

        private void LogRejected(IInteractable target, ItemData selectedItem)
        {
            if (!_logInteractDiagnostics) return;

            Debug.Log($"[Interact] {TargetName(target)} は {ItemLabel(selectedItem)} では使えない" +
                      "（対象側の CanInteract が false）。", target as MonoBehaviour);
        }

        private static string TargetName(IInteractable interactable)
            => (interactable as MonoBehaviour) != null ? (interactable as MonoBehaviour).name : "対象";

        private static string ItemLabel(ItemData item) => item != null ? item.ItemName : "素手";

        /// <summary>
        /// 選択中アイテムに使用モーションが設定されていれば、それを再生しつつ効果を適用する。
        ///
        /// Thrust（モップ等）は突き出しの先端に届いたタイミングで効果を適用するため、
        /// 手が届く前に対象が消えることがない。
        /// 長押し中に突き出しが終わっていなければ、その回は何もしない
        /// （突き出しの周期で効果が入る＝連打しても多重に入らない）。
        /// ただし単発押しでモーションを開始できなかった場合は効果だけ適用する。
        /// 拾う演出中などに押した入力が無言で消えると「使用できない」ように見えるため。
        /// Tilt（餌袋等）は押している間の継続処理なので、傾け要求と同時に毎フレーム適用する。
        /// </summary>
        private void InvokeWithUseMotion(ItemData item, Action apply, bool isHold)
        {
            var motion = item != null ? item.UseMotion : ItemUseMotion.None;

            if (_hand == null || motion == ItemUseMotion.None)
            {
                apply();
                return;
            }

            if (motion == ItemUseMotion.Tilt)
            {
                _hand.RequestTilt();
                apply();
                return;
            }

            // なぞる動きは RequestSurfaceFollow が継続的に処理するため、ここでは効果だけ適用する
            if (motion == ItemUseMotion.Surface)
            {
                apply();
                return;
            }

            if (_hand.BeginThrust(CurrentHitPoint, apply)) return;
            if (isHold) return;

            if (_logInteractDiagnostics)
            {
                Debug.Log("[Interact] 使用モーションを開始できなかったため、効果だけ適用する" +
                          $"（別の演出中: {_hand.RunningSequence}）。");
            }
            apply();
        }

        /// <summary>
        /// 演出の途中で対象が破棄されていないかを判定する。
        /// MonoBehaviour以外の実装（将来的な非コンポーネント実装）は常に生存扱いとする。
        /// </summary>
        private static bool IsAlive(IInteractable interactable)
            => interactable is not MonoBehaviour behaviour || behaviour != null;

        public ItemData GetSelectedItem()
        {
            if (_inventory != null) return _inventory.SelectedItem;
            return null;
        }

        /// <summary>視線先に設置物（インタラクトボタンの対象）があるか</summary>
        public bool HasInteractTarget => _currentInteractable != null;
        public string CurrentInteractPrompt => PromptOf(_currentInteractable);

        /// <summary>視線先の設置物を、今の持ち物でインタラクトできるか（押せば実際に反応するか）</summary>
        public bool CanInteractNow =>
            _currentInteractable != null && _currentInteractable.CanInteract(GetSelectedItem());

        /// <summary>視線先に「手の中の物を使う」対象（使用ボタンの対象）があるか</summary>
        public bool HasUseTarget => _currentItemTarget != null;
        public string CurrentUsePrompt => PromptOf(_currentItemTarget);

        /// <summary>視線先の対象に、今の持ち物を使えるか（押せば実際に反応するか）</summary>
        public bool CanUseNow =>
            _currentItemTarget != null && CanUseOn(_currentItemTarget, GetSelectedItem());

        /// <summary>
        /// 視線先の対象に、今の持ち物を使って効果があるか。
        /// 当てている場所で効果が変わる対象（汚れの無い面など）は、視線先の位置でも確かめる。
        /// </summary>
        private bool CanUseOn(IItemTarget target, ItemData selectedItem)
            => target.CanInteract(selectedItem)
               && (target is not IAimDependentTarget aimed || aimed.HasEffectAt(selectedItem, CurrentHitPoint));

        /// <summary>持ち物で行動が変わる対象は、今の持ち物での行動名を返す。</summary>
        private string PromptOf(IInteractable target)
        {
            if (target == null) return string.Empty;
            return target is IItemDependentPrompt itemDependent
                ? itemDependent.GetInteractPrompt(GetSelectedItem())
                : target.GetInteractPrompt();
        }

        public bool HasPickUpTarget => _currentPickupable != null;
        public string CurrentPickUpPrompt =>
            _currentPickupable != null ? _currentPickupable.GetPickUpPrompt() : string.Empty;
    }
}
