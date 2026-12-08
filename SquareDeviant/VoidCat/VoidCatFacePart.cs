using UnityEngine;
using DG.Tweening;

public class VoidCatFacePart : MonoBehaviour
{
    [Header("ふわふわ設定 (常時)")]
    public float floatSpeed = 2.0f;
    public float floatAmp = 0.1f;

    [Header("ぬるぬる移動設定 (顔の中を滑る)")]
    // 顔の輪郭からパーツがはみ出さないよう、移動半径を制約する
    public float wanderRadius = 0.3f;
    public float moveDuration = 2.0f;

    private Vector3 initialLocalPos;
    private Vector3 randomOffset;

    void Start()
    {
        initialLocalPos = transform.localPosition;

        MoveRandomly();
    }

    void Update()
    {
        // ポーズ中も浮遊感を損なわせないためTime.unscaledTimeを採用し、単純なSin波で呼吸感を演出する
        float floatY = Mathf.Sin(Time.unscaledTime * floatSpeed) * floatAmp;
        transform.localPosition = initialLocalPos + randomOffset + new Vector3(0, floatY, 0);
    }

    private void MoveRandomly()
    {
        // 規則的な動きによる機械っぽさを排除するため、ランダムな方向へのオフセットを用いる
        Vector3 targetOffset = (Vector3)Random.insideUnitCircle * wanderRadius;

        DOTween.To(() => randomOffset, x => randomOffset = x, targetOffset, moveDuration)
            .SetEase(Ease.InOutSine)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                DOVirtual.DelayedCall(Random.Range(0.5f, 2.0f), MoveRandomly).SetUpdate(true);
            });
    }

    private void OnDestroy()
    {
        DOTween.Kill(this);
    }
}