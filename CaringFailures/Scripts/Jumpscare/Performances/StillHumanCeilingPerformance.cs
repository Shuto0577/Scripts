using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 天井に逆さで張り付いた化け物が、プレイヤーを円状に取り囲んで見下ろし続ける演出。
    ///
    /// 輪の中心は常にプレイヤーの立ち位置の真上。高さは Caring Target Anchor の Y を使う。
    /// アンカーの水平位置は使わないので、プレイヤーの真上に置いてよい。
    /// アンカーが決めるのは「天井の高さ」と「逆さの姿勢」の2つだけで、
    /// 輪の大きさは Ring Radius の数値で決める。
    ///
    /// 本体も輪の一員として 0 番目の席に置き、残りの席を見た目だけの複製で埋める。
    /// 各席の角度ぶんだけアンカーの姿勢を鉛直軸まわりに回すので、全員が同じ逆さ具合で揃う。
    /// モデルの前方向はプレハブによって違うため、体が輪の中心を向くまでの差は
    /// Body Yaw Offset で一度だけ合わせる（全員が同じだけ回るので調整は1回で済む）。
    ///
    /// 天井には NavMesh が無いため、本体の配置だけは NavMeshAgent を経由しない
    /// （PlacesTargetOffNavMesh。実際の置き換えは JumpscareStage が行う）。
    ///
    /// 体は固定のまま、プレイヤーを追うのは首だけにする。
    /// 複製は AI を持たない見た目だけのプレハブで、首の注視は CaringTargetVisualCopy が受け持つ。
    /// </summary>
    public class StillHumanCeilingPerformance : StillHumanPerformance
    {
        [Header("囲む配置")]
        [Tooltip("輪を埋める見た目だけの化け物。Animator・メッシュ・注視の Rig だけを持ち、" +
                 "ルートに CaringTargetVisualCopy を付けたプレハブ")]
        [SerializeField] private GameObject _ringCopyPrefab;

        [Tooltip("輪に並ぶ総数。本体もこの数に含まれ、残りが複製で埋まる")]
        [SerializeField] private int _ringCount = 8;

        [Tooltip("輪の半径（メートル）。プレイヤーの真上を中心とした円の大きさ")]
        [SerializeField] private float _ringRadius = 3.5f;

        [Tooltip("本体を置く方角（度）。0でプレイヤーの立ち位置から見た正面（+Z）")]
        [SerializeField] private float _ringStartAngle = 0f;

        [Tooltip("体の向きの補正（度）。輪の中心を向くまでここを回す。" +
                 "モデルの前方向がプレハブごとに違うため、ここだけは見ながら合わせる")]
        [SerializeField] private float _bodyYawOffset = 0f;

        [Header("プレイヤーの行動範囲")]
        [Tooltip("輪の内側へプレイヤーを閉じ込める担当。未設定なら閉じ込めない")]
        [SerializeField] private JumpscarePlayerConfiner _confiner;

        [Tooltip("輪の縁から内側へ空ける余白（メートル）。真下から見上げる形にならないようにする")]
        [SerializeField] private float _confineMargin = 0.8f;

        [Tooltip("天井に張り付かせたときに意外と身長が低く迫力が無いので、ここでモデルのScaleを変えてプレイヤーの目線を合わせる。これは本体と偽物両方に適用され、演出終了後にもとに戻る。")]
        [SerializeField] private float _modelScale = 1.5f;

        /// <summary>
        /// 輪を埋める複製。演出のたびに作り直さず、使い回す。
        /// 化け物1体は Animator・Rig・スキンメッシュを丸ごと持つ重い塊なので、
        /// 演出の開始フレームに7体まとめて Instantiate すると、その瞬間に大きく止まっていた。
        /// </summary>
        private readonly List<CaringTargetVisualCopy> _ringCopies = new List<CaringTargetVisualCopy>();

        public override bool PlacesTargetOffNavMesh => true;

        /// <summary>輪の中心。プレイヤーの立ち位置の真上、アンカーと同じ高さ。</summary>
        private Vector3 RingCenter => new Vector3(
            PlayerAnchor.position.x,
            CaringTargetAnchor.position.y,
            PlayerAnchor.position.z);

        /// <summary>本体は輪の 0 番目に置く。JumpscareStage がここを呼ぶ。</summary>
        public override void GetCaringTargetPose(out Vector3 position, out Quaternion rotation)
            => GetSlotPose(0, out position, out rotation);

        protected override void OnStillHumanBegin()
        {
            SpawnRing();

            if (_confiner != null)
                _confiner.Begin(PlayerAnchor.position, Mathf.Max(0.1f, _ringRadius - _confineMargin));

            ApplyScale(_modelScale);
        }

        protected override void OnStillHumanEnd()
        {
            if (_confiner != null) _confiner.End();
            ApplyScale(1f);
            DespawnRing();
        }

        /// <summary>
        /// 輪の席の姿勢。
        /// 位置は中心から席の角度へ半径ぶん伸ばした点、角度はアンカーの姿勢を同じだけ回したもの。
        /// 逆さ具合はアンカーから引き継ぐので、全員の姿勢が必ず揃う。
        /// </summary>
        private void GetSlotPose(int index, out Vector3 position, out Quaternion rotation)
        {
            float angle = _ringStartAngle + 360f / Mathf.Max(1, _ringCount) * index;
            Quaternion spin = Quaternion.AngleAxis(angle, Vector3.up);

            position = RingCenter + spin * (Vector3.forward * _ringRadius);
            rotation = Quaternion.AngleAxis(angle + _bodyYawOffset, Vector3.up) * CaringTargetAnchor.rotation;
        }

        /// <summary>シーンの読み込み時に複製を作っておき、演出の開始時には並べて表示するだけにする。</summary>
        private void Start()
        {
            PrewarmRing();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            foreach (CaringTargetVisualCopy copy in _ringCopies)
            {
                if (copy != null) Destroy(copy.gameObject);
            }
            _ringCopies.Clear();
        }

        private void PrewarmRing()
        {
            if (_ringCount <= 1 || _ringCopies.Count > 0) return;

            if (_ringCopyPrefab == null)
            {
                Debug.LogError($"[{name}] 輪を埋めるプレハブが未設定のため、本体1体しか並ばない。", this);
                return;
            }

            for (int i = 1; i < _ringCount; i++)
            {
                // 親を付けない。この演出オブジェクトのスケールを巻き込むと、
                // 本体と同じ姿勢で置いたはずの複製だけ大きさがずれる。
                // 有効なまま作って初期化（Awake）を今のうちに済ませ、すぐ隠す
                GameObject instance = Instantiate(_ringCopyPrefab);
                instance.name = $"{_ringCopyPrefab.name}_{i}";

                var visualCopy = instance.GetComponent<CaringTargetVisualCopy>();
                if (visualCopy == null)
                {
                    Debug.LogError($"[{name}] {_ringCopyPrefab.name} のルートに CaringTargetVisualCopy が無いため、" +
                                   "複製が首でプレイヤーを追えない。", this);
                    Destroy(instance);
                    return;
                }

                instance.SetActive(false);
                _ringCopies.Add(visualCopy);
            }
        }

        private void SpawnRing()
        {
            // 演出オブジェクトが読み込み時に無効だった場合はここで作る（初回だけ重くなる）
            PrewarmRing();

            PlayerStats player = Target.TargetPlayer;
            if (player == null)
            {
                Debug.LogError($"[{name}] 世話対象にプレイヤーの参照が無いため、複製が誰も見つめない。", this);
            }

            for (int i = 0; i < _ringCopies.Count; i++)
            {
                GetSlotPose(i + 1, out Vector3 position, out Quaternion rotation);

                CaringTargetVisualCopy copy = _ringCopies[i];
                copy.transform.SetPositionAndRotation(position, rotation);
                copy.gameObject.SetActive(true);
                copy.BeginGazingAt(player);
            }
        }

        private void ApplyScale(float scale)
        {
            var size = new Vector3(scale, scale, scale);
            StillHuman.transform.localScale = size;
            foreach (var copy in _ringCopies)
            {
                copy.transform.localScale = size;
            }
        }

        private void DespawnRing()
        {
            foreach (CaringTargetVisualCopy copy in _ringCopies)
            {
                if (copy != null) copy.gameObject.SetActive(false);
            }
        }
    }
}
