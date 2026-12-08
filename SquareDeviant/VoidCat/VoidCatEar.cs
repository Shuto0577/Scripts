using UnityEngine;
using DG.Tweening;

public class VoidCatEar : MonoBehaviour
{
    [Header("ピコピコ設定")]
    public float twitchAngle = 15f;
    public float twitchDuration = 0.3f;
    public float minInterval = 2f;
    public float maxInterval = 8f;

    void Start()
    {
        ScheduleTwitch();
    }

    private void ScheduleTwitch()
    {
        float interval = Random.Range(minInterval, maxInterval);
        // タイムスケールが0（ポーズ中など）でも生物らしさを維持するため、独立して動かす
        DOVirtual.DelayedCall(interval, Twitch).SetUpdate(true);
    }

    private void Twitch()
    {
        // 猫の耳特有の「ピクッ」とした硬い反射的動作を表現するため、振動数を少なく弾力性を低めに設定している
        transform.DOPunchRotation(new Vector3(0, 0, twitchAngle), twitchDuration, vibrato: 2, elasticity: 0.5f)
            .SetUpdate(true)
            .OnComplete(ScheduleTwitch);
    }

    private void OnDestroy()
    {
        transform.DOKill();
    }
}