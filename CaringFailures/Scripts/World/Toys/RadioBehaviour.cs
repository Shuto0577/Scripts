using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ラジカセ（P.R.C.P）。プレイヤーのインタラクトで音楽をオンオフでき、
    /// 鳴っている間ずっと ToyData の継続効果が適用される（化け物が遊んでいるかどうかは問わない）。
    /// 噴火中の化け物にはうるさく感じられるため、噴火中の追加効果も適用する。
    ///
    /// 鳴っている間だけ遊び相手になり、化け物は見つめに来て、たまに殴って壊そうとする。
    /// 見つめる・殴るの配分は ToyData の遊び方の配分で決める。
    /// </summary>
    public class RadioBehaviour : BaseToyBehaviour
    {
        [Header("音")]
        [Tooltip("オンの間、本体から流れる音楽（種類は「環境音」。部屋の中で鳴っている音なので BGM ではない）")]
        [SerializeField] private SoundCue _music;
        [Tooltip("インタラクトでオン・オフしたときのスイッチ音")]
        [SerializeField] private SoundCue _switchSound;

        private bool _isOn;
        private BaseCaringTargetBehaviour _target;
        private LoopingSound _musicLoop;

        /// <summary>音楽が鳴っている間だけ、化け物が反応しに来る。お世話部屋の外かどうかは基底の CanPlay が見る。</summary>
        public override bool CanTargetPlayAutonomously => _isOn;

        protected override void Awake()
        {
            base.Awake();
            _musicLoop = new LoopingSound(gameObject);

            // 持っている間は自分（IPickupable）が無効にされ OnEnable / OnDisable が来ないので、
            // 回収・持ち替えでの無効→有効は別のコンポーネント経由で受け取る
            var activation = gameObject.AddComponent<GameObjectActivationRelay>();
            activation.Activated += OnObjectActivated;
            activation.Deactivated += OnObjectDeactivated;
        }

        // 回収・持ち替えで非アクティブになると AudioSource が止まるが _isOn は残るため、出し直したら鳴らし直す
        private void OnObjectActivated()
        {
            if (_isOn) _musicLoop.Play(_music, this);
        }

        private void OnObjectDeactivated() => _musicLoop.StopImmediately();

        private void Update()
        {
            if (!_isOn || !IsInCareRoom) return;

            // 音楽は鳴らし続けるが、効果は世話時間中だけ。照明をつける前・ジャンプスケア演出中・退勤後は世話時間に含めない
            if (!GameStateMachine.IsCaringPhaseActive) return;

            // 世話対象は世話フェーズ中に1体しかいないため、初回に探して使い回す
            if (_target == null) _target = FindAnyObjectByType<BaseCaringTargetBehaviour>();
            if (_target == null) return;

            float dt = Time.deltaTime;
            _toyData.ApplyContinuousEffects(_target, dt);

            if (_target.StatusController.HasStatus(StatusType.Eruption))
                _toyData.ApplyEruptionExtraEffects(_target, dt);
        }

        /// <summary>壊れたら電源を切る。音楽も継続効果（Update）もここで止まる</summary>
        protected override void OnBroken()
        {
            _isOn = false;
            _musicLoop.Stop();
        }

        // 仕様：部屋に置き、プレイヤーのインタラクトで音楽をオンオフできる。
        // 持っている道具に関わらず操作できる（回収は専用ボタン側で処理する）。壊れたらもう付けられない。
        public override bool CanInteract(ItemData selectedItem) => !IsBroken;

        public override void OnInteract(PlayerInteraction interactor)
        {
            _isOn = !_isOn;
            WorldSoundPlayer.Play(_switchSound, transform.position, this);

            if (_isOn) _musicLoop.Play(_music, this);
            else _musicLoop.Stop();
        }

        public override string GetInteractPrompt() => _isOn ? "ラジカセを消す" : "ラジカセをつける";
    }
}
