using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 食事ステート。最寄りの、餌が入っている FoodContainer まで移動し、
    /// 到着後に食事アニメーションを再生して満腹度を回復させる。
    /// 食べ終わったら FoodContainer.ConsumeFood() を呼び容器を空にする。
    /// </summary>
    public class StillHumanEatingState : CaringTargetState
    {
        private const float ARRIVAL_DISTANCE = 1.5f; // 食事を開始する距離
        private const float MOVE_TIMEOUT = 10f; // 容器にたどり着けない場合のタイムアウト
        private const float LOOK_REFRESH_DURATION = 0.5f; // 移動中・食事中、毎フレーム延長する注視時間

        private readonly StillHumanBehaviour _behaviour;
        private CancellationTokenSource _cts;
        private FoodContainer _targetContainer;

        public StillHumanEatingState(CaringTargetStateMachine sm, StillHumanBehaviour behaviour) : base(sm)
        {
            _behaviour = behaviour;
        }

        public override void Enter()
        {
            _targetContainer = FoodContainer.FindNearestWithFood(_behaviour.transform.position);
            if (_targetContainer == null)
            {
                // 移動中に餌が食べられてしまった等で対象が無くなっていたら待機に戻る
                StateMachine.ChangeState(_behaviour.DefaultState);
                return;
            }

            _behaviour.MoveTo(_targetContainer.transform.position);

            _cts = CreateStateCancellation();
            MoveAndEatAsync(_cts.Token).Forget();
        }

        public override void Exit()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            // 食事アニメーションの途中で中断された場合、AnimationEvent の Disable が
            // 呼ばれないまま抜けることがある。頭が伸びたまま固まらないよう、ここで必ず解除する。
            _behaviour.NeckStretchRig?.Disable();
        }

        private async UniTaskVoid MoveAndEatAsync(CancellationToken ct)
        {
            float elapsed = 0f;
            while (!ct.IsCancellationRequested)
            {
                if (_targetContainer == null || _targetContainer.CurrentFood == null)
                {
                    // 到着前に容器が空になった（他要因で消費された等）
                    StateMachine.ChangeState(_behaviour.DefaultState);
                    return;
                }

                if (_behaviour.HasReached(_targetContainer.transform.position, ARRIVAL_DISTANCE)) break;

                // 食べに向かっている間も容器を見つめ続ける。見ないまま歩くと、
                // 行動（食事に向かう）と視線が食い違って見える。
                _behaviour.LookAt(_targetContainer.transform, LOOK_REFRESH_DURATION, lockTarget: true);

                elapsed += Time.deltaTime;
                if (elapsed > MOVE_TIMEOUT)
                {
                    StateMachine.ChangeState(_behaviour.DefaultState);
                    return;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            if (ct.IsCancellationRequested) return;

            _behaviour.StopMovement();

            // 頭を伸ばす先は、AnimationEvent（NeckStretchRig.Enable）が呼ばれるより前に指定しておく。
            _behaviour.NeckStretchRig?.SetStretchTarget(_targetContainer.FillPoint);

            _behaviour.Visuals.SetTrigger(StillHumanAnimHashes.Action_Eat);

            // 食事アニメーションを再生し終えるまで、容器を見つめ続ける
            Transform container = _targetContainer.transform;
            await _behaviour.Visuals.WaitBaseLayerStateAsync(CommonAnimHashes.State_Eat, "Eat", ct,
                _ => _behaviour.LookAt(container, LOOK_REFRESH_DURATION, lockTarget: true));
            if (ct.IsCancellationRequested) return;

            var food = _targetContainer.CurrentFood;
            if (food != null)
            {
                // 長押しで盛り付けた量（充填率）に応じて満腹度回復量が変わる（ヘルシーフード等はここで上限を調整する）
                float fillRatio = _targetContainer.FillRatio;
                float fullnessGain = food.GetFullnessGain(_behaviour, fillRatio);
                _behaviour.Parameters.AddParameter(ParameterType.Fullness, fullnessGain, ParameterChangeCause.Food);

                // 仕様「喜：撫でる、餌付けによる上昇」。どの餌でも、盛った量に応じて上がる
                var species = _behaviour.Parameters.SpeciesData;
                if (species != null)
                    _behaviour.Parameters.AddParameter(ParameterType.Joy, species.MealJoyGain * fillRatio, ParameterChangeCause.Food);

                foreach (var effect in food.ParameterEffects)
                {
                    _behaviour.Parameters.AddParameter(effect.targetParameter, effect.amount, ParameterChangeCause.Food);
                }

                foreach (var statusEffect in food.StatusEffects)
                {
                    if (statusEffect.add)
                        _behaviour.StatusController.AddStatus(statusEffect.targetStatus);
                    else
                        _behaviour.StatusController.RemoveStatus(statusEffect.targetStatus);
                }

                // プロテインの攻撃力上昇・ジャンクフードのゴミ発生等、餌固有の追加効果
                food.OnEaten(_behaviour);

                TrySpawnFoodMess(food);

                _targetContainer.ConsumeFood();
            }

            StateMachine.ChangeState(_behaviour.DefaultState);
        }

        /// <summary>
        /// 食べこぼしの汚れを確率で発生させる。確率は餌ごとに設定できる
        /// （ジャンクフードは1.0＝必ず散らかす）。
        /// こぼすのは世話対象自身なので、発生も世話対象の口から行わせる。
        /// </summary>
        private void TrySpawnFoodMess(FoodData food)
        {
            if (UnityEngine.Random.value >= food.MessChance) return;

            _behaviour.MessEmitter?.SpillFood();
        }
    }
}
