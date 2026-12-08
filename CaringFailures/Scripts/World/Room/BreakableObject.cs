using UnityEngine;
using RipVertices.QuickDestruction;
using System;
using Unity.Profiling;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 壊れるオブジェクト。耐久値が0になった時点で完全破壊する（部分破壊は扱わない）。
    ///
    /// 耐久値はこのクラスでは持たず、アイテムデータ（ToyData / CaringToolData）の Durability を
    /// 唯一の定義元とする。以前はここにも耐久値があり、アイテム側が0（無限耐久）の道具では
    /// どちらが効いているのか分からなくなっていた。
    ///
    /// 【壊れるのは耐久値が0になったときだけ】
    /// Quick Destruction には独自の壊れ方（衝突・落下ダメージ、周りへの衝撃の伝播、
    /// 足場を失ったときの崩落）があり、プロファイル次第でどれかが有効になっている。
    /// プロファイルの設定に頼ると、別のプロファイルを選んだ瞬間に抜けが生まれるため、
    /// 起動時にここで全部を止める（DestructibleBreakLock）。
    ///
    /// DestructibleRoot が付いていれば破片に割り、無ければ破片プレハブを撒く従来動作になる。
    ///
    /// 【実行順を DestructibleRoot より早くしている理由】
    /// Quick Destruction は Awake で1回だけ、プロファイルの Health と Intact Body を読んで
    /// 耐久値と本体の物理（固定か動く物か、凹型か凸型の当たり判定か）を決める。
    /// こちらの設定（壊れ方の封印・本体の扱い）はそれより前にプロファイルへ書き込む必要がある。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class BreakableObject : MonoBehaviour, IBreakable
    {
        [Header("破壊方法")]
        [Tooltip("メッシュを割って壊す場合に指定する。未設定なら下の破片プレハブを撒く")]
        [SerializeField] private DestructibleRoot _destructible;

        [Tooltip("割れた破片が飛び散る勢い")]
        [SerializeField] private float _breakEnergy = 15f;

        [Header("破片プレハブ（DestructibleRoot を使わない場合）")]
        [Tooltip("散らばる破片・ゴミのプレハブ（GarbageBehaviour を付けたもの）。" +
                 "材質に合わせてオブジェクトごとに変える")]
        [SerializeField] private GameObject _debrisPrefab;

        [Tooltip("散らばる破片の数")]
        [SerializeField] private int _debrisCount = 1;

        [Tooltip("破片が散らばる範囲の半径")]
        [SerializeField] private float _scatterRadius = 0.5f;

        [Header("音")]
        [Tooltip("壊れたときの音。物ごとに変えたい場合は、その物の SoundCue を作って入れ替える")]
        [SerializeField] private SoundCue _breakSound;

        private bool _isBroken;

        // 壊れたときの負荷をビルドの Profiler で見分けるための目印。
        // Quick Destruction 側は "QD." で始まる目印を持っているので、こちらの処理は "CF." で区別する。
        private static readonly ProfilerMarker _breakMarker = new ProfilerMarker("CF.Break");
        private static readonly ProfilerMarker _brokenNotifyMarker = new ProfilerMarker("CF.Break.Notify");

        /// <summary>
        /// 壊れた瞬間に一度だけ発火する。買い直しが必要になる道具の所持数を減らす処理
        /// （OwnedItemVisibility）などが購読する。
        /// </summary>
        public event System.Action OnBroken;

        /// <summary>残り耐久値（HP）。アイテムデータの Durability から Awake で取り込む</summary>
        private float _health;

        /// <summary>耐久値を持たない（無限耐久の）オブジェクトか</summary>
        private bool _isIndestructible;

        /// <summary>すでに壊れているか。壊れた道具で遊ばせない等の判定に使う</summary>
        public bool IsBroken => _isBroken;

        /// <summary>残り耐久値。手に持っている物の表示（HeldItemInfoView）が読む</summary>
        public float Health => _health;

        /// <summary>壊れていないときの耐久値（アイテムデータの Durability）</summary>
        public float MaxHealth { get; private set; }

        /// <summary>耐久値を持たない（無限耐久の）物か。耐久値を表示しない判定に使う</summary>
        public bool IsIndestructible => _isIndestructible;

        /// <summary>
        /// メッシュ破壊の参照を自動で解決する。
        ///
        /// DestructibleRoot も回収用コンポーネントも同じオブジェクトに揃っているのが普通なのに、
        /// Inspector で繋ぎ忘れると「HPは減るのに割れない」「割れるのに破片を拾えない」といった
        /// 気付きにくい失敗になる。揃えられる分はここで揃え、何をしたかログに残す。
        /// </summary>
        private void Awake()
        {
            ResolveHealthFromItemData();

            if (_destructible == null) _destructible = GetComponentInChildren<DestructibleRoot>(true);
            if (_destructible == null) return;

            // 足場の崩落（持ち運び中はコライダーが無効になり、拾った瞬間に崩れていた）・衝突ダメージ・
            // 衝撃の伝播などを止め、耐久値0での BreakNow だけが壊す手段になるようにする
            _runtimeProfile = DestructibleBreakLock.Apply(_destructible, name);
            MatchIntactBodyToItemPhysics();

            if (_destructible.GetComponent<DestructibleDebrisCollector>() != null) return;

            _destructible.gameObject.AddComponent<DestructibleDebrisCollector>();

            Debug.Log($"[BreakableObject] {name} に DestructibleDebrisCollector が無かったため追加した" +
                      "（破片をゴミ袋で回収できるようにするために必要）。", this);
        }

        /// <summary>
        /// 壊れた瞬間に用意するとカクつくもの（破片の当たり判定のデータ・破壊エフェクト）を読み込み時に済ませる。
        /// 当たり判定は Quick Destruction が Awake で整えた後でないと設定が食い違うため Start で行う。
        /// </summary>
        private void Start()
        {
            if (_destructible == null) return;

            DestructibleColliderPrebaker.Prebake(_destructible, this);
            if (_destructible.TryGetComponent(out DestructionBreakEffects effects)) effects.Prewarm(1);
        }

        private void OnDestroy()
        {
            if (_runtimeProfile != null) Destroy(_runtimeProfile);
        }

        /// <summary>
        /// Quick Destruction の本体の扱いを ItemPhysicsSetup の区分に合わせる。
        ///
        /// 遊び道具のプロファイルは「壊れる前は固定（Release When Unsupported）」のままで、
        /// Quick Destruction は固定用の凹型の当たり判定を有効にする。一方 ItemPhysicsSetup は同じ本体を
        /// 動く物にするため、凹型＋動く Rigidbody の組み合わせになり、Unity が当たり判定を無効化する
        /// （サンドバッグが床をすり抜けて落ち続けていた）。動く物なら Dynamic にして凸型の当たり判定を使わせる。
        /// </summary>
        private void MatchIntactBodyToItemPhysics()
        {
            if (_runtimeProfile == null) return;

            var physics = GetComponent<ItemPhysicsSetup>();
            if (physics == null) return;

            _runtimeProfile.IntactBody = physics.MovesWithPhysics ? IntactBodyMode.Dynamic : IntactBodyMode.Static;
        }

        /// <summary>この道具専用に複製したプロファイル。共有アセットを書き換えないために持つ</summary>
        private DestructionProfile _runtimeProfile;

        /// <summary>
        /// 耐久値（HP）をアイテムデータから取り込む。
        ///
        /// 耐久度は ToyData / CaringToolData のみが持つ。0は無限耐久を意味する。
        /// 値の意味はあくまで HP で、化け物の攻撃力がそのまま引かれる。
        /// アイテムデータが無いオブジェクトは耐久値を決めようがないため、壊れない物として扱う。
        /// </summary>
        private void ResolveHealthFromItemData()
        {
            int durability = 0;

            var toy = GetComponent<BaseToyBehaviour>();
            if (toy != null) durability = toy.Data.Durability;

            var tool = GetComponent<BaseCaringToolBehaviour>();
            if (tool != null) durability = tool.Data.Durability;

            if (toy == null && tool == null)
            {

                Debug.LogError($"[BreakableObject] {name} に遊び道具・世話道具のどちらも付いておらず、" +
                               "耐久度の取得元が無いため壊れない物として扱う。", this);
            }

            _isIndestructible = durability <= 0;
            _health = durability;
            MaxHealth = durability;
        }

        private void OnEnable()
        {
            if (_destructible != null) _destructible.Broken += HandleBrokenByDestructible;
        }

        private void OnDisable()
        {
            if (_destructible != null) _destructible.Broken -= HandleBrokenByDestructible;
        }

        /// <summary>
        /// こちらの耐久値を経由せずに割れた場合（物理衝突など、Quick Destruction 側の判定）も
        /// 壊れた扱いにする。これを拾わないと、砕けた見た目のまま「まだ壊れていない道具」として
        /// 遊び相手に選ばれ続ける。
        /// </summary>
        private void HandleBrokenByDestructible(BreakContext context)
        {
            if (_isBroken) return;

            MarkBroken();

            Debug.Log($"[BreakableObject] {name} が耐久値以外の要因で破壊された。以降は遊び相手にしない。", this);
        }

        /// <summary>
        /// 壊れた状態にして一度だけ通知する。
        /// 壊れ方が複数ある（耐久値切れ・物理衝突・メッシュ破壊）ため、
        /// 状態の更新と通知はここへ集約する。
        /// </summary>
        private void MarkBroken()
        {
            if (_isBroken) return;

            _isBroken = true;

            // 壊れた音と、購読側（所持数の更新・電源の音を止める等）の処理をまとめて測る
            using (_brokenNotifyMarker.Auto())
            {
                WorldSoundPlayer.Play(_breakSound, transform.position, this);
                OnBroken?.Invoke();
            }
        }

        public void TakeDamage(float amount)
        {
            if (_isBroken || _isIndestructible) return;

            _health -= amount;
            HealthChanged?.Invoke();
            if (_health <= 0)
            {
                Break();
            }
        }

        /// <summary>耐久値が減ったとき。日をまたいで引き継ぐための記録（OwnedItemVisibility）が購読する。</summary>
        public event Action HealthChanged;

        /// <summary>残り耐久値の割合（0～1）。無限耐久の物は 1。</summary>
        public float HealthRatio => MaxHealth > 0f ? Mathf.Clamp01(_health / MaxHealth) : 1f;

        /// <summary>
        /// 残り耐久値を割合で設定する。前日までに減った分を、シーンを読み込んだ直後に戻すために使う。
        /// 壊れた物・無限耐久の物には何もしない。
        /// </summary>
        public void SetHealthRatio(float ratio)
        {
            if (_isBroken || _isIndestructible) return;
            _health = MaxHealth * Mathf.Clamp01(ratio);
        }

        private void Break()
        {
            using (_breakMarker.Auto())
            {
                MarkBroken();

                if (_destructible != null)
                {
                    BreakIntoFragments();
                    return;
                }

                // 部屋のゴミ量は、散らばった破片（GarbageBehaviour）が出現時に自分で足す
                SpawnDebris();

                Debug.Log($"[BreakableObject] {gameObject.name} が破壊され、ゴミが発生した！");
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// メッシュを割って壊す。破片をゴミとして扱うのと部屋の汚れへの反映は
        /// DestructibleDebrisCollector が受け持つため、ここでは汚れを足さない。
        ///
        /// 破片は DestructibleRoot の子として存在し続けるので、この GameObject は破棄しない。
        /// </summary>
        private void BreakIntoFragments()
        {
            // 半径0で、当たった場所によらず全破片を動かす（完全破壊）
            _destructible.BreakNow(new BreakContext(transform.position, Vector3.up, 0f, _breakEnergy));

            Debug.Log($"[BreakableObject] {gameObject.name} が破壊され、破片が散らばった！");
        }

        private void SpawnDebris()
        {
            if (_debrisPrefab == null) return;

            for (int i = 0; i < _debrisCount; i++)
            {

                Vector3 offset = Random.insideUnitSphere * _scatterRadius;
                offset.y = Mathf.Abs(offset.y); // 床の上に落ちるように上方向へ
                Instantiate(_debrisPrefab, transform.position + offset, Random.rotation);
            }
        }

        private void OnValidate()
        {
            _debrisCount = Mathf.Max(0, _debrisCount);
            _scatterRadius = Mathf.Max(0f, _scatterRadius);
            _breakEnergy = Mathf.Max(0f, _breakEnergy);
        }
    }
}
