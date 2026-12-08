using UnityEngine;
using UnityEngine.UI;

public class UVScroller : MonoBehaviour
{
    [SerializeField] private float scrollSpeed = 0.5f;
    private Material mat;

    void Start()
    {
        mat = GetComponent<SpriteRenderer>().material;
    }

    void Update()
    {
        // オブジェクトのTransformを移動させずに背景スクロールを表現するため、マテリアルのUVオフセットを操作する
        float offset = Time.time * scrollSpeed;
        mat.mainTextureOffset = new Vector2(0, offset);
    }
}