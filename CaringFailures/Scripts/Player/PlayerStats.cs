using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーのステータス管理。
    /// 体力・スタミナは MaxValue が拡張可能で、日を跨いで引き継ぐ。
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [SerializeField] private float _initialMaxHealth = 100f;
        [SerializeField] private float _initialMaxStamina = 50f;
        [SerializeField] private float _healthRecoveryPerDay = 20f;

        public float MaxHealth { get; private set; }
        public float MaxStamina { get; private set; }
        public float CurrentHealth { get; private set; }
        public float CurrentStamina { get; private set; }

        /// <summary>撫で効果時間乗数（1.0が基準、1.1で10%増加）</summary>
        public float PettingTimeMultiplier { get; set; } = 1.0f;

        /// <summary>ステロイド等、購入して重複加算される恒久的なダメージ軽減率</summary>
        public float DamageReductionRate { get; set; } = 0f;

        /// <summary>プロテクター等、インベントリに入れている間だけ有効な装備由来のダメージ軽減率</summary>
        public float EquipmentDamageReductionRate { get; set; } = 0f;

        /// <summary>カフェイン等によるスタミナ消費速度の乗数（1.0で通常、1.05で5%増加）。重複可能なので乗算で積み上げる。</summary>
        public float StaminaDrainMultiplier { get; set; } = 1.0f;

        /// <summary>致死ダメージを体力1で耐える復活効果が有効かどうか</summary>
        public bool HasRevival { get; private set; }

        public event Action<float, float> OnHealthChanged;
        public event Action<float, float> OnStaminaChanged;
        public event Action OnDied;

        /// <summary>
        /// TakeDamage で実際にダメージを受けたとき（軽減後）に通知する。
        /// Kill による即死では通知しない（軽減の対象外のため、軽減演出を出す必要が無い）。
        /// 引数は攻撃が進んできた向き（ワールド。攻撃した側→プレイヤー）。分からない攻撃では null。
        /// </summary>
        public event Action<Vector3?> OnDamageTaken;

        private PlayerLocomotion _locomotion;

        private void Awake()
        {
            _locomotion = GetComponent<PlayerLocomotion>();

            MaxHealth = _initialMaxHealth;
            MaxStamina = _initialMaxStamina;
            CurrentHealth = MaxHealth;
            CurrentStamina = MaxStamina;

            RestoreFromRunProgress();
        }

        private void OnEnable()
        {
            if (DayCycle.Instance != null)
                DayCycle.Instance.OnDayAdvanced += HandleDayAdvanced;
            SceneFlow.OnBeforeSceneChange += StoreToRunProgress;
        }

        private void OnDisable()
        {
            if (DayCycle.Instance != null)
                DayCycle.Instance.OnDayAdvanced -= HandleDayAdvanced;
            SceneFlow.OnBeforeSceneChange -= StoreToRunProgress;
        }

        /// <summary>
        /// プレイヤーはシーンごとに作り直されるため、前のシーンでの状態を RunProgress から引き継ぐ。
        /// 記録した日より後の日なら、日またぎの回復をここで足す
        /// （日を進める自室シーンにはプレイヤーのステータスが無く、その場では回復できないため）。
        /// 引き継いだ直後の状態を書き戻しておき、世話シーン開始時のセーブに回復後の値が載るようにする。
        /// </summary>
        private void RestoreFromRunProgress()
        {
            var progress = RunProgress.Instance;
            if (progress == null) return;

            // 引き継ぐ状態がまだ無い（プレイ開始直後）ときも、初期値を預けておく。
            // 預けないと世話シーン開始時のセーブにプレイヤーの状態が載らず、
            // 再開したときに体力も移動速度も 0 で復元されてしまう。
            if (progress.PlayerSnapshot == null)
            {
                StoreToRunProgress();
                return;
            }

            var snapshot = progress.PlayerSnapshot;
            MaxHealth = snapshot.MaxHealth;
            CurrentHealth = snapshot.CurrentHealth;
            MaxStamina = snapshot.MaxStamina;
            CurrentStamina = MaxStamina;
            PettingTimeMultiplier = snapshot.PettingTimeMultiplier;
            DamageReductionRate = snapshot.DamageReductionRate;
            StaminaDrainMultiplier = snapshot.StaminaDrainMultiplier;
            HasRevival = snapshot.HasRevival;
            if (_locomotion != null) _locomotion.SprintSpeedMultiplier = snapshot.MoveSpeedMultiplier;

            if (DayCycle.Instance != null && snapshot.CapturedDay < DayCycle.Instance.CurrentDay)
                RecoverHealthOnDayStart();

            StoreToRunProgress();
        }

        /// <summary>シーンを離れる直前に呼ばれ、次のシーンへ持ち越す状態を RunProgress に預ける。</summary>
        private void StoreToRunProgress()
        {
            if (RunProgress.Instance == null) return;
            RunProgress.Instance.StorePlayerSnapshot(CreateSnapshot());
        }

        private PlayerStatsSnapshot CreateSnapshot() => new PlayerStatsSnapshot
        {
            CapturedDay = DayCycle.Instance != null ? DayCycle.Instance.CurrentDay : 1,
            MaxHealth = MaxHealth,
            CurrentHealth = CurrentHealth,
            MaxStamina = MaxStamina,
            PettingTimeMultiplier = PettingTimeMultiplier,
            DamageReductionRate = DamageReductionRate,
            StaminaDrainMultiplier = StaminaDrainMultiplier,
            MoveSpeedMultiplier = _locomotion != null ? _locomotion.SprintSpeedMultiplier : 1f,
            HasRevival = HasRevival,
        };

        /// <summary>
        /// 日が進んだとき（DayCycle.OnDayAdvanced）に呼ばれ、体力を日またぎ回復させる。
        /// </summary>
        private void HandleDayAdvanced(int day)
        {
            RecoverHealthOnDayStart();
        }

        /// <param name="incomingDirection">攻撃が進んできた向き（攻撃した側→プレイヤー）。被ダメージ演出の向きに使う</param>
        public void TakeDamage(float amount, Vector3? incomingDirection = null)
        {
            if (amount <= 0f) return;

            float totalReduction = Mathf.Clamp01(DamageReductionRate + EquipmentDamageReductionRate);
            float actualDamage = amount * (1f - totalReduction);
            float newHealth = CurrentHealth - actualDamage;

            if (newHealth <= 0f && HasRevival)
            {
                HasRevival = false;
                newHealth = 1f;
                Debug.Log("[PlayerStats] 復活効果発動。体力1で耐えた。");
            }

            CurrentHealth = Mathf.Clamp(newHealth, 0f, MaxHealth);
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
            OnDamageTaken?.Invoke(incomingDirection);

            if (CurrentHealth <= 0f)
                OnDied?.Invoke();
        }

        /// <summary>
        /// 化け物に捕まって殺されたときに呼ぶ。復活効果もダメージ軽減も無視して体力を0にする。
        /// ゲームオーバー画面へ進むきっかけは体力0の通知（OnDied）だけのため、
        /// 復活や軽減で耐えさせると、殺害演出で暗転したまま先へ進めなくなる。
        /// </summary>
        public void Kill()
        {
            if (CurrentHealth <= 0f) return;

            CurrentHealth = 0f;
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
            OnDied?.Invoke();
        }

        public void RecoverHealth(float amount)
        {
            if (amount <= 0f) return;
            CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0f, MaxHealth);
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        public void RecoverHealthOnDayStart()
        {
            RecoverHealth(_healthRecoveryPerDay);
        }

        public void IncreaseMaxHealth(float amount)
        {
            if (amount <= 0f) return;
            MaxHealth += amount;
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        public void UseStamina(float amount)
        {
            if (amount <= 0f) return;
            CurrentStamina = Mathf.Clamp(CurrentStamina - amount, 0f, MaxStamina);
            OnStaminaChanged?.Invoke(CurrentStamina, MaxStamina);
        }

        public void RecoverStamina(float amount)
        {
            if (amount <= 0f) return;
            CurrentStamina = Mathf.Clamp(CurrentStamina + amount, 0f, MaxStamina);
            OnStaminaChanged?.Invoke(CurrentStamina, MaxStamina);
        }

        public void IncreaseMaxStamina(float amount)
        {
            if (amount <= 0f) return;
            MaxStamina += amount;
            OnStaminaChanged?.Invoke(CurrentStamina, MaxStamina);
        }

        public void SetRevival(bool value)
        {
            HasRevival = value;
        }
    }
}
