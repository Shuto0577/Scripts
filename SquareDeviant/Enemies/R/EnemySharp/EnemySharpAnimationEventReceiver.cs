using UnityEngine;

public class EnemySharpAnimationEventReceiver : MonoBehaviour
{
    private EnemySharpController _sharpController;

    private void Awake()
    {
        // 親オブジェクト（ルート）から EnemySharpController を取得してキャッシュ
        _sharpController = GetComponentInParent<EnemySharpController>();
    }

    public void AnimEvent_HitboxStart()
    {
        if (_sharpController != null)
        {
            _sharpController.AnimEvent_HitboxStart();
        }
    }

    public void AnimEvent_HitboxEnd()
    {
        if (_sharpController != null)
        {
            _sharpController.AnimEvent_HitboxEnd();
        }
    }

    public void AnimEvent_AttackFinished()
    {
        if (_sharpController != null)
        {
            _sharpController.AnimEvent_AttackFinished();
        }
    }
}
