using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using Object = UnityEngine.Object;

namespace CaringFailures
{
    /// <summary>
    /// 複数のHitDetectorを管理し、アニメーションイベントから当たり判定を切り替える。
    /// 世話対象のルートオブジェクトにアタッチする。
    /// Animatorのアニメーションイベントから以下のメソッドを呼び出す。
    ///   EnableDetector(int)  EnableAllDetectors()  DisableDetector(int)  DisableAllDetectors()
    ///
    /// ダメージ量は BaseCaringTargetBehaviour.CalculateDamageToPlayer()（物は CalculateDamageToObject()）が算出する。
    /// 基本攻撃力・デブ補正・プロテイン補正・性格補正をここに持たせると
    /// 攻撃力の設定場所が二重になるため、このクラスは倍率だけを扱う。
    /// </summary>
    public class AttackHitResolver : MonoBehaviour
    {
        [Header("Hit Detectors")]
        [Tooltip("当たり判定点のリスト（両腕など。Inspectorから設定）")]
        [SerializeField] private HitDetector[] _detectors;

        [Header("プレイヤーへの反応")]
        [Tooltip("プレイヤーが吹き飛ぶ初速（m/s）。威力倍率（小突き等）に比例して弱まる")]
        [SerializeField] private float _knockbackForce = 5f;

        [Tooltip("プレイヤーが動けなくなる時間（秒）。威力倍率（小突き等）に比例して短くなる。0ならスタンしない")]
        [SerializeField] private float _stunDuration = 1.5f;

        [Header("物への反応（拳と物の衝突として計算する）")]
        [Tooltip("拳の速さ（m/s）。威力倍率（小突き等）に比例して弱まる。大きいほどどの物も強く飛ぶ")]
        [SerializeField, Min(0f)] private float _punchSpeed = 6f;

        [Tooltip("拳の重さ（kg）。殴られた物へ伝わる勢いの大きさを決める。" +
                 "物がこれより十分軽ければ拳の速さ近くで飛び、重いほど動かなくなる")]
        [SerializeField, Min(0.01f)] private float _punchMass = 5f;

        [Tooltip("飛ぶ向きの上向き成分（殴った向き1に対する割合）。0なら床と平行に押し出す")]
        [SerializeField, Min(0f)] private float _itemLiftRatio = 0.3f;

        private readonly Dictionary<HitDetectorId, HitDetector> _byId = new();

        private BaseCaringTargetBehaviour _behaviour;

        /// <summary>
        /// 現在の攻撃の威力倍率。BeginAttack で設定し、EndAttack で等倍へ戻る。
        /// </summary>
        public float AttackPowerMultiplier { get; private set; } = 1f;

        /// <summary>今の攻撃の種類。BeginAttack で設定する（当たったときの音・エフェクトの選び分けに使う）。</summary>
        public AttackKind CurrentAttack { get; private set; } = AttackKind.Punch;

        /// <summary>
        /// 攻撃中か（BeginAttack から EndAttack まで）。攻撃中でなければ当たり判定は有効にならない。
        ///
        /// 判定の有効化はアニメーションイベントで行うため、有効化と無効化の間で行動が切り替わる
        /// （ジャンプスケア・居眠り・ゲームオーバー等）と無効化のイベントが来ず、判定が出しっぱなしになる。
        /// さらに切り替わり直後のブレンド中にも古いクリップの有効化イベントが届く。
        /// 行動が切り替わるたびに EndAttack で閉じ、閉じている間の有効化を無視することで両方を防ぐ。
        /// </summary>
        public bool IsAttacking { get; private set; }

        /// <summary>プレイヤーに攻撃が当たった瞬間（1回の振りにつき1回）。音など、当たったことへの反応用</summary>
        public event Action<HitInfo> PlayerHit;

        /// <summary>
        /// 一度でも当たり判定が有効化されたか。
        /// 攻撃アニメーションにイベント（EnableDetector）を仕込み忘れると、
        /// 攻撃しても永久に何も当たらない。その切り分けのためにデバッグ表示へ出す。
        /// </summary>
        public bool HasEverActivated { get; private set; }

        /// <summary>この一振りですでに効果を与えた相手。二重適用を防ぐ</summary>
        private readonly HashSet<Object> _hitThisSwing = new HashSet<Object>();

        /// <summary>
        /// Rehit On Reenter の判定で、相手ごとに最後に触れていた物理更新の時刻（Time.fixedTime）。
        /// 直前の物理更新でも触れていれば「触れ続けている」とみなし、効果を与えない
        /// </summary>
        private readonly Dictionary<Object, float> _lastTouchTime = new Dictionary<Object, float>();

        private void Awake()
        {
            _behaviour = GetComponent<BaseCaringTargetBehaviour>();
            Assert.IsNotNull(_behaviour, $"[{name}] BaseCaringTargetBehaviour と同じオブジェクトに付けないとダメージを算出できない。");

            foreach (var d in _detectors)
                if (d != null) d.OnHit += HandleHit;

            // Id の付け忘れで例外を出すと Awake の残りが止まるため、その判定だけを使えなくする
            foreach (var detector in _detectors)
            {
                if (detector == null) continue;
                if (detector.Id == null)
                {
                    Debug.LogError($"[{name}] {detector.name} の HitDetector に Id が未設定のため、HitSet から有効化できない。", detector);
                    continue;
                }
                _byId[detector.Id] = detector;
            }
        }

        private void OnDestroy()
        {
            foreach (var d in _detectors)
                if (d != null) d.OnHit -= HandleHit;
        }

        /// <summary>
        /// 攻撃を始める。攻撃の行動に入るとき（攻撃モーションを再生する直前）に呼ぶ。
        /// これ以降、アニメーションイベントやステートからの当たり判定の有効化を受け付ける。
        /// </summary>
        /// <param name="kind">攻撃の種類（当たったときの音・エフェクトの選び分けに使う）</param>
        /// <param name="powerMultiplier">威力倍率。小突きのような弱い攻撃は1未満</param>
        public void BeginAttack(AttackKind kind, float powerMultiplier = 1f)
        {
            IsAttacking = true;
            CurrentAttack = kind;
            AttackPowerMultiplier = powerMultiplier;
        }

        /// <summary>
        /// 攻撃の途中で種類と威力だけを切り替える（喜びの舞の区間の切り替え用）。
        /// 有効な判定と、すでに当てた相手の記録はそのまま残す。
        /// </summary>
        public void ChangeAttack(AttackKind kind, float powerMultiplier)
        {
            CurrentAttack = kind;
            AttackPowerMultiplier = powerMultiplier;
        }

        /// <summary>
        /// 攻撃を終える。すべての判定を無効にし、威力を等倍へ戻す。
        /// 世話対象の行動が切り替わるたびに自動で呼ばれるため、各行動から呼ぶ必要はない。
        /// </summary>
        public void EndAttack()
        {
            IsAttacking = false;
            DisableAllDetectors();
            AttackPowerMultiplier = 1f;
        }

        /// <summary>
        /// 新しい一振りを始める。
        /// 同じ相手が複数のコライダーを持っていたり、両腕の判定が同時に触れたりしても、
        /// 1回の振りで効果が二重に入らないようにするため、当てた相手をここでリセットする。
        /// </summary>
        private void BeginSwing()
        {
            HasEverActivated = true;
            _hitThisSwing.Clear();
            _lastTouchTime.Clear();
        }

        /// <summary>この相手に今回効果を与えてよければ true を返し、当てた記録を残す</summary>
        private bool TryRegisterHit(Object target, HitInfo info)
        {
            if (target == null) return false;
            if (!info.RehitOnReenter) return _hitThisSwing.Add(target);

            // 直前の物理更新でも触れていた＝触れ続けている。一度離れてから戻ったときだけ当てる。
            // 同じ物理更新で同じ相手の別のコライダーが報告された場合も、ここで二重適用を防ぐ
            bool isContinuing = _lastTouchTime.TryGetValue(target, out float lastTime)
                                && Time.fixedTime - lastTime <= Time.fixedDeltaTime * 1.5f;
            _lastTouchTime[target] = Time.fixedTime;
            return !isContinuing;
        }

        /// <summary>
        /// 攻撃中でないときの有効化を弾く。行動が切り替わった直後のブレンド中に、
        /// 前の攻撃クリップの有効化イベントが届いて判定が出しっぱなしになるのを防ぐ
        /// </summary>
        private bool CanActivate()
        {
            if (IsAttacking) return true;

            Debug.Log($"[{name}] 攻撃中ではないため、当たり判定の有効化を無視した（前の行動のアニメーションイベントの残り）。", this);
            return false;
        }

        // AnimationEvent から呼ぶ（引数は Object で受け取る）
        public void BeginHitWindow(Object set)
        {
            if (!CanActivate()) return;

            BeginSwing();
            ForEach(set, d => d.Activate());
        }

        // AnimationEvent から呼ぶ（引数は Object で受け取る）
        public void EndHitWindow(Object set) => ForEach(set, d => d.Deactivate());
        
        public void DisableAllDetectors() { foreach (var d in _detectors) if (d != null) d.Deactivate(); }

        /// <summary>
        /// 当たったものに応じて効果を振り分ける。
        ///
        /// 遊び道具・破壊可能オブジェクトへの反応も必ずここを通す。
        /// 「遊ぶ行動に入った瞬間」に効果を出すと、当たっていないのにボールが飛び、
        /// 離れた物が壊れるため、実際に腕が触れたときだけ反応させる。
        /// </summary>
        private void HandleHit(HitInfo info)
        {
            // 無効化しても HitDetector の購読は残るため、ここで止める。
            // ゲームオーバーの追跡中や、ジャンプスケアの見た目だけの複製では、当たっても何も起こさない
            if (!isActiveAndEnabled) return;

            // 早期 return で打ち切らない。
            // サンドバッグのように「遊び道具であり、かつ壊れる物」は両方の反応を持つため、
            // 最初に一致した役割だけで済ませると耐久値が減らないまま遊び効果だけが起きる。
            bool reacted = false;
            reacted |= TryHitPlayer(info);
            reacted |= TryHitToy(info);
            reacted |= TryHitCaringTool(info);
            reacted |= TryHitBreakable(info);
            reacted |= TryKnockBackItem(info);

            // 触れ続けている間ずっと報告される判定（Rehit On Reenter）では、触れ始めのときだけ知らせる
            if (reacted || !info.IsFirstTouch) return;

            Debug.Log($"[HitDetector] {info.DetectorName} が {info.HitCollider.name} に当たったが、" +
                      "反応する要素（IBreakable・遊び道具・世話道具・プレイヤー・動く物）が無いため何も起きない。",
                      info.HitCollider);
        }

        private void ForEach(Object set, Action<HitDetector> action)
        {
            if (set is not HitSet hitSet) 
            {
                Debug.LogError("AnimationEventでセットしたScriptableObjectが、HitSetではない。"); return;
            }

            foreach (var id in hitSet.Detectors)
            {
                if (_byId.TryGetValue(id, out var detector)) action(detector);
                else Debug.LogError($"{name} に {id.name} の判定がない", this);
            }
        }

        private bool TryHitPlayer(HitInfo info)
        {
            var playerStats = info.HitCollider.GetComponentInParent<PlayerStats>();
            if (playerStats == null) return false;
            if (!TryRegisterHit(playerStats, info)) return true;

            float damage = _behaviour.CalculateDamageToPlayer(AttackPowerMultiplier);
            playerStats.TakeDamage(damage, info.KnockbackDirection);
            PlayerHit?.Invoke(info);

            // 脱力させてから吹き飛ばす。逆だと立った状態の移動処理に吹き飛ばしを上書きされる。
            // 致命傷（体力0）でもいつも通り吹き飛ばす。ただし起き上がらず、一人称のまま転がる視点を見せる
            var stun = info.HitCollider.GetComponentInParent<PlayerStunReceiver>();
            if (playerStats.CurrentHealth > 0f) stun?.Stun(_stunDuration * AttackPowerMultiplier);
            else stun?.KnockDown();

            var knockback = info.HitCollider.GetComponentInParent<KnockbackReceiver>();
            knockback?.ApplyKnockback(info.KnockbackDirection, _knockbackForce * AttackPowerMultiplier);

            Debug.Log($"[HitDetector] {info.DetectorName} がプレイヤーにヒット。ダメージ: {damage}");
            return true;
        }

        private bool TryHitToy(HitInfo info)
        {
            var toy = info.HitCollider.GetComponentInParent<BaseToyBehaviour>();
            if (toy == null || toy.IsBroken) return false;
            if (!TryRegisterHit(toy, info)) return true;

            toy.OnTargetPlay(_behaviour);
            Debug.Log($"[HitDetector] {info.DetectorName} が遊び道具 {toy.name} にヒット。", toy);
            return true;
        }

        private bool TryHitCaringTool(HitInfo info)
        {
            var tool = info.HitCollider.GetComponentInParent<BaseCaringToolBehaviour>();
            // 壊れた道具の破片を殴っても、道具を殴った効果（楽が上がる等）は出さない
            if (tool == null || tool.IsBroken) return false;
            if (!TryRegisterHit(tool, info)) return true;

            tool.OnHitByMonster(_behaviour);
            Debug.Log($"[HitDetector] {info.DetectorName} が世話道具 {tool.name} にヒット。", tool);
            return true;
        }

        private bool TryHitBreakable(HitInfo info)
        {
            var breakable = info.HitCollider.GetComponentInParent<IBreakable>();
            if (breakable == null) return false;
            if (!TryRegisterHit(breakable as Object, info)) return true;

            float damage = _behaviour.CalculateDamageToObject(AttackPowerMultiplier);
            breakable.TakeDamage(damage);

            Debug.Log($"[HitDetector] {info.DetectorName} が {info.HitCollider.name} を殴った。", info.HitCollider);
            return true;
        }

        /// <summary>
        /// 殴られた物を吹き飛ばす。拳（重さ _punchMass・速さ _punchSpeed）が物にぶつかったときの
        /// 運動量のやり取りとして初速を決める：初速 = 拳の速さ × 拳の重さ × (1 + 跳ね返り) ÷ (拳の重さ + 物の重さ)。
        /// 当たり判定は重なりの検出だけで物理的にはぶつからないため、ここで勢いを与えないと物は動かない。
        ///
        /// 跳ね返りは物の材質（ItemPhysicsSetup が付けた物理素材）を使う。ボールは強く、布や柔らかい物は弱く飛ぶ。
        /// 動かない物（Static・手に持っている物）とプレイヤー（TryHitPlayer が扱う）は対象外。
        /// </summary>
        private bool TryKnockBackItem(HitInfo info)
        {
            var body = info.HitCollider.attachedRigidbody;
            if (body == null || body.isKinematic) return false;
            if (body.GetComponentInParent<PlayerStats>() != null) return false;
            if (!TryRegisterHit(body, info)) return true;

            float bounciness = info.HitCollider.sharedMaterial != null ? info.HitCollider.sharedMaterial.bounciness : 0f;
            float punchSpeed = _punchSpeed * AttackPowerMultiplier;
            float launchSpeed = punchSpeed * _punchMass * (1f + bounciness) / (_punchMass + body.mass);

            Vector3 horizontal = info.KnockbackDirection;
            horizontal.y = 0f;
            if (horizontal.sqrMagnitude < 0.0001f) horizontal = transform.forward;
            Vector3 direction = (horizontal.normalized + Vector3.up * _itemLiftRatio).normalized;

            // 当たった位置に与えて、端を殴られた物が回るようにする。速さの上限は ItemPhysicsSetup の Max Speed が抑える
            body.AddForceAtPosition(direction * (launchSpeed * body.mass), info.HitPoint, ForceMode.Impulse);

            Debug.Log($"[HitDetector] {info.DetectorName} が {body.name}（{body.mass:0.##}kg）を初速 {launchSpeed:0.0}m/s で吹き飛ばした。", body);
            return true;
        }
    }
}
