using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用の、突っ込んでくる TBoss の幻影。本物と同じ姿で、煙から現れて全力でプレイヤーへ走り込み、
    /// プレイヤーに触れたら、止まらずにそのまま突き抜けて走りながら透けて消える（その場で消すと、ただ消滅したように見えて不自然なため）。
    /// 攻撃はせず、ダメージも与えない（触れた時の画面の効果は演出の側が出す）。
    /// 殴られても消えない。殴られた当たりは受け止めて（ダメージなし）、当たった位置を <see cref="Hit"/> で伝える
    /// （偽物らしい見た目と音は演出の側が出す）。
    ///
    /// 本物の EnemyStatus を借りず、分身自身が敵として振る舞う（EnemyBaseController を継ぐ）。
    /// 焦り度の指標から見ても「交戦中の敵」になる。ただし走り込みは当たらないので「攻撃中」には含めない
    /// （<see cref="EnemyBaseController.IsAttacking"/> は既定の false のまま）。焦り度の検知は「当たる攻撃が来ている間」を
    /// 除くルールで、どの敵にも同じルールを当てるため。
    /// </summary>
    [RequireComponent(typeof(TBossSmokeFade))]
    public sealed class TBossPhantomController : EnemyBaseController, IPlayerAttackGuard
    {
        private enum Phase
        {
            Hidden,
            Dashing,
            PassingThrough,
            Vanishing,
        }

        private static readonly int VelocityXHash = Animator.StringToHash("VelocityX");
        private static readonly int VelocityZHash = Animator.StringToHash("VelocityZ");
        private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");

        // 走り込みを打ち切る時間（秒）。マップ内の離れた場所から走って来るため長めにする。追いつけなければ消える
        private const float DashTimeout = 10f;

        // プレイヤーに触れたとみなす距離に足す余裕（m）。体が触れ合う中心間の距離（本物の BodyContactDistance）に足す
        private const float ContactMargin = 0.3f;

        // 触れてから、突き抜けて走りながら消えきるまで（秒）
        private const float PassThroughSeconds = 0.45f;

        [Tooltip(
            "鎌の軌跡。攻撃しないので使わないが、本物と同じアニメーションイベントの受け口として持つ"
        )]
        [SerializeField]
        private TrailRenderer _scytheTrail;

        private TutorialBossController _realBoss;
        private TBossSmokeFade _fade;
        private Phase _phase = Phase.Hidden;
        private float _phaseTimer;
        private float _dashSpeed;
        private Vector3 _passDirection;

        /// <summary>プレイヤーに触れて、突き抜けながら消え始めた。触れた時の画面の効果は受け取った側が出す。</summary>
        public event Action<TBossPhantomController> Contacted;

        /// <summary>追いつけずに消え始めた。煙と音は受け取った側が出す。</summary>
        public event Action<TBossPhantomController> GaveUp;

        /// <summary>殴られた（ダメージなしで受け止めた）。引数は当たった位置。偽物らしい見た目と音は受け取った側が出す。</summary>
        public event Action<TBossPhantomController, Vector3> Hit;

        protected override void Awake()
        {
            base.Awake();
            Assert.IsNotNull(_scytheTrail, $"{name}: 鎌の軌跡（_scytheTrail）が未設定です");
            Assert.IsNotNull(Agent, $"{name}: NavMeshAgent がありません");
            _fade = GetComponent<TBossSmokeFade>();
            _scytheTrail.emitting = false;

            // 攻撃しないので、本物から複製した攻撃の当たり判定は使わない
            foreach (EnemyMeleeHitbox hitbox in GetComponentsInChildren<EnemyMeleeHitbox>(true))
            {
                hitbox.DisableHitbox();
                hitbox.enabled = false;
            }
        }

        /// <summary>出した直後に1回呼ぶ。速さ・体の大きさは本物から読む。呼んだ時点では消えていて、<see cref="Appear"/> で現れる。</summary>
        /// <param name="dashSpeedScale">本物の走る速さに掛ける倍率。</param>
        public void Initialize(
            TutorialBossController realBoss,
            IReadOnlyList<FadeMaterialPair> fadeMaterials,
            float dashSpeedScale
        )
        {
            _realBoss = realBoss;
            _dashSpeed = realBoss.Movement.RunSpeed * dashSpeedScale;
            _fade.Initialize(fadeMaterials);
            _fade.HideImmediately();
            Agent.isStopped = true;

            // 体でプレイヤーを押し退けないよう、プレイヤーとは常にすり抜ける（触れたかは距離で見る）
            if (EnemyCollider != null && PlayerCollider != null)
            {
                Physics.IgnoreCollision(EnemyCollider, PlayerCollider, true);
            }
        }

        /// <summary>指定した位置に、透けた状態から現れてプレイヤーへ走り込む。</summary>
        public void Appear(Vector3 position, float fadeInSeconds)
        {
            Agent.Warp(position);
            FacePlayerImmediately();
            _fade.FadeIn(fadeInSeconds);
            SetAlerted(true);
            _phase = Phase.Dashing;
            _phaseTimer = 0f;
            Agent.speed = _dashSpeed;
            Agent.isStopped = false;
        }

        /// <summary>演出の終わりなどで、その場で消す。</summary>
        public void Dismiss(float fadeOutSeconds) => Vanish(fadeOutSeconds);

        /// <summary>まだ現れていない（煙の中で出番を待っている）か。</summary>
        public bool IsWaitingToAppear => _phase == Phase.Hidden;

        /// <inheritdoc/>
        public bool ReceivePlayerAttack(PlayerAttackKind kind, Vector3 hitPoint)
        {
            Hit?.Invoke(this, hitPoint);
            return true;
        }

        protected override void Update()
        {
            if (Player == null)
                return;

            if (_phase == Phase.PassingThrough)
            {
                UpdatePassingThrough();
                return;
            }
            if (_phase != Phase.Dashing)
                return;

            _phaseTimer += Time.deltaTime;
            Agent.SetDestination(Player.transform.position);
            UpdateAnimatorParameters();

            if (HorizontalDistanceToPlayer() <= _realBoss.BodyContactDistance + ContactMargin)
            {
                StartPassingThrough();
                return;
            }

            if (_phaseTimer >= DashTimeout)
            {
                GaveUp?.Invoke(this);
                Vanish(VanishFadeSeconds);
            }
        }

        /// <summary>
        /// 触れた瞬間の向きのまま、止まらずに走り抜けさせ、走りながら透けて消す。
        /// 経路はたどらず、決めた向きへ NavMesh の上を進む（プレイヤーとはもともとすり抜ける）。
        /// </summary>
        private void StartPassingThrough()
        {
            _phase = Phase.PassingThrough;
            SetAlerted(false);
            Vector3 velocity = Agent.velocity;
            velocity.y = 0f;
            _passDirection =
                velocity.sqrMagnitude > 0.01f ? velocity.normalized : transform.forward;
            if (Agent.isOnNavMesh)
                Agent.ResetPath();
            Contacted?.Invoke(this);
            _fade.FadeOut(PassThroughSeconds, () => Destroy(gameObject));
        }

        private void UpdatePassingThrough()
        {
            if (Agent.isOnNavMesh)
                Agent.Move(_passDirection * (_dashSpeed * Time.deltaTime));
            transform.rotation = Quaternion.LookRotation(_passDirection);
            Animator.SetFloat(VelocityXHash, 0f);
            Animator.SetFloat(VelocityZHash, _dashSpeed);
            Animator.SetBool(IsRunningHash, true);
        }

        // 追いつけずに消える・演出の終わりに消える時の速さ（煙の中で透けて消える）
        private const float VanishFadeSeconds = 0.35f;

        private void Vanish(float fadeOutSeconds)
        {
            if (_phase is Phase.Vanishing or Phase.PassingThrough)
                return;

            _phase = Phase.Vanishing;
            SetAlerted(false);
            if (Agent.isOnNavMesh)
            {
                Agent.ResetPath();
                Agent.isStopped = true;
            }
            _fade.FadeOut(fadeOutSeconds, () => Destroy(gameObject));
        }

        private float HorizontalDistanceToPlayer()
        {
            Vector3 offset = Player.transform.position - transform.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        private void FacePlayerImmediately()
        {
            Vector3 toPlayer = Player.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(toPlayer.normalized);
            }
        }

        // 本物と同じく、移動の向きと速さを Animator のブレンドツリーへ渡す
        private void UpdateAnimatorParameters()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(Agent.velocity);
            Animator.SetFloat(VelocityXHash, localVelocity.x);
            Animator.SetFloat(VelocityZHash, localVelocity.z);
            Animator.SetBool(IsRunningHash, true);
        }

        /// <summary>本物と同じアニメーションイベントの受け口（攻撃しないので軌跡は出さない）。</summary>
        public void ShowScytheTrail() { }

        /// <summary>本物と同じアニメーションイベントの受け口。</summary>
        public void HideScytheTrail() => _scytheTrail.emitting = false;
    }
}
