using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class SpriteOutlineGenerator : MonoBehaviour
{
    public enum OutlineColorMode
    {
        HDR,
        RGB
    }

    [Header("アウトライン設定")]
    [SerializeField] private Material outlineMaterial;

    public bool playOnAwake = true;

    [Header("カラー設定")]
    public OutlineColorMode colorMode = OutlineColorMode.HDR;

    // インスペクター上でブルームエフェクト用の輝度設定を行えるようにするためHDRカラーピッカーを有効化
    [ColorUsage(true, true)]
    [SerializeField] private Color hdrOutlineColor = Color.red;

    [ColorUsage(true, false)]
    [SerializeField] private Color rgbOutlineColor = Color.black;

    private SpriteRenderer _parentSR;
    private SpriteRenderer _outlineSR;
    private GameObject _outlineObject;
    private MaterialPropertyBlock _mpb;

    private void Awake()
    {
        _parentSR = GetComponent<SpriteRenderer>();
        _mpb = new MaterialPropertyBlock();
        CreateOutlineObject();
    }

    private void OnEnable()
    {
        if (playOnAwake)
        {
            SetOutlineActive(true);
        }
    }

    private void CreateOutlineObject()
    {
        _outlineObject = new GameObject("OutlineDouble");
        _outlineObject.transform.SetParent(transform);
        _outlineObject.transform.localPosition = Vector3.zero;
        _outlineObject.transform.localRotation = Quaternion.identity;
        _outlineObject.transform.localScale = new Vector3(1.1f, 1.1f, 1.0f);

        _outlineSR = _outlineObject.AddComponent<SpriteRenderer>();
        _outlineSR.material = outlineMaterial;

        UpdateOutlineColor();

        _outlineSR.sortingLayerID = _parentSR.sortingLayerID;
        _outlineSR.sortingOrder = _parentSR.sortingOrder - 1;

        _outlineObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!_outlineObject.activeSelf) return;

        _outlineSR.sprite = _parentSR.sprite;
        _outlineSR.flipX = _parentSR.flipX;
        _outlineSR.flipY = _parentSR.flipY;
    }

    public void SetOutlineActive(bool isActive)
    {
        if (_outlineObject != null)
        {
            _outlineObject.SetActive(isActive);
            if (isActive)
            {
                UpdateOutlineColor();
            }
        }
    }

    private void OnValidate()
    {
        if (_outlineSR != null && _mpb != null)
        {
            UpdateOutlineColor();
        }
    }

    public void UpdateOutlineColor()
    {
        if (_outlineSR == null || _mpb == null) return;

        _outlineSR.GetPropertyBlock(_mpb);

        Color targetColor = (colorMode == OutlineColorMode.HDR) ? hdrOutlineColor : rgbOutlineColor;

        _mpb.SetColor("_OutlineColor", targetColor);
        _outlineSR.SetPropertyBlock(_mpb);
    }
}
