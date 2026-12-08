using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 焦り度の各指標の判定（何を数え、何を除くか）の検証。
    /// EditMode では Time.time が進まないため、時間経過は Tick の deltaTime で与え、
    /// 時刻で数える指標は「同じ時刻に何回起きたか」で検証する。
    /// </summary>
    public class PanicSignalTests
    {
        private const float WalkSpeed = 5f;
        private const float Step = 0.1f;

        // 交戦中であることを示すためだけの敵（攻撃中かどうかは観測値の IsEnemyAttacking で与える）
        private GameObject _enemyGo;
        private EnemyBaseController _enemy;

        [SetUp]
        public void SetUp()
        {
            _enemyGo = new GameObject("Enemy");
            _enemy = _enemyGo.AddComponent<EnemyBaseController>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_enemyGo);
        }

        /// <summary>敵が +Z 方向 5m にいる交戦中の観測値。</summary>
        private PanicContext CombatContext()
        {
            return new PanicContext
            {
                EngagedEnemy = _enemy,
                ToEnemyDirectionXZ = Vector3.forward,
                EnemyDistance = 5f,
                WalkSpeed = WalkSpeed,
                CanMove = true,
                MoveInput = Vector2.down,
                CameraForwardXZ = Vector3.forward,
            };
        }

        private static void TickFor(PanicSignal signal, PanicContext context, float seconds)
        {
            for (float t = 0f; t < seconds - 0.0001f; t += Step)
            {
                signal.Tick(context, Step);
            }
        }

        // --- 逃避 ---

        [Test]
        public void 逃避_背を向けて離れると満点まで溜まる()
        {
            var flight = new FlightSignal();
            PanicContext context = CombatContext();
            context.HorizontalVelocity = Vector3.back * WalkSpeed;
            context.CameraForwardXZ = Vector3.back;

            TickFor(flight, context, 3f);

            Assert.That(flight.Score, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void 逃避_敵を向いたまま後ろへ下がると半分の速さで溜まる()
        {
            var flight = new FlightSignal();
            PanicContext context = CombatContext();
            context.HorizontalVelocity = Vector3.back * WalkSpeed;

            TickFor(flight, context, 3f);

            Assert.That(flight.Score, Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void 逃避_弓を構えて下がる引き撃ちは数えない()
        {
            var flight = new FlightSignal();
            PanicContext context = CombatContext();
            context.HorizontalVelocity = Vector3.back * WalkSpeed;
            context.CameraForwardXZ = Vector3.back;
            context.IsAiming = true;

            TickFor(flight, context, 3f);

            Assert.That(flight.Score, Is.EqualTo(0f));
        }

        [Test]
        public void 逃避_横へ回り込むだけの移動は数えない()
        {
            var flight = new FlightSignal();
            PanicContext context = CombatContext();
            context.HorizontalVelocity = Vector3.right * WalkSpeed;
            context.CameraForwardXZ = Vector3.right;

            TickFor(flight, context, 3f);

            Assert.That(flight.Score, Is.EqualTo(0f));
        }

        [Test]
        public void 逃避_止まっても0に戻さずゆっくり減る()
        {
            var flight = new FlightSignal();
            PanicContext context = CombatContext();
            context.HorizontalVelocity = Vector3.back * WalkSpeed;
            context.CameraForwardXZ = Vector3.back;
            TickFor(flight, context, 3f);

            context.HorizontalVelocity = Vector3.zero;
            TickFor(flight, context, 1f);

            // 満点(3秒)から1秒分だけ減る
            Assert.That(flight.Timer, Is.EqualTo(2f).Within(0.01f));
        }

        [Test]
        public void 逃避_敵の攻撃中と攻撃の直後に離れるのは数えない()
        {
            var flight = new FlightSignal();
            PanicContext context = CombatContext();
            context.HorizontalVelocity = Vector3.back * WalkSpeed;
            context.CameraForwardXZ = Vector3.back;

            context.IsEnemyAttacking = true;
            TickFor(flight, context, 3f);
            Assert.That(flight.Score, Is.EqualTo(0f));

            // 攻撃が終わってすぐ（猶予 1.5 秒の間）は数えない
            context.IsEnemyAttacking = false;
            TickFor(flight, context, 1f);
            Assert.That(flight.Score, Is.EqualTo(0f));

            // 猶予が過ぎてからは数える
            TickFor(flight, context, 2f);
            Assert.That(flight.Score, Is.GreaterThan(0f));
        }

        // --- スパム ---

        [Test]
        public void スパム_何も防がない押し直しを数え4回押すと満点()
        {
            var spam = new GuardSpamSignal();
            PanicContext context = CombatContext();
            context.IsEnemyAttacking = true;

            // 押し直すたびに、前の押下が何も防いでいなければ無駄な押下になる（最後の押下はまだ分からない）
            for (int i = 0; i < 4; i++)
            {
                spam.RecordPress(blockedAttackCount: 0);
            }
            spam.Tick(context, Step);

            Assert.That(spam.WastedCount, Is.EqualTo(3));
            Assert.That(spam.Score, Is.EqualTo(1f));
        }

        [Test]
        public void スパム_1回だけの押下と攻撃を防いだ押下は数えない()
        {
            var spam = new GuardSpamSignal();
            PanicContext context = CombatContext();

            spam.RecordPress(blockedAttackCount: 0);
            spam.Tick(context, Step);
            Assert.That(spam.Score, Is.EqualTo(0f));

            // 前の押下の後に攻撃を1つ防いでいるので、前の押下は無駄ではない
            spam.RecordPress(blockedAttackCount: 1);
            Assert.That(spam.WastedCount, Is.EqualTo(0));

            // 今度は何も防がないまま押し直した
            spam.RecordPress(blockedAttackCount: 1);
            Assert.That(spam.WastedCount, Is.EqualTo(1));
            Assert.That(spam.Score, Is.EqualTo(1f / 3f).Within(0.001f));
        }

        // --- ジッター ---

        /// <summary>構えた交戦中の観測値で、角度の並びを1コマずつ与える。</summary>
        private static void FeedAim(AimJitterSignal jitter, PanicContext context, float[] yaws)
        {
            context.IsAiming = true;
            foreach (float yaw in yaws)
            {
                context.CameraYaw = yaw;
                jitter.Tick(context, Step);
            }
        }

        [Test]
        public void ジッター_狙いが定まらずふらつくと揺れが溜まる()
        {
            var jitter = new AimJitterSignal();

            // 左右に4度ずつふらつく（1秒あたり10コマ）
            FeedAim(
                jitter,
                CombatContext(),
                new[] { 0f, 4f, 0f, 4f, 0f, 4f, 0f, 4f, 0f, 4f, 0f, 4f, 0f, 4f }
            );

            Assert.That(jitter.WobbleDegrees, Is.GreaterThan(1.5f));
            Assert.That(jitter.Score, Is.GreaterThan(0.5f));
        }

        [Test]
        public void ジッター_一定の速さで滑らかに追う操作は揺れにならない()
        {
            var jitter = new AimJitterSignal();
            var yaws = new float[21];
            for (int i = 0; i < yaws.Length; i++)
            {
                yaws[i] = i * 10f;
            }

            FeedAim(jitter, CombatContext(), yaws);

            Assert.That(jitter.WobbleDegrees, Is.LessThan(0.01f));
            Assert.That(jitter.Score, Is.EqualTo(0f));
        }

        [Test]
        public void ジッター_0度と360度をまたいでも揺れにならない()
        {
            var jitter = new AimJitterSignal();

            FeedAim(
                jitter,
                CombatContext(),
                new[] { 354f, 356f, 358f, 0f, 2f, 4f, 6f, 8f, 10f, 12f }
            );

            Assert.That(jitter.WobbleDegrees, Is.LessThan(0.01f));
        }

        [Test]
        public void ジッター_構えを解くと揺れの記録を捨てる()
        {
            var jitter = new AimJitterSignal();
            PanicContext context = CombatContext();
            FeedAim(jitter, context, new[] { 0f, 4f, 0f, 4f, 0f, 4f, 0f, 4f, 0f, 4f });
            Assert.That(jitter.Score, Is.GreaterThan(0f));

            context.IsAiming = false;
            jitter.Tick(context, Step);

            Assert.That(jitter.WobbleDegrees, Is.EqualTo(0f));
            Assert.That(jitter.Score, Is.EqualTo(0f));
        }

        // --- 空間喪失 ---

        /// <summary>左の壁へ向かって押しているのに動けない（敵は +Z 方向 5m）観測値。</summary>
        private PanicContext PushingIntoLeftWallContext()
        {
            PanicContext context = CombatContext();
            context.DesiredSpeed = WalkSpeed;
            context.DesiredMoveDirection = Vector3.left;
            context.HorizontalVelocity = Vector3.zero;
            return context;
        }

        [Test]
        public void 空間喪失_敵の近くで入力しているのに動けないと溜まる()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();

            TickFor(trap, context, 3f);

            Assert.That(trap.Score, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void 空間喪失_壁に沿って横へ滑っているだけでも狙った方向へ進めていなければ溜まる()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();
            // 左へ押しているが、壁に沿って後ろへ滑っている（速さはあるが狙った方向へは進んでいない）
            context.HorizontalVelocity = Vector3.back * 4f;

            TickFor(trap, context, 3f);

            Assert.That(trap.Score, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void 空間喪失_斬られて怯んでいる間は溜まった時間を保つ()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();
            TickFor(trap, context, 2f);

            // 怯み・掴みで移動が封じられた（以前はここで2倍の速さで減っていた）
            context.CanMove = false;
            context.DesiredSpeed = 0f;
            context.DesiredMoveDirection = Vector3.zero;
            TickFor(trap, context, 2f);

            Assert.That(trap.Timer, Is.EqualTo(2f).Within(0.01f));
        }

        [Test]
        public void 空間喪失_敵の体へ向かって押しているだけなら数えない()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();
            context.DesiredMoveDirection = Vector3.forward; // 敵の方向
            context.IsTouchingEnemy = true;

            TickFor(trap, context, 3f);

            Assert.That(trap.Score, Is.EqualTo(0f));
        }

        [Test]
        public void 空間喪失_敵に押されて壁際に挟まれているなら溜まる()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();
            context.DesiredMoveDirection = Vector3.back; // 敵から離れようとしている
            context.IsTouchingEnemy = true;

            TickFor(trap, context, 3f);

            Assert.That(trap.Score, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void 空間喪失_敵が遠ければ数えない()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();
            context.EnemyDistance = 20f;

            TickFor(trap, context, 3f);

            Assert.That(trap.Score, Is.EqualTo(0f));
        }

        [Test]
        public void 空間喪失_敵が遠くても攻撃中なら数える()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();
            context.EnemyDistance = 30f;
            context.IsEnemyAttacking = true;

            TickFor(trap, context, 3f);

            Assert.That(trap.Score, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void 空間喪失_スティックを少し倒してゆっくり歩いているだけなら数えない()
        {
            var trap = new TrapSignal();
            PanicContext context = PushingIntoLeftWallContext();
            // 期待速度 1m/s に対して、入力した方向へ 0.9m/s で進めている
            context.DesiredSpeed = 1f;
            context.HorizontalVelocity = Vector3.left * 0.9f;

            TickFor(trap, context, 3f);

            Assert.That(trap.Score, Is.EqualTo(0f));
        }

        // --- 武器空回し ---

        [Test]
        public void 武器空回し_狙った武器へ最短で切り替えたら数えない()
        {
            var thrash = new WeaponThrashSignal();

            // 4本の輪で次へ2回 = 反対側の武器へ最短の2回
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            TickFor(thrash, CombatContext(), 3f);

            Assert.That(thrash.RawValue, Is.EqualTo(0f));
            Assert.That(thrash.Score, Is.EqualTo(0f));
        }

        [Test]
        public void 武器空回し_遠回りして選んだ分だけ余分に数える()
        {
            var thrash = new WeaponThrashSignal();

            // 4本の輪で次へ3回 = 前へ1回で済む武器なので、余分は2回
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            TickFor(thrash, CombatContext(), 3f);

            Assert.That(thrash.RawValue, Is.EqualTo(2f));
            Assert.That(thrash.Score, Is.EqualTo(2f / 3f).Within(0.001f));
        }

        [Test]
        public void 武器空回し_行き過ぎて戻した分を余分に数える()
        {
            var thrash = new WeaponThrashSignal();

            // 次へ2回送ってから1回戻す = 次へ1回で済む武器なので、余分は2回
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(-1, 4);
            TickFor(thrash, CombatContext(), 3f);

            Assert.That(thrash.RawValue, Is.EqualTo(2f));
        }

        [Test]
        public void 武器空回し_選び終えるまでは数えない()
        {
            var thrash = new WeaponThrashSignal();

            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            TickFor(thrash, CombatContext(), 1f);

            Assert.That(thrash.Score, Is.EqualTo(0f));
        }

        [Test]
        public void 武器空回し_時間幅を過ぎた余分な切替は数えない()
        {
            var thrash = new WeaponThrashSignal();
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            thrash.RecordSwitch(+1, 4);
            TickFor(thrash, CombatContext(), 3f);
            Assert.That(thrash.Score, Is.GreaterThan(0f));

            TickFor(thrash, CombatContext(), 11f);

            Assert.That(thrash.Score, Is.EqualTo(0f));
        }

        [TestCase(0, 4, 0)]
        [TestCase(1, 4, 1)]
        [TestCase(2, 4, 2)]
        [TestCase(3, 4, 1)]
        [TestCase(-1, 4, 1)]
        [TestCase(4, 4, 0)]
        [TestCase(2, 3, 1)]
        [TestCase(5, 1, 0)]
        public void 武器空回し_輪の上の最短の切替回数(int netSteps, int owned, int expected)
        {
            Assert.That(WeaponThrashSignal.MinimumSwitches(netSteps, owned), Is.EqualTo(expected));
        }

        // --- 回復連打 ---

        [Test]
        public void 回復連打_減ったHPを戻す押下は何回でも数えない()
        {
            var healMash = new HealMashSignal();

            for (int i = 0; i < 4; i++)
            {
                healMash.RecordPress(wasHpFull: false);
            }

            Assert.That(healMash.Score, Is.EqualTo(0f));
        }

        [Test]
        public void 回復連打_満タンの時の押下は1回で3分の1_3回で満点()
        {
            var healMash = new HealMashSignal();

            healMash.RecordPress(wasHpFull: false);
            healMash.RecordPress(wasHpFull: true);
            Assert.That(healMash.Score, Is.EqualTo(1f / 3f).Within(0.001f));

            healMash.RecordPress(wasHpFull: true);
            healMash.RecordPress(wasHpFull: true);
            Assert.That(healMash.Score, Is.EqualTo(1f));
        }

        // --- 回避失敗 ---

        [Test]
        public void 回避失敗_失ったHPが1回分までは数えず満点の割合で1になる()
        {
            var hitChain = new HitChainSignal();

            // 1回の被弾（20%）までは数えない
            hitChain.RecordHit(0.2f);
            Assert.That(hitChain.Score, Is.EqualTo(0f));

            // 合計 32.5%: 数えない 20% と満点 45% のちょうど半分
            hitChain.RecordHit(0.125f);
            Assert.That(hitChain.Score, Is.EqualTo(0.5f).Within(0.001f));

            hitChain.RecordHit(0.2f);
            Assert.That(hitChain.Score, Is.EqualTo(1f));
            Assert.That(hitChain.LostRatio, Is.EqualTo(0.525f).Within(0.001f));
        }

        [Test]
        public void 回避失敗_数え始めた時に1回だけ検知を知らせる()
        {
            var hitChain = new HitChainSignal();
            int detected = 0;
            hitChain.Detected += _ => detected++;

            hitChain.RecordHit(0.2f);
            hitChain.RecordHit(0.2f);
            hitChain.RecordHit(0.2f);

            Assert.That(detected, Is.EqualTo(1));
        }

        [Test]
        public void 回避失敗_HPが減っていない被弾は数えない()
        {
            var hitChain = new HitChainSignal();

            hitChain.RecordHit(0f);

            Assert.That(hitChain.LostRatio, Is.EqualTo(0f));
        }
    }
}
