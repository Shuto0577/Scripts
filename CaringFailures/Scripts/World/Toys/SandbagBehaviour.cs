using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// サンドバッグ。殴られるたびに ToyData の「殴られた1回ごとの効果」が適用される。
    /// 遊び時間中はひたすら殴り続けられる想定のため、遊び方の配分も ToyData 側で叩く一択にしておく。
    ///
    /// 床に据える置物のため、物理は ItemPhysicsSetup の KnockbackOnly 区分を選ぶこと
    /// （殴られると動くが、転がったり倒れたりしない）。
    /// Swinging は天井から吊るす物のための区分で、置物に選ぶと実行時に HingeJoint が付き、
    /// 押されただけで暴れる挙動になる。殴られたときののけぞりは SandbagLean が見た目で行う。
    /// </summary>
    public class SandbagBehaviour : BaseToyBehaviour
    {
        [Header("演出")]
        [Tooltip("殴られたときの音")]
        [SerializeField] private SoundCue _hitSound;

        [Tooltip("殴られたときに支点でのけぞらせる部品（同じオブジェクトの SandbagLean）")]
        [SerializeField] private SandbagLean _lean;

        public override bool CanTargetPlayAutonomously => true;

        protected override void Awake()
        {
            base.Awake();
            if (_lean == null)
            {
                Debug.LogError($"[SandbagBehaviour] {name} の Lean が未設定のため、殴られてものけぞらない。" +
                               "同じオブジェクトの SandbagLean を割り当てること。", this);
            }
        }

        /// <summary>
        /// 殴られたときの処理。パラメータ効果は基底クラスが ToyData から適用するため、ここでは音とのけぞりを足す。
        /// 突き動かされる勢いは AttackHitResolver が拳と物の衝突として計算する（重いので少ししか動かない）。
        /// </summary>
        public override void OnTargetPlay(BaseCaringTargetBehaviour target)
        {
            base.OnTargetPlay(target);
            WorldSoundPlayer.Play(_hitSound, transform.position, this);
            if (_lean != null) _lean.KickAwayFrom(target.transform.position);
        }

        // 回収は専用ボタン（IPickupable）で行うため、インタラクト系の実装は不要。
    }
}
