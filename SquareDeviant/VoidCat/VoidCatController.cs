using UnityEngine;
using DG.Tweening;

public class VoidCatController : MonoBehaviour
{
    [Header("移動設定")]
    [SerializeField] private float entryDuration = 5.0f;
    [SerializeField] private float moveSpeed = 1.5f;

    private float minScreenX, maxScreenX, minScreenY, maxScreenY;

    void Start()
    {
        if (Camera.main != null)
        {
            float dist = transform.position.z - Camera.main.transform.position.z;
            minScreenX = Camera.main.ViewportToWorldPoint(new Vector3(1f / 4.2f, 0, Camera.main.nearClipPlane)).x;
            maxScreenX = Camera.main.ViewportToWorldPoint(new Vector3(1f - (1f / 4.2f), 0, Camera.main.nearClipPlane)).x;
            minScreenY = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, Camera.main.nearClipPlane)).y;
            maxScreenY = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, Camera.main.nearClipPlane)).y;
        }

        transform.position = new Vector3(maxScreenX + 5f, Random.Range(minScreenY, maxScreenY), 0);

        transform.DOMove(new Vector3(maxScreenX - 2f, transform.position.y, 0), entryDuration)
            .SetEase(Ease.InOutSine)
            .OnComplete(WanderAround);
    }

    private void WanderAround()
    {
        Vector3 targetPos = new Vector3(
            Random.Range(minScreenX, maxScreenX),
            Random.Range(minScreenY, maxScreenY),
            transform.position.z
        );

        // 目的地までの距離に関わらず移動速度を一定に保つことで、不自然な加速やジッターを防ぐ
        float duration = Vector3.Distance(transform.position, targetPos) / moveSpeed;

        transform.DOMove(targetPos, duration)
            .SetEase(Ease.InOutSine)
            .OnComplete(() =>
            {
                DOVirtual.DelayedCall(Random.Range(1f, 3f), WanderAround);
            });
    }

    private void OnDestroy()
    {
        transform.DOKill();
    }
}
