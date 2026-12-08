using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// 手に持っている間、使用ボタンでオンオフするレーザーポインター。
    /// 視線先に対象が要らないため、IHeldItemUsable として扱う。
    ///
    /// 入力は PlayerInteraction から受け取る（アイテムが個別に Mouse.current を読むと、
    /// 他の操作との競合に気づけず、持っていない間も反応するため）。
    ///
    /// 照射方向は銃口（_laserOrigin）の forward。描画は LateUpdate で行う。
    /// 手の姿勢は PlayerHands.Update が書き換えるため、Update で撃つと
    /// 1フレーム古い姿勢になり、動かすほどビームと着弾点がずれる。
    /// </summary>
    public class LaserPointerTool : MonoBehaviour, IHeldItemUsable, IPlayTarget
    {
        /// <summary>
        /// いま光を出しているレーザーポインター。消灯・持ち替え・設置で null に戻る。
        ///
        /// 光の点は床や壁に映るだけでコライダーを持たないため、化け物側の
        /// OverlapSphere による遊び道具探索では見つけられない。
        /// 手に持って点けている間だけ存在するものなので、ここから直接参照させる。
        /// </summary>
        public static LaserPointerTool ActiveLaser { get; private set; }

        [Header("References")]
        [Tooltip("レーザービームを描画する LineRenderer（このGameObjectにアタッチ推奨）")]
        [SerializeField] private LineRenderer _lineRenderer;

        [Tooltip("レーザーの起点となるTransform（銃口ダミーなど）。未設定なら this.transform を使用")]
        [SerializeField] private Transform _laserOrigin;

        [Tooltip("着地点に投影する DecalProjector。あらかじめ子オブジェクトとして配置し、" +
                 "非アクティブにしておく（実行時のInstantiateによる読み込みカクつきを避けるため）")]
        [SerializeField] private DecalProjector _decalProjector;

        [Header("Settings")]
        [Tooltip("レーザーが届く距離")]
        [SerializeField] private float _range = 20f;

        [Tooltip("Decal の Width / Height（メートル単位）")]
        [SerializeField] private float _decalSize = 0.1f;

        [Tooltip("Decal の投影の厚み（Size.Z、メートル単位）")]
        [SerializeField] private float _decalDepth = 0.5f;

        [Tooltip("Zファイティング回避のため、サーフェスから法線方向へ浮かせるオフセット（メートル単位）")]
        [SerializeField] private float _decalSurfaceOffset = 0.01f;

        [Header("化け物の反応")]
        [Tooltip("光の点への反応を決める遊び道具データ（LaserPointer.asset）。" +
                 "反応中の効果・遊び時間・遊び方の配分はすべてそちらで設定する")]
        [SerializeField] private ToyData _toyData;

        /// <summary>
        /// 自分自身を撃たないための判定バッファ。毎フレーム確保し直さないよう使い回す。
        /// 化け物の体は部位ごとに当たり判定が2つずつあり、1本の光で何個も当たるため多めに取る
        /// </summary>
        private static readonly RaycastHit[] HitBuffer = new RaycastHit[32];

        /// <summary>光の点の部屋を判定するとき、当たった面から手前に出る距離（m）。壁の厚みより十分小さくする</summary>
        private const float SpotFloorProbeOffset = 0.1f;

        private PlayerInteraction _interactor;
        private bool _isOn;

        /// <summary>最後に光が当たった点がお世話部屋の中か。光が一瞬どこにも当たらない間は直前の値を使う</summary>
        private bool _isSpotInCareRoom;

        private void Awake()
        {
            Assert.IsNotNull(_lineRenderer, "[LaserPointer] LineRendererが未設定。");
            Assert.IsNotNull(_decalProjector, "[LaserPointer] DecalProjectorが未設定。");
            Assert.IsNotNull(_toyData, "[LaserPointer] 遊び道具データが未設定のため、化け物の反応を決められない。");

            if (_decalProjector != null)
            {
                _decalProjector.size = new Vector3(_decalSize, _decalSize, _decalDepth);
                _decalProjector.gameObject.SetActive(false);
            }
        }

        /// <summary>使用ボタンでオンオフを切り替える。視線先の対象は不要なので常に true を返す。</summary>
        public bool OnUsePressed(PlayerInteraction interactor)
        {
            _interactor = interactor;
            _isOn = !_isOn;

            if (_isOn) ActiveLaser = this;
            else TurnOff();

            return true;
        }

        public void OnUseHeld(PlayerInteraction interactor)
        {
            // 押しっぱなしでは何もしない（オンオフは押した瞬間だけ切り替える）
        }

        private void LateUpdate()
        {
            if (!_isOn)
            {
                HideEffects();
                return;
            }

            Transform originTransform = _laserOrigin != null ? _laserOrigin : transform;
            Vector3 origin = originTransform.position;
            Vector3 direction = originTransform.forward;

            if (TryRaycast(origin, direction, out RaycastHit hit))
            {
                ShowLaser(origin, hit.point);
                ShowDecal(hit.point, hit.normal);
                _isSpotInCareRoom = IsSpotInCareRoom(hit);
            }
            else
            {
                // ヒットしない場合はレンジ先端まで線だけ表示し Decal は隠す
                ShowLaser(origin, origin + direction * _range);
                HideDecal();
            }
        }

        /// <summary>
        /// 持ち主自身（プレイヤー本体と、その手に持っているアイテム）は撃ち抜く。
        /// 銃口は持ち主のコライダーのすぐ内側にあるため、除外しないと自分の体に着弾して
        /// ビームが伸びない。PlayerInteraction の視線判定と同じ除外方法にしてある。
        /// </summary>
        private bool TryRaycast(Vector3 origin, Vector3 direction, out RaycastHit nearest)
        {
            nearest = default;
            Transform wielder = _interactor != null ? _interactor.transform : null;
            var ray = new Ray(origin, direction);
            int count = Physics.RaycastNonAlloc(ray, HitBuffer, _range);

            bool found = false;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = HitBuffer[i];
                if (hit.collider == null) continue;
                if (wielder != null && hit.collider.transform.IsChildOf(wielder)) continue;
                // 化け物の体は、視線用の箱ではなく見た目の表面に光の点を置く
                if (!SkinnedBodyColliders.TryResolveRayHit(ray, _range, ref hit)) continue;
                if (hit.distance >= nearestDistance) continue;

                nearestDistance = hit.distance;
                nearest = hit;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// 光の点がお世話部屋の中に当たっているか。
        /// 壁や天井の点は床から離れていて CareRoomArea.Contains がそのままでは床を拾えないため、
        /// 当たった面から少し手前に出て、その真下の床で判定する。手前に出るのは、
        /// 仕切りの壁の外側の面に当たったときに、壁の向こう（お世話部屋）の床を拾わないようにするため。
        /// </summary>
        private bool IsSpotInCareRoom(RaycastHit hit)
        {
            Vector3 front = hit.point + hit.normal * SpotFloorProbeOffset;
            if (TryRaycast(front, Vector3.down, out RaycastHit floor)) return CareRoomArea.Contains(floor.point);

            return CareRoomArea.Contains(front);
        }

        /// <summary>LineRenderer を起点→終点で表示する。</summary>
        private void ShowLaser(Vector3 from, Vector3 to)
        {
            if (_lineRenderer == null) return;
            _lineRenderer.enabled = true;
            _lineRenderer.SetPosition(0, from);
            _lineRenderer.SetPosition(1, to);
        }

        /// <summary>ヒット点のサーフェス法線に沿って DecalProjector を配置する。</summary>
        private void ShowDecal(Vector3 hitPoint, Vector3 hitNormal)
        {
            if (_decalProjector == null) return;

            Transform decalTransform = _decalProjector.transform;
            decalTransform.position = hitPoint + hitNormal * _decalSurfaceOffset;
            decalTransform.rotation = DecalRotation(hitNormal);
            _decalProjector.gameObject.SetActive(true);
        }

        /// <summary>
        /// DecalProjector はローカルZ軸方向へ投影するため、forwardをサーフェスへ向かう
        /// 向き（法線の逆向き）に合わせる。真上／真下など法線がデフォルトのupと平行だと
        /// LookRotationが破綻するため、その時だけ基準を変える
        /// （TouchHandState.PalmToward と同じ対策）。
        /// </summary>
        private static Quaternion DecalRotation(Vector3 hitNormal)
        {
            Vector3 forward = -hitNormal;
            Vector3 up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(forward, up);
        }

        private void HideDecal()
        {
            if (_decalProjector != null) _decalProjector.gameObject.SetActive(false);
        }

        private void HideEffects()
        {
            if (_lineRenderer != null) _lineRenderer.enabled = false;
            HideDecal();
        }

        /// <summary>スロット切替や設置で手から離れた時に、エフェクトだけ残らないようにする。</summary>
        private void OnDisable()
        {
            _isOn = false;
            TurnOff();
        }

        /// <summary>
        /// 消灯し、化け物からの参照も外す。
        /// 参照を残すと、持ち替えたあとも見えない光の点を追いかけ続けてしまう。
        /// </summary>
        private void TurnOff()
        {
            HideEffects();
            _isSpotInCareRoom = false;
            if (ActiveLaser == this) ActiveLaser = null;
        }

        // --- IPlayTarget ---
        // 光の点そのものが遊びの相手になる。追いかける先も見つめる先も Decal の位置。

        public Transform PlayFocus => _decalProjector != null ? _decalProjector.transform : null;

        /// <summary>
        /// 点いている間は遊べる。
        /// Decal が消えるのは光がどこにも当たっていない一瞬だけなので、
        /// それで遊びを打ち切ると反応がぶつ切りになる。最後に当たった位置を追わせる。
        /// お世話部屋の外を照らしている間は遊べない。
        /// </summary>
        public bool CanPlay => _isOn && _decalProjector != null && _isSpotInCareRoom;

        public float AutonomousPlayProbability => _toyData.AutonomousPlayProbability;

        public float PickPlayDuration() => _toyData.PickPlayDuration();

        public ToyPlayAction PickPlayAction() => _toyData.PickPlayAction();

        /// <summary>
        /// 光の点に反応している間の効果を適用します。
        /// 追いかけていても目で追っていても「反応中」なので、遊び方によらず効果を出す。
        /// </summary>
        public void OnPlayTick(BaseCaringTargetBehaviour target, ToyPlayAction action, float deltaTime)
            => _toyData.ApplyContinuousEffects(target, deltaTime);
    }
}
