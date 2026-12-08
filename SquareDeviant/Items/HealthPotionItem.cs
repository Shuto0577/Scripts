using UnityEngine;

public class HealthPotionItem : MonoBehaviour
{
    public int healAmount = 200;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private GameObject itemPickupEffectPrefab;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            var sharp = collision.GetComponentInParent<SharpController>();
            if (sharp != null)
            {
                if (sharp.healthPotionCount < 2)
                {
                    sharp.healthPotionCount++;
                    sharp.UpdatePotionUI();
                    
                    if (pickupSound != null)
                    {
                        AudioManager.Instance.PlaySE(pickupSound);
                    }

                    ObjectPoolManager.Instance.GetObject(itemPickupEffectPrefab, sharp.transform.position, Quaternion.identity);
                    ObjectPoolManager.Instance.Release(gameObject);
                }
            }
        }
    }
}
