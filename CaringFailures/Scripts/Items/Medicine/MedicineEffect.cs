using UnityEngine;

namespace CaringFailures
{
    public abstract class MedicineEffect : ScriptableObject
    {
        public abstract void Apply(BaseCaringTargetBehaviour target);
    }
}
