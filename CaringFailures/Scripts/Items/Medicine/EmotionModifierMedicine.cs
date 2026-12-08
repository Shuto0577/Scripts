using UnityEngine;
using System;

namespace CaringFailures
{
    [CreateAssetMenu(menuName = "CaringFailures/Items/Medicine/EmotionModifier", fileName = "NewEmotionModifier")]
    public class EmotionModifierMedicine : MedicineEffect
    {
        public enum TargetEmotion { Anger, Sadness, Fun, Joy }
        public TargetEmotion targetEmotion;
        public float targetValue = 0f;

        public override void Apply(BaseCaringTargetBehaviour target)
        {
            ParameterType pt = ParameterType.Anger;
            switch(targetEmotion) {
                case TargetEmotion.Anger: pt = ParameterType.Anger; break;
                case TargetEmotion.Sadness: pt = ParameterType.Sorrow; break;
                case TargetEmotion.Fun: pt = ParameterType.Fun; break;
                case TargetEmotion.Joy: pt = ParameterType.Joy; break;
            }
            target.Parameters.SetParameterWithCause(pt, targetValue, ParameterChangeCause.Medicine);
        }
    }
}
