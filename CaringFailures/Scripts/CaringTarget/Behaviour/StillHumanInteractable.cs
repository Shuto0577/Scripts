using UnityEngine;

namespace CaringFailures
{
    [RequireComponent(typeof(StillHumanBehaviour))]
    [RequireComponent(typeof(StrokeReceiver))]
    public class StillHumanInteractable : MonoBehaviour, IItemTarget, IItemDependentPrompt
    {
        [Header("Interaction Penalties")]
        [Tooltip("居眠り中に起こしてしまった時の不満度上昇量")]
        [SerializeField] private float _wakeupDissatisfactionPenalty = 100f;

        [Tooltip("暴走危機中に素手で撫でた際、反撃される確率。長押し中は毎秒この確率で判定する。洗浄・投薬では反撃しない（清潔度が原因の暴走危機に対処できなくなるため）")]
        [SerializeField] private float _rampageCounterProbability = 0.5f;

        [Header("Animation Settings")]
        [Tooltip("気持ちいい顔アニメーション（BlendTree）が最大になるまでの速度")]
        [SerializeField] private float _feelGoodBlendSpeed = 0.5f;

        [Tooltip("気持ちのいいところの定義。未設定の場合は、体のどこを撫でても洗っても気持ちよくなる")]
        [SerializeField] private CaringTargetSweetSpots _sweetSpots;

        [Header("視線")]
        [Tooltip("触られている間、プレイヤーを見つめ続ける時間。毎フレーム延長されるため、" +
                 "触るのをやめてからこの時間で視線が外れる")]
        [SerializeField] private float _lookAtPlayerDuration = 1.5f;

        [Header("Body Washing")]
        [Tooltip("体の汚れ。未設定の場合は、スポンジのインタラクト1回で清潔度を固定値だけ回復する従来動作になる")]
        [SerializeField] private BodyDirtLayer _bodyDirt;

        [Tooltip("体の汚れが無い場合に、スポンジ1回で回復する清潔度")]
        [SerializeField] private float _fallbackWashAmount = 50f;

        [Tooltip("洗浄位置を調べるレイの長さ。プレイヤーのインタラクト距離より少し長くしておく")]
        [SerializeField] private float _washProbeDistance = 4f;

        private StillHumanBehaviour _behaviour;
        private StrokeReceiver _strokingSystem;

        private float _feelGoodBlend = 0f;

        /// <summary>このフレームに気持ちのいいところを撫でた／洗ったか</summary>
        private bool _isFeelingGoodThisFrame = false;

        private void Awake()
        {
            _behaviour = GetComponent<StillHumanBehaviour>();
            _strokingSystem = GetComponent<StrokeReceiver>();
        }

        public bool CanInteract(ItemData selectedItem)
        {
            // ジャンプスケア演出中は一切触らせない。
            // 撫でる・洗う・投薬はいずれも表情やパラメータ、ときにはステートまで書き換えるため、
            // 演出の絵が崩れるうえ、世話時間に含めない時間で世話が進んでしまう。
            if (_behaviour.IsInJumpscare) return false;

            // 不満度Maxのゲームオーバー中（叫び・追跡・殺害演出）も一切触らせない。表情や反応で演出が崩れる
            if (_behaviour.IsGameOverInProgress) return false;

            // 使って効果がある物だけを受け付ける。効果の無い物（モップ・遊び道具等）でも「使う」と案内が出ると、
            // 何も起きないうえ、寝ていれば起こしてしまい、プレイヤーが混乱するため
            if (selectedItem == null) return true; // 撫でる
            if (selectedItem is MedicineData) return true;
            if (selectedItem is CaringToolData tool) return HasEffect(tool);
            return false;
        }

        /// <summary>この世話道具を今使って効果があるか。</summary>
        private bool HasEffect(CaringToolData tool)
        {
            if (tool.AffectsCaringTarget) return true;
            if (tool.ToolType != CaringToolType.Sponge) return false;

            // 体の汚れが無い作りなら、洗えば清潔度が戻る。汚れがある作りなら、汚れが無いときは洗っても何も起きない。
            // 手袋スポンジは洗いながら撫でてもいるので、汚れが無くても効果がある
            return _bodyDirt == null || _bodyDirt.HasDirt || tool.CountsAsStroke;
        }

        public void OnInteract(PlayerInteraction interactor)
        {
            if (_behaviour.IsInJumpscare || _behaviour.IsGameOverInProgress) return;

            var item = interactor.GetSelectedItem();
            if (IsContactless(item))
            {
                ApplyCaringTool((CaringToolData)item, interactor);
                return;
            }

            if (HandleNappingWakeUp()) return;
            if (item == null && HandleRampageCounter(_rampageCounterProbability)) return;

            LookAtToucher(item);
            if (item == null) return;

            if (item is CaringToolData tool)
            {
                ApplyCaringTool(tool, interactor);
            }
            else if (item is MedicineData medicine)
            {
                ApplyMedicine(medicine, interactor);
            }
        }

        public void OnInteractHold(PlayerInteraction interactor)
        {
            if (_behaviour.IsInJumpscare || _behaviour.IsGameOverInProgress) return;

            // 触れずに使う道具は単発押しで済むため、長押し中は何もしない（触られた反応も起こさない）
            if (IsContactless(interactor.GetSelectedItem())) return;

            if (HandleNappingWakeUp()) return;

            var item = interactor.GetSelectedItem();

            // 長押し中は毎フレーム呼ばれるため、単発と同じ確率で引くと触れた瞬間にほぼ必ず反撃される。
            // 「毎秒 _rampageCounterProbability」になるよう時間で按分する。
            if (item == null && HandleRampageCounter(_rampageCounterProbability * Time.deltaTime)) return;

            LookAtToucher(item);

            // スポンジは押している間なぞり続けて洗う。
            // 体の汚れが未設定のときは従来どおり単発押しでしか効かないようにする
            // （固定量回復が毎フレーム入ると清潔度が一瞬でMaxになるため）
            if (_bodyDirt != null && item is CaringToolData tool && tool.ToolType == CaringToolType.Sponge)
            {
                WashBody(tool, interactor);

                // 手袋スポンジは手で触れているので、洗いながら撫でてもいる
                if (tool.CountsAsStroke) Stroke(interactor);
                return;
            }

            // 素手は撫でる
            if (item == null) Stroke(interactor);
        }

        /// <summary>
        /// 撫でる処理（StrokeReceiver）を1フレーム分進める。
        /// 気持ちのいいところを撫でていると、効果が大きくなり怒りに転じるのも遅くなり、表情も気持ちよさそうになる。
        /// </summary>
        private void Stroke(PlayerInteraction interactor)
        {
            // pet^2サプリ等でプレイヤーのPettingTimeMultiplierが増加していれば、
            // 「気持ちいい」効果が得られる時間もその分延長される
            var playerStats = interactor.GetComponent<PlayerStats>();
            float pettingTimeMultiplier = playerStats != null ? playerStats.PettingTimeMultiplier : 1f;

            bool onSweetSpot = IsAimingAtSweetSpot(interactor);
            bool isBareHand = interactor.GetSelectedItem() == null;
            _strokingSystem.ApplyStroke(Time.deltaTime, pettingTimeMultiplier, onSweetSpot, isBareHand);

            if (onSweetSpot) _isFeelingGoodThisFrame = true;
        }

        /// <summary>
        /// 触れずに使う道具（ドンナキーモチのスキャン等）か。
        /// 触っていないので、居眠りを起こす・反撃・見つめるといった「触られた反応」の対象外にする。
        /// </summary>
        private static bool IsContactless(ItemData item) => item is CaringToolData tool && !tool.TouchesTarget;

        /// <summary>
        /// 触られたので、プレイヤーの方へ視線を向ける。
        /// 撫でるといった物理的な接触があったときだけ見つめるようにし、
        /// 何もされていない間は視線を外させる。
        ///
        /// スポンジで洗っている間は見つめない。見つめる相手が首の可動域の外にいると
        /// 体ごと向き直るため（BaseCaringTargetBehaviour.TurnBodyTowardLookTarget）、
        /// 背中や首の後ろを洗おうとしても、触れた瞬間にこちらを向かれて洗えなくなる。
        /// </summary>
        private void LookAtToucher(ItemData selectedItem)
        {
            if (selectedItem is CaringToolData tool && tool.ToolType == CaringToolType.Sponge) return;

            _behaviour.LookAtPlayer(_lookAtPlayerDuration);
        }

        /// <summary>
        /// プレイヤーが気持ちのいいところを狙っているかを判定する。
        /// 気持ちのいいところが定義されていない場合は、体のどこでも気持ちいいものとして扱う。
        /// </summary>
        private bool IsAimingAtSweetSpot(PlayerInteraction interactor)
        {
            if (_sweetSpots == null || _sweetSpots.IsEmpty) return true;

            // 手を当てている位置（自動で円を描く）で判定する
            return _sweetSpots.IsAimedAt(interactor.UseRay);
        }

        /// <summary>
        /// 世話道具の効果を世話対象に適用する。
        /// スポンジ：清潔度回復 + 特殊効果
        /// </summary>
        private void ApplyCaringTool(CaringToolData tool, PlayerInteraction interactor)
        {
            if (tool.ToolType == CaringToolType.Sponge) WashBody(tool, interactor);

            // 汎用の特殊効果があれば適用（将来の拡張用）
            foreach (var effect in tool.SpecialEffects)
            {
                _behaviour.Parameters.AddParameter(effect.targetParameter, effect.amount, ParameterChangeCause.CaringTool);
            }

            // ドンナキーモチ（パラメータ表示）等、洗浄以外の道具固有の使い方
            tool.OnUsedOnTarget(_behaviour, interactor);
        }

        /// <summary>
        /// スポンジで体を洗う。
        ///
        /// 体の汚れ（BodyDirtLayer）が設定されている場合は、視線の当たった場所の汚れだけを
        /// 落とし、落ちた量に応じて清潔度が戻る。道具固有の効果（手袋スポンジ・銀のスポンジ）は
        /// 汚れを1つ落としきった時点で BodyDirtLayer 側から発動する。
        ///
        /// 未設定の場合は、インタラクト1回で清潔度を固定量回復する従来動作にフォールバックする。
        /// </summary>
        private void WashBody(CaringToolData tool, PlayerInteraction interactor)
        {
            // 気持ちよさそうな顔は「撫でられている」反応なので、ここでは出さない。
            // 手袋スポンジのように撫でる扱いの道具だけ、Stroke() 側で表情が出る

            if (_bodyDirt == null)
            {
                _behaviour.Parameters.AddParameter(ParameterType.Cleanliness, _fallbackWashAmount, ParameterChangeCause.Wash);
                tool.OnCleaned(_behaviour, _fallbackWashAmount);
                Debug.Log($"[StillHumanInteractable] スポンジで洗浄。清潔度+{_fallbackWashAmount}");
                return;
            }

            // スポンジを当てている位置（自動で円を描く）の汚れを落とす
            _bodyDirt.Scrub(interactor.UseRay, _washProbeDistance,
                tool.CleanStrengthPerSecond * Time.deltaTime, tool);
        }

        /// <summary>
        /// 薬の効果を世話対象に適用し、インベントリから消費する。
        /// </summary>
        private void ApplyMedicine(MedicineData medicine, PlayerInteraction interactor)
        {
            // パラメータ効果を適用
            foreach (var effect in medicine.ParameterEffects)
            {
                _behaviour.Parameters.AddParameter(effect.targetParameter, effect.amount, ParameterChangeCause.Medicine);
            }

            // ステータス効果を適用
            foreach (var effect in medicine.StatusEffects)
            {
                if (effect.add)
                    _behaviour.StatusController.AddStatus(effect.targetStatus);
                else
                    _behaviour.StatusController.RemoveStatus(effect.targetStatus);
            }

            // 複合効果が必要な薬（EmotionModifierMedicine・AllStatusRemoverMedicine等）を適用
            foreach (var special in medicine.SpecialEffects)
            {
                if (special != null) special.Apply(_behaviour);
            }

            // インベントリから消費
            var inventory = interactor.GetComponent<PlayerInventory>();
            inventory?.ConsumeSelected();

            Debug.Log($"[StillHumanInteractable] {medicine.ItemName} を投薬した。");
        }

        private void Update()
        {
            // 気持ちのいいところを触っている間だけ、眼球が外側へ・顎が開く方向へBlend値を進める。
            // 触り続けるほど全開（1.0）に近づき、やめると同じ速さで通常（0）に戻る。
            float direction = _isFeelingGoodThisFrame ? 1f : -1f;
            _feelGoodBlend = Mathf.Clamp01(_feelGoodBlend + direction * Time.deltaTime * _feelGoodBlendSpeed);

            _behaviour.Visuals.SetFloat(StillHumanAnimHashes.Interact_FeelGood_Blend, _feelGoodBlend);
            _isFeelingGoodThisFrame = false; // 次フレームのためにリセット
        }

        /// <summary>
        /// 居眠り中にインタラクトされた場合、起こしてしまったペナルティを与える。
        /// </summary>
        /// <returns>起こしてしまった場合は true（インタラクトの効果は発生しない）</returns>
        private bool HandleNappingWakeUp()
        {
            if (!_behaviour.IsAsleep) return false;

            Debug.Log("[StillHumanInteractable] 居眠り中にインタラクトしてしまい、起きた！");
            _behaviour.StatusController.RemoveStatus(StatusType.Napping);
            _behaviour.Parameters.AddParameter(ParameterType.Dissatisfaction, _wakeupDissatisfactionPenalty, ParameterChangeCause.WakeUp);
            _behaviour.StateMachine.ChangeState(_behaviour.AngryWakeUpState);
            return true;
        }

        /// <summary>
        /// 暴走危機中に素手で撫でられた場合、確率で反撃させる。
        /// 洗浄（手袋スポンジを含む）・投薬では呼ばない。清潔度の低下が原因で暴走危機になったとき、
        /// 洗うたびに殴られると原因を取り除けなくなるため。
        /// </summary>
        /// <param name="probability">この呼び出しでの反撃確率</param>
        /// <returns>反撃した場合は true（インタラクトの効果は発生しない）</returns>
        private bool HandleRampageCounter(float probability)
        {
            if (!_behaviour.StatusController.HasStatus(StatusType.RampageCrisis)) return false;
            if (Random.value >= probability) return false;

            Debug.Log("[StillHumanInteractable] 暴走危機中に触れたため反撃された！");
            _behaviour.StateMachine.ChangeState(_behaviour.PunchState);
            return true;
        }

        public string GetInteractPrompt() => GetInteractPrompt(null);

        /// <summary>
        /// 持ち物ごとの行動名。触ると危ない状態（居眠り・暴走危機）なら、行動名の後ろに注意を添える。
        /// </summary>
        public string GetInteractPrompt(ItemData selectedItem)
        {
            if (_behaviour.IsInJumpscare || _behaviour.IsGameOverInProgress) return string.Empty;

            string action = ActionNameOf(selectedItem);

            // 触れずに使う道具では起こしたり反撃されたりしないので、注意を添えない
            if (IsContactless(selectedItem)) return action;

            if (_behaviour.IsAsleep) return $"{action}　※寝ている…触ると起きそう";
            // 反撃してくるのは素手で撫でたときだけ
            if (selectedItem == null && _behaviour.StatusController.HasStatus(StatusType.RampageCrisis)) return $"{action}　※イライラしている…危険";
            return action;
        }

        /// <summary>撫でる・スポンジでなぞるは押している間効くため、長押しと分かる名前にする。</summary>
        private string ActionNameOf(ItemData selectedItem) => selectedItem switch
        {
            null => "撫でる（長押し）",
            CaringToolData tool when tool.ToolType == CaringToolType.Sponge =>
                _bodyDirt != null ? "体を洗う（長押し）" : "体を洗う",
            MedicineData medicine => $"{medicine.ItemName}を飲ませる",
            DonnaKiMochiData => "スキャンする",
            _ => $"{selectedItem.ItemName}を使う",
        };
    }
}
