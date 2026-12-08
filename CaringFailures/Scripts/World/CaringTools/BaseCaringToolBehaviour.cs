using UnityEngine;
using UnityEngine.Serialization;

namespace CaringFailures
{
    /// <summary>
    /// 部屋に設置するタイプの世話道具（空気清浄機・ノレンバ等）の抽象基底クラス。
    /// アイテム案.md では「世話道具系」に分類されるが、「化け物に殴られると壊れる」等の
    /// 耐久度を持つ点は遊び道具（BaseToyBehaviour）と共通の挙動のため、
    /// 同じ形のクラスをCaringToolData用に用意している（データ型が違うだけで、遊び道具ではない）。
    ///
    /// 置いただけでは動かず、インタラクトでスイッチを入れている間だけ動く（IsRunning）。
    /// 回収して置き直してもスイッチの状態は残る。壊れたら止まり、スイッチも入らなくなる。
    /// </summary>
    public abstract class BaseCaringToolBehaviour : MonoBehaviour, IInteractable, IPickupable
    {
        [SerializeField] protected CaringToolData _toolData;
        public CaringToolData Data => _toolData;

        [Header("音")]
        [Tooltip("スイッチを入れた・切ったときの音")]
        [FormerlySerializedAs("_startSound")]
        [SerializeField] private SoundCue _switchSound;

        [Tooltip("動いている間の稼働音（種類は「環境音」）。スイッチを切る・壊れる・回収されると止まる")]
        [SerializeField] private SoundCue _runningSound;

        private LoopingSound _runningLoop;
        private BreakableObject _breakable;

        /// <summary>スイッチが入っているか</summary>
        public bool IsOn { get; private set; }

        /// <summary>
        /// 実際に動いているか。スイッチが入っていて、部屋に置かれていて（手に持たれている間はこのコンポーネントごと
        /// 無効化される：HeldItemMount）、壊れていない間だけ。
        /// </summary>
        public bool IsRunning => IsOn && isActiveAndEnabled && !IsBroken;

        /// <summary>
        /// お世話部屋の中に置かれているか。外に置いた道具は化け物も部屋の環境も相手にしないため、
        /// 化け物の反応と、部屋に効く効果（空気清浄機など）はこれを見る。
        /// </summary>
        public bool IsInCareRoom => CareRoomArea.Contains(transform.position);

        /// <summary>壊れているか。耐久値の管理は BreakableObject が持つ</summary>
        public bool IsBroken
        {
            get
            {
                if (_breakable == null) _breakable = GetComponent<BreakableObject>();
                return _breakable != null && _breakable.IsBroken;
            }
        }

        protected virtual void Awake()
        {
            _runningLoop = new LoopingSound(gameObject);
            _breakable = GetComponent<BreakableObject>();
            if (_breakable != null) _breakable.OnBroken += StopRunningSound;
        }

        protected virtual void OnEnable() => RefreshRunningSound();

        protected virtual void OnDisable() => _runningLoop.StopImmediately();

        protected virtual void OnDestroy()
        {
            if (_breakable != null) _breakable.OnBroken -= StopRunningSound;
        }

        private void StopRunningSound() => _runningLoop.Stop();

        private void RefreshRunningSound()
        {
            if (IsRunning) _runningLoop.Play(_runningSound, this);
            else _runningLoop.Stop();
        }

        // 回収は専用ボタン（IPickupable）で行い、インタラクトはスイッチの入り切りに使う。
        // 持っている道具に関わらず操作できる。
        public virtual bool CanInteract(ItemData selectedItem) => !IsBroken;

        public virtual void OnInteract(PlayerInteraction interactor)
        {
            IsOn = !IsOn;
            WorldSoundPlayer.Play(_switchSound, transform.position, this);
            RefreshRunningSound();
        }

        public virtual void OnInteractHold(PlayerInteraction interactor)
        {
        }

        public virtual string GetInteractPrompt()
        {
            string itemName = _toolData != null ? _toolData.ItemName : name;
            return IsOn ? $"{itemName}のスイッチを切る" : $"{itemName}のスイッチを入れる";
        }

        /// <summary>
        /// この世話道具をインベントリに回収する（拾う演出の開始）。素手か道具を持っているかは問わない。
        /// 壊れた道具は回収できない（破片はゴミ袋で回収する）。
        /// </summary>
        public virtual bool TryPickUp(PlayerInteraction interactor)
            => !IsBroken && ItemPickup.TryPickUp(gameObject, _toolData, interactor);

        public virtual string GetPickUpPrompt()
            => _toolData != null ? $"{_toolData.ItemName}を回収する" : "回収する";

        /// <summary>
        /// 世話対象が反応（見つめる・殴る）の対象にしてよい道具かどうか。
        /// 世話対象側が特定の道具クラスを直接知らなくて済むよう、道具側で申告する。
        /// </summary>
        public virtual bool CanTargetReact => false;

        /// <summary>
        /// 世話対象に殴られたときの処理。
        /// 効果量に性格やステータスの補正を掛けられるよう、殴った世話対象を受け取る。
        /// </summary>
        public virtual void OnHitByMonster(BaseCaringTargetBehaviour attacker)
        {
            // 耐久値の管理は BreakableObject が一手に引き受ける。
            // ここでも減らすと、同じ物の耐久が2系統になって噛み合わなくなる。
        }
    }
}
