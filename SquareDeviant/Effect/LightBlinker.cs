using UnityEngine;
using UnityEngine.Rendering.Universal; // Light2Dの操作に必須

public class LightBlinker : MonoBehaviour
{
    [SerializeField, Header("点滅させるライト")]
    private Light2D targetLight;

    [SerializeField, Header("最小の明るさ")]
    private float minIntensity = 0.2f;

    [SerializeField, Header("最大の明るさ")]
    private float maxIntensity = 1.5f;

    [SerializeField, Header("点滅の速さ")]
    private float pulseSpeed = 5f;

    private void Reset()
    {
        // スクリプトをアタッチした際、自動的に同じオブジェクトのLight2Dを取得
        targetLight = GetComponent<Light2D>();
    }

    private void Update()
    {
        if (targetLight == null) return;

        // Mathf.Sinを使って、滑らかに波打つように数値を往復させる
        // -1 〜 1 のSin波を 0 〜 1 に変換し、明るさの範囲に適用
        float t = (Mathf.Sin(Time.time * pulseSpeed) + 1f) / 2f;
        targetLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
    }
}