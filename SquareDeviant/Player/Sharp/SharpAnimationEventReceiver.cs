using UnityEngine;

/// <summary>
/// UnityのAnimation EventはAnimatorと同一GameObjectのメソッドしか呼び出せない制約があるため、
/// ロジックを担当する親オブジェクト(SharpController)へイベントを転送する中継役として配置。
/// </summary>
public class SharpAnimationEventReceiver : MonoBehaviour
{
    private SharpController _sharpController;

    private void Awake()
    {
        _sharpController = GetComponentInParent<SharpController>();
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

    public void AnimEvent_ParryWindowEnd()
    {
        if (_sharpController != null)
        {
            _sharpController.AnimEvent_ParryWindowEnd();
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
