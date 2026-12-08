using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// テレビ。プレイヤーのインタラクトで画面をオンオフでき、
    /// 化け物が見つめ続けると、一定間隔ごとに ToyData の候補から1つ抽選した効果が適用される。
    ///
    /// 画面がついている間だけ遊び相手になり、見つめに来る・たまに殴る・座り込んで視聴する。
    /// その配分は ToyData の遊び方の配分で決める。
    /// 映す絵と音は番組（TvProgramData）が持ち、画面への描画は TvScreenDisplay が受け持つ。
    /// </summary>
    public class TVBehaviour : BaseToyBehaviour
    {
        [Header("番組")]
        [Tooltip("画面がついている間に映す絵と、それに合わせて本体から流す音")]
        [SerializeField] private TvProgramData _program;
        [Tooltip("インタラクトでオン・オフしたときのスイッチ音")]
        [SerializeField] private SoundCue _switchSound;

        [Header("画面")]
        [Tooltip("画面の四角形を持つ Renderer（壊れる前の見た目＝子の Intact の MeshRenderer）")]
        [SerializeField] private Renderer _screenRenderer;

        [Tooltip("Renderer のマテリアルのうち、画面（YourPic）は何番目か。Televisor_90 は 2 番目なので 1")]
        [SerializeField, Min(0)] private int _screenMaterialIndex = 1;

        [Tooltip("画面に差し替えるマテリアル（Materials/Props/TvScreen）")]
        [SerializeField] private Material _screenMaterial;

        private bool _isOn;
        private LoopingSound _soundLoop;
        private TvScreenDisplay _screen;

        /// <summary>見つめ続けている時間。見つめるのをやめた時点で途切れる。</summary>
        private float _watchTimer;

        /// <summary>画面がついている間だけ、化け物が反応しに来る。お世話部屋の外かどうかは基底の CanPlay が見る。</summary>
        public override bool CanTargetPlayAutonomously => _isOn;

        protected override void Awake()
        {
            base.Awake();
            _soundLoop = new LoopingSound(gameObject);
            _screen = new TvScreenDisplay(_screenRenderer, _screenMaterialIndex, _screenMaterial, this);

            if (_program == null) Debug.LogError($"[{name}] テレビの番組が未設定のため、画面も音も出さない。", this);

            // 持っている間は自分（IPickupable）が無効にされ OnEnable / OnDisable が来ないので、
            // 回収・持ち替えでの無効→有効は別のコンポーネント経由で受け取る
            var activation = gameObject.AddComponent<GameObjectActivationRelay>();
            activation.Activated += OnObjectActivated;
            activation.Deactivated += OnObjectDeactivated;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            _screen.Dispose();
        }

        // 回収・持ち替えで非アクティブになっても _isOn は残るため、出し直したら映し直す・鳴らし直す
        private void OnObjectActivated()
        {
            if (_isOn) StartProgram();
        }

        private void OnObjectDeactivated() => _soundLoop.StopImmediately();

        /// <summary>
        /// 見つめている間だけ時間を数え、一定間隔ごとに効果を1つ抽選して適用する。
        /// 見つめる行動そのものは遊ぶステートが決めるため、
        /// ここで距離や向きから「見ていそうか」を推測する必要はない。
        /// </summary>
        public override void OnPlayTick(BaseCaringTargetBehaviour target, ToyPlayAction action, float deltaTime)
        {
            if (!_isOn || !action.IsStare())
            {
                _watchTimer = 0f;
                return;
            }

            _watchTimer += deltaTime;
            if (_watchTimer < _toyData.IntervalEffectSeconds) return;

            _watchTimer = 0f;
            _toyData.ApplyRandomIntervalEffect(target);
        }

        /// <summary>壊れたら電源を切る。画面も音も見つめたときの効果もここで止まる</summary>
        protected override void OnBroken()
        {
            _isOn = false;
            _watchTimer = 0f;
            StopProgram();
        }

        // 仕様：部屋に置き、プレイヤーのインタラクトで画面をオンオフできる。
        // 持っている道具に関わらず操作できる（回収は専用ボタン側で処理する）。壊れたらもう付けられない。
        public override bool CanInteract(ItemData selectedItem) => !IsBroken;

        public override void OnInteract(PlayerInteraction interactor)
        {
            _isOn = !_isOn;
            if (!_isOn) _watchTimer = 0f;
            WorldSoundPlayer.Play(_switchSound, transform.position, this);

            if (_isOn) StartProgram();
            else StopProgram();
        }

        public override string GetInteractPrompt() => _isOn ? "テレビを消す" : "テレビをつける";

        /// <summary>番組を最初から映し、対応する音を流す。絵と音は同時に始め、同じ番組を使うのでずれない。</summary>
        private void StartProgram()
        {
            if (_program == null) return;

            _screen.Show(_program);
            _soundLoop.Play(_program.Sound, this);
        }

        private void StopProgram()
        {
            _screen.Hide();
            _soundLoop.Stop();
        }
    }
}
