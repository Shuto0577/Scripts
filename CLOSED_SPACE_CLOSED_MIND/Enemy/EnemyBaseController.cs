using System;
using UnityEngine;
using UnityEngine.AI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 敵キャラクターの行動制御基盤を標準化し、コードの重複を防ぎつつAIの拡張性を確保するための抽象基底クラス。
    /// </summary>
    public class EnemyBaseController : MonoBehaviour
    {
        public NavMeshAgent Agent { get; private set; }
        public GameObject Player { get; private set; }
        public Animator Animator { get; private set; }
        public EnemyStatus Status { get; private set; }

        public Collider EnemyCollider { get; private set; }
        public Collider PlayerCollider { get; private set; }

        protected IEnemyState currentState;

        /// <summary>プレイヤーを見つけて警戒しているか。書き換えは <see cref="SetAlerted"/> から。</summary>
        public bool IsAlerted { get; private set; }

        /// <summary>警戒し始めた(true)・警戒が解けた(false)時に通知する。</summary>
        public event Action<bool> AlertedChanged;

        /// <summary>警戒しているかを切り替える。変わった時だけ <see cref="AlertedChanged"/> を通知する。</summary>
        public void SetAlerted(bool alerted)
        {
            if (IsAlerted == alerted)
                return;
            IsAlerted = alerted;
            AlertedChanged?.Invoke(alerted);
        }

        /// <summary>
        /// 攻撃ステートの最中か。プレイヤー側（焦り度の検知など）が「いま攻撃が来ているか」を知るために使う。
        /// 攻撃ステートを持つ敵が上書きする。
        /// </summary>
        public virtual bool IsAttacking => false;

        protected virtual void Awake()
        {
            // モデルの差し替え等でPrefabの階層構造が変化しても、参照の欠損でスクリプトが破損するのを防ぐためのフォールバック
            Agent = TryGetComponent(out NavMeshAgent agent) ? agent : null;
            if (Agent == null)
            {
                Agent = GetComponentInChildren<NavMeshAgent>();
            }

            Player = GameObject.FindGameObjectWithTag("Player");

            Animator = TryGetComponent(out Animator animator) ? animator : null;
            if (Animator == null)
            {
                Animator = GetComponentInChildren<Animator>();
            }

            Status = TryGetComponent(out EnemyStatus status) ? status : null;
            if (Status == null)
            {
                Status = GetComponentInChildren<EnemyStatus>();
            }

            EnemyCollider = TryGetComponent(out Collider enemyCollider) ? enemyCollider : null;
            if (Player != null)
            {
                PlayerCollider = Player.GetComponent<Collider>();
            }
        }

        protected virtual void OnEnable()
        {
            // Unityのライフサイクルの不定性（非アクティブ状態での生成など）に起因するNullReferenceExceptionを防止するため
            if (Status == null)
            {
                Status = TryGetComponent(out EnemyStatus status) ? status : null;
                if (Status == null)
                {
                    Status = GetComponentInChildren<EnemyStatus>();
                }
            }

            if (Status != null)
            {
                Status.OnFlinchTriggered += ForceFlinch;
                Status.OnAlertTriggered += ForceAlert;
                Status.OnDeathTriggered += ForceDeath;
            }
        }

        protected virtual void OnDisable()
        {
            if (Status != null)
            {
                Status.OnFlinchTriggered -= ForceFlinch;
                Status.OnAlertTriggered -= ForceAlert;
                Status.OnDeathTriggered -= ForceDeath;
            }
        }

        protected virtual void OnDestroy()
        {
            // オブジェクト破棄時やシーン遷移時に、現在のステートのExit処理（イベントの購読解除など）を確実に実行する
            if (currentState != null)
            {
                currentState.Exit();
                currentState = null;
            }
        }

        protected virtual void Start()
        {
            // 初期状態（待機や巡回など）は敵の種別や配置状況に依存するため、具象クラスに委譲する
        }

        protected virtual void Update()
        {
            if (currentState != null)
            {
                currentState.Update();
            }
        }

        protected virtual void LateUpdate()
        {
            if (currentState != null)
            {
                currentState.LateUpdate();
            }
        }

        /// <summary>
        /// 状態が重複して実行されたり、終了処理が漏れてAIの挙動が破綻するのを防ぐため、遷移処理を一元化する。
        /// </summary>
        public void ChangeState(IEnemyState newState)
        {
            DevLog.Log(currentState + " → " + newState);
            if (currentState != null)
            {
                currentState.Exit();
            }

            OnBeforeStateEnter();
            currentState = newState;

            if (currentState != null)
            {
                currentState.Enter();
            }
        }

        /// <summary>
        /// 前のステートの Exit の後、次のステートの Enter の前に呼ばれる。
        /// 前のステートが引いたまま使われなかったアニメーションのトリガーを捨てるなど、ステートをまたいで残してはいけないものを片付ける。
        /// </summary>
        protected virtual void OnBeforeStateEnter() { }

        /// <summary>
        /// 敵のサイズや耐性によって怯みの表現（専用モーションの再生や無視など）が異なるため、派生クラスでの具象化を要求する。
        /// </summary>
        public virtual void ForceFlinch() { }

        /// <summary>
        /// ステルス状態からの強制発覚等、感知手段や警戒への移行プロセスは敵ごとに固有となるため拡張ポイントとして開放する。
        /// </summary>
        public virtual void ForceAlert() { }

        /// <summary>
        /// イベントで出された敵が、見失わずにプレイヤーを追い続けるよう、居場所を教える。定期的に呼ばれる。
        /// 既定では何もしない。
        /// </summary>
        public virtual void KeepTrackingPlayer() { }

        /// <summary>
        /// 死亡時の演出（ラグドール化、爆発、分裂など）のバリエーションを吸収するためのフックメソッド。
        /// </summary>
        public virtual void ForceDeath() { }

        /// <summary>
        /// 近接攻撃をジャストパリィされた時に剣側（SwordController）から呼ばれる。
        /// パリィされた時の崩れ方（大怯み・無視など）は敵ごとに異なるため、派生クラスで具象化する。
        /// </summary>
        public virtual void ForceParried() { }
    }
}
