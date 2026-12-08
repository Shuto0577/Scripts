using UnityEngine;

public class GlowController : MonoBehaviour
{
    // 描画パイプラインにおけるブルームエフェクトでの輝度抽出対象とするためHDRを有効化
    [ColorUsage(true, true)]
    [SerializeField] private Color glowColor = Color.white;
    [SerializeField] private float intensity = 5f;

    void OnEnable()
    {
        // オブジェクトプールによる再利用時、他のインスタンスが上書きしたマテリアルパラメータを初期状態にリセットして表示不具合を防ぐ
        var renderer = GetComponent<Renderer>();
        if (renderer == null) return;

        renderer.material.SetColor("_GlowColor", glowColor);
        renderer.material.SetFloat("_Intensity", intensity);
    }
}