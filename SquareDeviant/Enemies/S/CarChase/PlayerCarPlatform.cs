using UnityEngine;
using System.Collections.Generic;

public class PlayerCarPlatform : MonoBehaviour
{
    public List<Transform> passengers = new List<Transform>();

    [SerializeField] private TrailRenderer[] trails;

    private void Start()
    {
        foreach (var trail in trails)
        {
            trail.Clear();
        }
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        Transform characterRoot = GetCharacterRoot(col);
        if (characterRoot != null)
        {
            if (IsTrappedByLeavingCar(characterRoot)) return;
            if (!passengers.Contains(characterRoot))
            {
                passengers.Add(characterRoot);
                characterRoot.SetParent(this.transform);
            }
        }
    }

    private void OnTriggerStay2D(Collider2D col)
    {
        Transform characterRoot = GetCharacterRoot(col);
        if (characterRoot != null)
        {
            if (IsTrappedByLeavingCar(characterRoot)) return;
            if (!passengers.Contains(characterRoot))
            {
                passengers.Add(characterRoot);
            }

            if (characterRoot.parent != this.transform)
            {
                characterRoot.SetParent(this.transform);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D col)
    {
        Transform characterRoot = GetCharacterRoot(col);
        if (characterRoot != null && passengers.Contains(characterRoot))
        {
            passengers.Remove(characterRoot);

            // 別の車に乗り移った場合は既にそちらの親になっているため、
            if (characterRoot.parent == this.transform)
            {
                characterRoot.SetParent(null);
            }
        }
    }

    private bool IsTrappedByLeavingCar(Transform characterRoot)
    {
        if (characterRoot.parent != null)
        {
            var leavingCar = characterRoot.parent.GetComponent<EnemyCarController>();
            if (leavingCar != null && leavingCar.IsLeaving) return true;
        }
        return false;
    }

    private Transform GetCharacterRoot(Collider2D col)
    {
        if (col.CompareTag("Player"))
        {
            var sc = col.GetComponentInParent<SharpController>();
            if (sc != null) return sc.transform;
        }
        else if (col.CompareTag("Enemy"))
        {
            var sword = col.GetComponentInParent<CC_SwordController>();
            if (sword != null) return sword.transform;
        }
        return null;
    }
}
