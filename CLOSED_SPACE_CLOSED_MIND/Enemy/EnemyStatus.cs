using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 全敵共通のステータス管理。ベースパラメータはEnemyParameterData ScriptableObjectで定義し、
    /// ランタイムではバフ・デバフによる変動分を加算する設計。
    /// </summary>
    public class EnemyStatus : MonoBehaviour, IDamageable
    {
        [SerializeField]
        private EnemyParameterData _enemyData;

        [SerializeField]
        private float _currentHp;

        private float _nextFlinchTime = 0f;
        public event Action OnFlinchTriggered;
        public event Action OnAlertTriggered;
        public event Action OnDeathTriggered;
        public event Action<float, float> HpChanged;
        public float MaxHp => _enemyData.baseMaxLife;

        /// <summary>デバッグ用。true の間は、どの敵も一撃で倒れる。切り替えは DevTools の OneHitKillDebugToggle が行う。</summary>
        public static bool OneHitKill { get; set; }

        /// <summary>HP が 0 になったか。死亡後は被ダメージを受け付けない(破棄までの間に当たっても怯み・警戒・死亡を再発火させない)。</summary>
        public bool IsDead { get; private set; }

        public float CurrentAttackPower
        {
            get
            {
                float buffBonus = 0f;
                return _enemyData.baseAttackPower + buffBonus;
            }
        }

        public float CurrentDefense
        {
            get
            {
                float buffBonus = 0f;
                return _enemyData.baseDefense + buffBonus;
            }
        }

        void Start()
        {
            _currentHp = MaxHp;
        }

        public void TakeDamage(float damage, bool isCritical, bool suppressFlinch = false)
        {
            if (IsDead)
                return;

            float finalDamage = DamageFormula.ApplyDefense(damage, CurrentDefense);
            if (OneHitKill)
                finalDamage = Mathf.Max(finalDamage, _currentHp);

            _currentHp -= finalDamage;

            //HPが変化するのは攻撃を受けた時のみ（回復はしない）なので、攻撃を受けた直後に現在のHPと最大HPとを一緒にHPの値が変わったことを知らせる。ここでは段階を変えることはしない。
            HpChanged?.Invoke(_currentHp, MaxHp);

            // StatusクラスがAIの現在の状態（未発見等）に依存するのを防ぎ、状態管理の責務をコントローラ側に集約するため、イベントは無条件で発火させる
            OnAlertTriggered?.Invoke();

            // 連続攻撃によるハメ状態（永続的な怯み）を防止し、反撃の機会を確保するためのスーパーアーマー設計
            if (Time.time >= _nextFlinchTime)
            {
                if (isCritical || finalDamage >= _enemyData.flinchDamageThreshold)
                {
                    OnFlinchTriggered?.Invoke();

                    _nextFlinchTime = Time.time + _enemyData.flinchCooldownTime;
                    DevLog.Log(
                        $"{_enemyData.characterName}が怯んだ！ {_enemyData.flinchCooldownTime}秒間スーパーアーマーになります。"
                    );
                }
            }
            DevLog.Log(
                $"{_enemyData.characterName}は {finalDamage} ダメージを受けた！ 残りHP: {_currentHp}/{MaxHp}"
            );

            if (_currentHp <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            IsDead = true;
            OnDeathTriggered?.Invoke();
            DevLog.Log($"{_enemyData.characterName}は死んだ");
            Destroy(gameObject, 5.0f);
        }
    }
}
