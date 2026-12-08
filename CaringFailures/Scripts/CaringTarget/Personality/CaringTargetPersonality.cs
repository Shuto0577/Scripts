using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の性格を管理する。個体差によりランダムで0～3つの性格が付与され、
    /// ステージ開始からクリアまで（このコンポーネントが破棄されるまで）変わらない。
    /// 各性格の具体的な効果量はここで一括管理し、他システム（CaringTargetParameters・
    /// StillHumanBehaviour・各遊び道具スクリプト等）はこのコンポーネントを参照するだけでよい。
    /// </summary>
    public class CaringTargetPersonality : MonoBehaviour
    {
        private const int MinPersonalityCount = 1;
        private const int MaxPersonalityCount = 3;

        [Header("感情豊か：喜怒哀楽すべての変動（増減とも）の倍率")]
        [SerializeField] private float _emotionallyRichMultiplier = 1.5f;

        [Header("短気：怒の上昇/減少の倍率")]
        [SerializeField] private float _shortTemperedIncreaseMultiplier = 1.5f;
        [SerializeField] private float _shortTemperedDecreaseMultiplier = 0.5f;

        [Header("ネガティブ：哀の上昇/減少の倍率")]
        [SerializeField] private float _negativeIncreaseMultiplier = 1.5f;
        [SerializeField] private float _negativeDecreaseMultiplier = 0.5f;

        [Header("陽気：楽の上昇/減少の倍率")]
        [SerializeField] private float _cheerfulIncreaseMultiplier = 1.5f;
        [SerializeField] private float _cheerfulDecreaseMultiplier = 0.5f;

        [Header("わがまま：不満度の変動（増減とも）の倍率")]
        [SerializeField] private float _selfishMultiplier = 1.5f;

        [Header("きれい好き：不潔による不満度上昇の倍率")]
        [SerializeField] private float _cleanlyDirtyDissatisfactionMultiplier = 2f;

        [Header("グルメ：空腹による不満度上昇の倍率")]
        [SerializeField] private float _gourmetHungryDissatisfactionMultiplier = 2f;

        [Header("甘えん坊：かまちょ付与確率の倍率")]
        [SerializeField] private float _spoiledClingyProbabilityMultiplier = 2f;

        [Header("人想い：プレイヤーへの与ダメージの倍率")]
        [SerializeField] private float _empatheticDamageMultiplier = 0.5f;

        [Header("遊び好き：遊びによる効果量の倍率")]
        [SerializeField] private float _playLoverEffectMultiplier = 1.5f;

        private readonly HashSet<PersonalityType> _personalities = new HashSet<PersonalityType>();
        public IReadOnlyCollection<PersonalityType> Personalities => _personalities;

        /// <summary>
        /// 性格は「ステージ開始からクリアまで変わらない」。
        /// 世話シーンは日ごとに読み直すので、プレイ中に一度だけ抽選し、結果を RunProgress に預けて翌日以降も使う。
        /// RunProgress が無い（検証用に世話シーンを直接再生した）場合は、その場で抽選するだけにする。
        /// </summary>
        private void Awake()
        {
            var progress = RunProgress.Instance;
            if (progress != null && progress.Personalities != null)
            {
                foreach (var personality in progress.Personalities) _personalities.Add(personality);
                Debug.Log($"[CaringTargetPersonality] 性格（引き継ぎ）: {string.Join(", ", _personalities)}");
                return;
            }

            AssignRandomPersonalities();
            if (progress != null && progress.HasActiveRun) progress.StorePersonalities(_personalities);
        }

        private void AssignRandomPersonalities()
        {
            var pool = ((PersonalityType[])System.Enum.GetValues(typeof(PersonalityType))).ToList();
            int count = Random.Range(MinPersonalityCount, MaxPersonalityCount + 1);

            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int index = Random.Range(0, pool.Count);
                _personalities.Add(pool[index]);
                pool.RemoveAt(index);
            }

            Debug.Log($"[CaringTargetPersonality] 性格: {string.Join(", ", _personalities)}");
        }

        public bool HasPersonality(PersonalityType type) => _personalities.Contains(type);

        /// <summary>
        /// 喜怒哀楽パラメータの増減に対する性格倍率を返す。
        /// CaringTargetParameters.AddParameter から呼ばれることで、
        /// 撫でる・遊ぶ・投薬・自然減衰など全ての変動経路に自動的に反映される。
        /// </summary>
        public float GetParameterMultiplier(ParameterType type, bool isIncrease)
        {
            float multiplier = 1f;

            bool isEmotionParam = type == ParameterType.Joy || type == ParameterType.Anger
                || type == ParameterType.Sorrow || type == ParameterType.Fun;
            if (isEmotionParam && HasPersonality(PersonalityType.EmotionallyRich))
                multiplier *= _emotionallyRichMultiplier;

            if (type == ParameterType.Anger && HasPersonality(PersonalityType.ShortTempered))
                multiplier *= isIncrease ? _shortTemperedIncreaseMultiplier : _shortTemperedDecreaseMultiplier;

            if (type == ParameterType.Sorrow && HasPersonality(PersonalityType.Negative))
                multiplier *= isIncrease ? _negativeIncreaseMultiplier : _negativeDecreaseMultiplier;

            if (type == ParameterType.Fun && HasPersonality(PersonalityType.Cheerful))
                multiplier *= isIncrease ? _cheerfulIncreaseMultiplier : _cheerfulDecreaseMultiplier;

            if (type == ParameterType.Dissatisfaction && HasPersonality(PersonalityType.Selfish))
                multiplier *= _selfishMultiplier;

            return multiplier;
        }

        public float CleanlyDirtyDissatisfactionMultiplier =>
            HasPersonality(PersonalityType.Cleanly) ? _cleanlyDirtyDissatisfactionMultiplier : 1f;

        public float GourmetHungryDissatisfactionMultiplier =>
            HasPersonality(PersonalityType.Gourmet) ? _gourmetHungryDissatisfactionMultiplier : 1f;

        public float SpoiledClingyProbabilityMultiplier =>
            HasPersonality(PersonalityType.Spoiled) ? _spoiledClingyProbabilityMultiplier : 1f;

        public float EmpatheticDamageMultiplier =>
            HasPersonality(PersonalityType.Empathetic) ? _empatheticDamageMultiplier : 1f;

        public float PlayLoverEffectMultiplier =>
            HasPersonality(PersonalityType.PlayLover) ? _playLoverEffectMultiplier : 1f;
    }
}
