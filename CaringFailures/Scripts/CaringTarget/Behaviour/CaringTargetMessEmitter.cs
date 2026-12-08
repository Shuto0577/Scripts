using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象自身が撒き散らす汚れの発生元。食べこぼし・排泄の飛び散り・食い散らかしのゴミ・地団太で欠けた床の破片を出す。
    ///
    /// 汚すのは世話対象なので、発生も世話対象が持つ。
    /// 部屋側（RoomDirtSpawner）に持たせると、口や尻の位置が分からず
    /// 「足元から湧く」表現しかできなくなる。
    ///
    /// 液体は自前の LiquidSplashEmitter から飛ばす（RequireComponent で自動的に付く）。
    /// </summary>
    [RequireComponent(typeof(LiquidSplashEmitter))]
    public class CaringTargetMessEmitter : MonoBehaviour
    {
        [Header("発生位置")]
        [Tooltip("食べこぼしが出る位置（口）。未設定なら足元から Mouth Height だけ上")]
        [SerializeField] private Transform _mouth;

        [Tooltip("排泄物が出る位置（尻）。未設定なら足元から Rear Height だけ上")]
        [SerializeField] private Transform _rear;

        [Tooltip("口の位置が未設定の場合に使う高さ")]
        [SerializeField] private float _mouthHeight = 1.3f;

        [Tooltip("尻の位置が未設定の場合に使う高さ")]
        [SerializeField] private float _rearHeight = 0.5f;

        [Header("飛ぶ向き（世話対象から見たローカル方向）")]
        [Tooltip("食べこぼしが飛ぶ向き。前に少し落とす想定")]
        [SerializeField] private Vector3 _spillDirection = new Vector3(0f, -0.4f, 1f);

        [Tooltip("排泄物が飛ぶ向き。真下に落として跳ねさせる想定")]
        [SerializeField] private Vector3 _excreteDirection = new Vector3(0f, -1f, 0.2f);

        [Header("量")]
        [Tooltip("食べこぼし1回で飛ぶ液体の数")]
        [SerializeField] private int _spillDropletCount = 10;

        [Tooltip("排泄1回で飛ぶ液体の数")]
        [SerializeField] private int _excreteDropletCount = 8;

        [Header("汚れの種別")]
        [Tooltip("食べこぼしの汚れ。未設定なら DirtSystem の既定が使われる")]
        [SerializeField] private DirtProfile _spillProfile;

        [Tooltip("排泄の汚れ。未設定なら DirtSystem の既定が使われる")]
        [SerializeField] private DirtProfile _excreteProfile;

        [Header("ゴミ")]
        [Tooltip("食い散らかしで落ちるゴミのプレハブ（GarbageBehaviour を付けたもの）")]
        [SerializeField] private GameObject _garbagePrefab;

        [Tooltip("食い散らかし1回で落ちるゴミの数")]
        [SerializeField] private int _garbageCount = 1;

        [Tooltip("ゴミが散らばる範囲の半径")]
        [SerializeField] private float _garbageScatterRadius = 0.5f;

        [Header("地団太の破片")]
        [Tooltip("地団太で床を叩いたとき落ちる、床・壁の欠けた破片のプレハブ（GarbageBehaviour を付けたもの）。未設定なら破片は出ない")]
        [SerializeField] private GameObject _stompDebrisPrefab;

        [Tooltip("左手のボーン。直前に振り下ろした方の手（床を叩いた方）の下から破片を飛ばす。未設定なら子から「Hand.L」を探す")]
        [SerializeField] private Transform _leftHand;

        [Tooltip("右手のボーン。未設定なら子から「Hand.R」を探す")]
        [SerializeField] private Transform _rightHand;

        [Tooltip("床を1回叩くごとに飛び散る破片の数")]
        [SerializeField] private int _stompDebrisCount = 1;

        [Tooltip("破片が飛び出す速さ（m/s）の最小・最大。叩いた所から外側へ跳ねる")]
        [SerializeField] private Vector2 _stompDebrisSpeed = new Vector2(1.5f, 3f);

        [Tooltip("飛び出す向きの上向きの強さ。0で床を這うように、1で斜め45度に跳ねる")]
        [SerializeField, Range(0f, 2f)] private float _stompDebrisUpward = 0.8f;

        [Tooltip("床を叩いた所に出すエフェクト（土埃・細かい欠片の ParticleSystem）。未設定なら出さない")]
        [SerializeField] private ParticleSystem _stompImpactEffect;

        private LiquidSplashEmitter _splashEmitter;

        /// <summary>
        /// 汚れを出したときに、世話対象の足元の位置を渡して発火する。
        /// 自分が出した直後の汚れで清潔度が下がらないようにする猶予（CaringTargetParameters）が購読する。
        /// </summary>
        public event System.Action<Vector3> MessMade;

        private void Awake()
        {
            _splashEmitter = GetComponent<LiquidSplashEmitter>();

            // 破片もエフェクトも無ければ叩いた位置は要らないので、ボーンを探さない（地団太の無い種類で警告を出さない）
            if (_stompDebrisPrefab != null || _stompImpactEffect != null)
            {
                if (_leftHand == null) _leftHand = FindChildByName(LeftHandBoneName);
                if (_rightHand == null) _rightHand = FindChildByName(RightHandBoneName);
            }
        }

        /// <summary>食べこぼし。液体を口から飛ばし、食い散らかしのゴミを足元へ落とす。どの餌でも同じ。</summary>
        public void SpillFood()
        {
            Emit(_mouth, _mouthHeight, _spillDirection, _spillDropletCount, _spillProfile);
            SpillGarbage();
            MessMade?.Invoke(transform.position);
        }

        /// <summary>排泄の飛び散りを出す。排泄物の塊そのものは呼び出し側が生成する。</summary>
        public void SplashExcrement()
        {
            Emit(_rear, _rearHeight, _excreteDirection, _excreteDropletCount, _excreteProfile);
            MessMade?.Invoke(transform.position);
        }

        /// <summary>食い散らかしのゴミを足元へ落とす。食べこぼし（SpillFood）から呼ばれる。</summary>
        public void SpillGarbage()
        {
            if (_garbagePrefab == null) return;

            for (int i = 0; i < _garbageCount; i++)
            {
                Vector2 offset = Random.insideUnitCircle * _garbageScatterRadius;
                var position = transform.position + new Vector3(offset.x, 0f, offset.y);
                // 部屋のゴミ量は、ゴミ自身が出現時に足し、拾われたときに同じ量を引く（GarbageBehaviour）
                Instantiate(_garbagePrefab, position, Quaternion.identity);
            }
        }

        /// <summary>
        /// 地団太で床を叩いたコマに置く AnimationEvent の受け口。叩いた手の下へ破片（ゴミ）を落とす。
        /// 部屋の床や壁そのものは壊さない（壊れるのは耐久値が0になった物だけ）。欠けた破片だけが出る。
        /// </summary>
        public void StompImpact()
        {
            Vector3 hand = StrikingHandPosition();
            var impact = new Vector3(hand.x, transform.position.y, hand.z);

            if (_stompImpactEffect != null)
                WorldEffectPlayer.Play(_stompImpactEffect, impact, Quaternion.LookRotation(Vector3.up), this);

            if (_stompDebrisPrefab == null) return;

            for (int i = 0; i < _stompDebrisCount; i++)
            {
                // 外側へ跳ねる向き。真上に近いと積み重なって見えるため、水平方向はどこかへ必ず向ける
                Vector2 flat = Random.insideUnitCircle.normalized;
                var direction = new Vector3(flat.x, _stompDebrisUpward, flat.y).normalized;

                // 床に埋まらないよう、足元の高さから少し浮かせて出す
                Vector3 position = impact + Vector3.up * DebrisSpawnHeight + direction * DebrisSpawnOffset;

                // 部屋のゴミ量は、ゴミ自身が出現時に足し、拾われたときに同じ量を引く（GarbageBehaviour）
                GameObject debris = Instantiate(_stompDebrisPrefab, position, Random.rotation);
                Launch(debris, direction);
            }

            MessMade?.Invoke(transform.position);
        }

        /// <summary>破片を出す高さ（床から, m）。床にめり込んで生成されると物理で弾け飛ぶため</summary>
        private const float DebrisSpawnHeight = 0.1f;

        /// <summary>破片を叩いた所からずらして出す距離（m）。全部が一点から出ると互いに押し合って弾けるため</summary>
        private const float DebrisSpawnOffset = 0.1f;

        /// <summary>破片の回転の速さの上限（rad/s）。転がりながら飛ぶように見せる</summary>
        private const float DebrisMaxSpin = 15f;

        private void Launch(GameObject debris, Vector3 direction)
        {
            // 物理の設定（ItemPhysicsSetup）は Awake で Rigidbody を付けるため、Instantiate の直後には付いている
            var body = debris.GetComponent<Rigidbody>();
            if (body == null || body.isKinematic)
            {
                Debug.LogWarning($"[{name}] 地団太の破片「{_stompDebrisPrefab.name}」が物理で動かない設定のため、飛び散らずその場に出る。" +
                                 "ItemPhysicsSetup の Behavior を RollFree にすること。", _stompDebrisPrefab);
                return;
            }

            float speed = Random.Range(Mathf.Min(_stompDebrisSpeed.x, _stompDebrisSpeed.y), Mathf.Max(_stompDebrisSpeed.x, _stompDebrisSpeed.y));
            body.linearVelocity = direction * speed;
            body.angularVelocity = Random.insideUnitSphere * DebrisMaxSpin;
        }

        /// <summary>
        /// 床を叩いた手の位置。直前に一番大きく振り下ろした（高さが下がった）方の手とする。
        ///
        /// 「低い方の手」で選ぶと、左が丸い手・右が長いトゲで形が違うため、
        /// 手首の高さがいつも同じ側で低くなり、片腕からしか破片が出なかった。
        /// 叩きつける動きそのもの（振り下ろし）で見分ければ、手の形に左右されない。
        /// </summary>
        private Vector3 StrikingHandPosition()
        {
            if (_leftHand != null && _rightHand != null)
                return _leftHandHistory.Drop(_leftHand) >= _rightHandHistory.Drop(_rightHand) ? _leftHand.position : _rightHand.position;
            if (_leftHand != null) return _leftHand.position;
            if (_rightHand != null) return _rightHand.position;
            return transform.position + transform.forward * FallbackImpactDistance;
        }

        private readonly HandHeightHistory _leftHandHistory = new HandHeightHistory();
        private readonly HandHeightHistory _rightHandHistory = new HandHeightHistory();

        private void LateUpdate()
        {
            if (_leftHand != null) _leftHandHistory.Record(_leftHand.position.y);
            if (_rightHand != null) _rightHandHistory.Record(_rightHand.position.y);
        }

        /// <summary>
        /// 手の高さの直近の記録。直前の一定時間で一番高かった所から今までに、どれだけ下がったかを出す。
        /// </summary>
        private sealed class HandHeightHistory
        {
            /// <summary>振り下ろしを見る時間（秒）。叩きつける一振りが収まる長さ</summary>
            private const float Window = 0.35f;

            private const int Capacity = 64;
            private readonly float[] _heights = new float[Capacity];
            private readonly float[] _times = new float[Capacity];
            private int _next;
            private int _count;

            public void Record(float height)
            {
                _heights[_next] = height;
                _times[_next] = Time.time;
                _next = (_next + 1) % Capacity;
                if (_count < Capacity) _count++;
            }

            public float Drop(Transform hand)
            {
                float peak = hand.position.y;
                for (int i = 0; i < _count; i++)
                {
                    int index = (_next - 1 - i + Capacity) % Capacity;
                    if (Time.time - _times[index] > Window) break;
                    peak = Mathf.Max(peak, _heights[index]);
                }

                return peak - hand.position.y;
            }
        }

        /// <summary>手のボーンが未設定のとき、破片を落とす体の前方の距離（m）</summary>
        private const float FallbackImpactDistance = 0.5f;

        private const string LeftHandBoneName = "Hand.L";
        private const string RightHandBoneName = "Hand.R";

        private Transform FindChildByName(string boneName)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == boneName) return child;
            }

            Debug.LogWarning($"[{name}] 手のボーン「{boneName}」が見つからないため、地団太の破片は体の前に落とす。" +
                             "CaringTargetMessEmitter の手の欄に割り当てること。", this);
            return null;
        }

        private void Emit(Transform socket, float fallbackHeight, Vector3 localDirection, int count,
            DirtProfile profile)
        {
            Vector3 origin = socket != null ? socket.position : transform.position + Vector3.up * fallbackHeight;
            Vector3 direction = transform.TransformDirection(localDirection.normalized);

            _splashEmitter.Emit(origin, direction, count, profile);
        }

        private void OnValidate()
        {
            _mouthHeight = Mathf.Max(0f, _mouthHeight);
            _rearHeight = Mathf.Max(0f, _rearHeight);
            _spillDropletCount = Mathf.Max(0, _spillDropletCount);
            _excreteDropletCount = Mathf.Max(0, _excreteDropletCount);
            _garbageCount = Mathf.Max(0, _garbageCount);
            _stompDebrisCount = Mathf.Max(0, _stompDebrisCount);
            _stompDebrisSpeed = Vector2.Max(_stompDebrisSpeed, Vector2.zero);

            if (_spillDirection == Vector3.zero) _spillDirection = Vector3.forward;
            if (_excreteDirection == Vector3.zero) _excreteDirection = Vector3.down;
        }
    }
}
