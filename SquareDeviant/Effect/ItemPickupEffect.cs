using UnityEngine;
using TMPro;
using DG.Tweening;
using Cysharp.Threading.Tasks;

public class ItemPickupEffect : MonoBehaviour
{
    [SerializeField] private SpriteRenderer iconRenderer;
    [SerializeField] private TextMeshPro textMeshPro;
    [SerializeField] private float duration = 1.0f;
    [SerializeField] private float moveDistance = 1.5f;

    private void OnEnable()
    {
        if (iconRenderer != null)
        {
            Color c = iconRenderer.color;
            c.a = 1f;
            iconRenderer.color = c;
        }
        if (textMeshPro != null)
        {
            Color c = textMeshPro.color;
            c.a = 1f;
            textMeshPro.color = c;
        }

        StartAnimationAsync().Forget();
    }

    private async UniTaskVoid StartAnimationAsync()
    {
        // 初回の Instantiate 直後は ObjectPool 側での transform.position 設定が終わっていないため、1フレーム待機する
        await UniTask.Yield(PlayerLoopTiming.Update, this.GetCancellationTokenOnDestroy());
        
        if (this == null || !gameObject.activeInHierarchy) return;

        Animate();
    }

    private void OnDisable()
    {
        transform.DOKill();
        if (iconRenderer != null) iconRenderer.DOKill();
        if (textMeshPro != null) textMeshPro.DOKill();
    }

    private void Animate()
    {
        Vector3 endPos = transform.position + Vector3.up * moveDistance;

        Sequence seq = DOTween.Sequence();

        seq.Join(transform.DOMove(endPos, duration).SetEase(Ease.OutQuad));

        if (iconRenderer != null)
        {
            seq.Join(iconRenderer.DOFade(0f, duration));
        }

        if (textMeshPro != null)
        {
            seq.Join(textMeshPro.DOFade(0f, duration));
        }

        seq.OnComplete(() =>
        {
            if (gameObject != null)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
        });
    }

    void LateUpdate()
    {
        // 外部要因（親が設定された場合など）による回転を防ぐ
        transform.rotation = Quaternion.identity;
    }
}
