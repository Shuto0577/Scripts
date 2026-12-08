using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    public class CaringTargetStatus : MonoBehaviour
    {
        private readonly HashSet<StatusType> _activeStatuses = new HashSet<StatusType>();

        public event Action<StatusType, bool> OnStatusChanged;

        public bool HasStatus(StatusType statusType) => _activeStatuses.Contains(statusType);
        
        public IReadOnlyCollection<StatusType> ActiveStatuses => _activeStatuses;

        public void AddStatus(StatusType statusType)
        {
            if (_activeStatuses.Add(statusType))
            {
                OnStatusChanged?.Invoke(statusType, true);
                Debug.Log($"[CaringTargetStatus] 付与: {statusType}");
            }
        }

        public void RemoveStatus(StatusType statusType)
        {
            if (_activeStatuses.Remove(statusType))
            {
                OnStatusChanged?.Invoke(statusType, false);
                Debug.Log($"[CaringTargetStatus] 解除: {statusType}");
            }
        }

        public void ClearAll()
        {
            var list = new List<StatusType>(_activeStatuses);
            foreach (var s in list)
            {
                RemoveStatus(s);
            }
        }
    }
}
