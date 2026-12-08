using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 部屋に置く遊び道具の基底クラス。
    ///
    /// パラメータ効果の量・遊び時間・遊び方の配分・耐久度はすべて ToyData が持つ。
    /// ここから下の派生クラスが受け持つのは「いつ効果を出すか」という条件だけで、
    /// 効果量を SerializeField で持ってはいけない（設定場所が2か所に割れて噛み合わなくなる）。
    /// パラメータに影響しない見た目の調整値（音など）だけは持ってよい。
    /// 叩かれたときに動く勢いは AttackHitResolver が重さと材質から計算する。
    /// </summary>
    public abstract class BaseToyBehaviour : MonoBehaviour, IInteractable, IPickupable, IPlayTarget
    {
        [SerializeField] protected ToyData _toyData;
        public ToyData Data => _toyData;

        protected virtual void Awake()
        {
            Assert.IsNotNull(_toyData, $"[{name}] 遊び道具データが未設定のため、効果も耐久度も決められない。");

            _breakable = GetComponent<BreakableObject>();
            if (_breakable != null) _breakable.OnBroken += OnBroken;
        }

        protected virtual void OnDestroy()
        {
            if (_breakable != null) _breakable.OnBroken -= OnBroken;
        }

        /// <summary>
        /// 壊れた瞬間に一度だけ呼ばれる。電源の入る道具（ラジカセ・テレビ）は、ここで音と効果を止める。
        /// 止めないと、砕けた見た目のまま音楽が流れ、効果も出続ける。
        /// </summary>
        protected virtual void OnBroken()
        {
        }

        public abstract bool CanTargetPlayAutonomously { get; }

        /// <summary>
        /// お世話部屋の中に置かれているか。外に置いた道具は遊び相手にならず（CanPlay）、
        /// 電源の入る道具（ラジカセ・テレビ）の継続効果も出さない。
        /// </summary>
        protected bool IsInCareRoom => CareRoomArea.Contains(transform.position);

        /// <summary>
        /// 壊れてしまって、もう遊び相手にならないか。
        /// メッシュ破壊で壊れる道具は GameObject が残り続けるため、
        /// これを見ないと壊れた道具で遊び続けてしまう。
        /// </summary>
        public bool IsBroken
        {
            get
            {
                if (_breakable == null) _breakable = GetComponent<BreakableObject>();
                return _breakable != null && _breakable.IsBroken;
            }
        }

        private BreakableObject _breakable;

        /// <summary>化け物がこの道具で自律的に遊ぼうとする確率。</summary>
        public float AutonomousPlayProbability => _toyData.AutonomousPlayProbability;

        // --- IPlayTarget ---

        /// <summary>道具そのものを見つめ、そこへ近づく。</summary>
        public Transform PlayFocus => transform;

        /// <summary>
        /// 遊び相手になれるか。
        /// 回収された道具は Destroy されず非アクティブになるだけなので、
        /// アクティブかどうかも見ないとインベントリの中の道具を追いかけてしまう。
        /// お世話部屋の外に置かれた道具では遊ばない。外に置けば壊されずに効果だけ得られる、というズルを防ぐため。
        /// 遊んでいる最中も毎フレーム見るので、部屋の外へ転がり出たらそこで遊ぶのをやめる。
        /// </summary>
        public bool CanPlay => isActiveAndEnabled && !IsBroken && CanTargetPlayAutonomously && IsInCareRoom;

        public float PickPlayDuration() => _toyData.PickPlayDuration();

        public ToyPlayAction PickPlayAction() => _toyData.PickPlayAction();

        /// <summary>
        /// 遊ばれている間、毎フレーム呼ばれる。
        /// 「見つめられている間だけ効果が出る」といった継続効果を持つ道具がオーバーライドし、
        /// 条件を満たしているときに ToyData の Apply〜 を呼ぶ。
        /// </summary>
        public virtual void OnPlayTick(BaseCaringTargetBehaviour target, ToyPlayAction action, float deltaTime)
        {
        }

        /// <summary>
        /// 化け物の腕が実際に当たったときに呼ばれる。
        /// 既定で「殴られた1回ごとの効果」を適用するため、
        /// 叩かれても何も起きない道具（人形・ラジカセ・テレビ）はその効果を空にしておけばよい。
        /// 叩かれたときの音など、道具ごとの反応を足したい道具だけがオーバーライドする。
        /// </summary>
        public virtual void OnTargetPlay(BaseCaringTargetBehaviour target)
        {
            _toyData.ApplyStrikeEffects(target);
        }

        // 回収は専用ボタン（IPickupable）で行うため、インタラクトは
        // ラジカセ・テレビのように別の機能を持つ道具だけがオーバーライドする。
        public virtual bool CanInteract(ItemData selectedItem) => false;

        public virtual void OnInteract(PlayerInteraction interactor)
        {
        }

        public virtual void OnInteractHold(PlayerInteraction interactor)
        {
        }

        public virtual string GetInteractPrompt() => string.Empty;

        /// <summary>
        /// この遊び道具をインベントリに回収する（拾う演出の開始）。素手か道具を持っているかは問わない。
        /// 壊れた道具は回収できない（破片はゴミ袋で回収する）。
        /// </summary>
        public virtual bool TryPickUp(PlayerInteraction interactor)
            => !IsBroken && ItemPickup.TryPickUp(gameObject, _toyData, interactor);

        public virtual string GetPickUpPrompt() => $"{_toyData.ItemName}を回収する";
    }
}
