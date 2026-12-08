#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

public class IconExportWindow : EditorWindow
{
    private GameObject targetPrefab;
    private PreviewRenderUtility previewUtility;
    private GameObject previewInstance;

    [SerializeField] private float zoomMultiplier = 4.5f;
    [SerializeField] private Vector3 rotation = new Vector3(15f, -150f, 0f);
    private readonly int textureSize = 512;

    // 黒白2回描画から求めた透過結果（プレビュー表示用）
    private Texture2D previewTexture;

    // これ未満のαは計算誤差とみなして完全透明にする（8bitで1段階分）
    private const float MinVisibleAlpha = 1f / 255f;

    // ドラッグ回転用
    private bool isDragging;
    private const float RotationSensitivity = 0.5f;

    [MenuItem("Assets/Open Icon Exporter", false, 20)]
    public static void ShowWindow()
    {
        IconExportWindow window = GetWindow<IconExportWindow>("Icon Exporter");
        window.minSize = new Vector2(350, 500);
        
        // 選択中のオブジェクトがあれば自動でセット
        if (Selection.activeObject is GameObject go)
        {
            window.SetTarget(go);
        }
    }

    private void SetTarget(GameObject go)
    {
        targetPrefab = go;
        InitPreview();
    }

    private void OnEnable()
    {
        if (targetPrefab != null) InitPreview();
    }

    private void OnDisable()
    {
        if (previewUtility != null)
        {
            previewUtility.Cleanup();
            previewUtility = null;
        }
        DestroyPreviewTexture();
    }

    private void OnDestroy()
    {
        if (previewUtility != null) previewUtility.Cleanup();
        DestroyPreviewTexture();
    }

    private void InitPreview()
    {
        if (previewUtility != null) previewUtility.Cleanup();
        previewUtility = new PreviewRenderUtility();
        
        if (targetPrefab != null)
        {
            previewInstance = Instantiate(targetPrefab);
            previewUtility.AddSingleGO(previewInstance);
        }
    }

    private void OnGUI()
    {
        GUILayout.Label("1. アイコン化するプレハブ / モデル", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        targetPrefab = (GameObject)EditorGUILayout.ObjectField(targetPrefab, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck())
        {
            InitPreview();
        }

        if (targetPrefab == null)
        {
            EditorGUILayout.HelpBox("出力したいプレハブをセットしてください。", MessageType.Info);
            return;
        }

        EditorGUILayout.Space(10);
        GUILayout.Label("2. カメラ設定（プレビューを見ながら調整）", EditorStyles.boldLabel);
        
        EditorGUI.BeginChangeCheck();
        zoomMultiplier = EditorGUILayout.Slider("ズーム距離", zoomMultiplier, 1.0f, 10.0f);
        rotation = EditorGUILayout.Vector3Field("回転 (X, Y, Z)", rotation);
        if (EditorGUI.EndChangeCheck())
        {
            Repaint();
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox("プレビュー上で左ドラッグ: X/Y回転　右ドラッグ: Z回転", MessageType.None);
        EditorGUILayout.Space(4);

        // プレビュー描画エリアの確保
        Rect previewRect = GUILayoutUtility.GetRect(256, 256, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

        // プレビュー領域でのマウスドラッグ回転
        HandlePreviewInput(previewRect);
        
        if (Event.current.type == EventType.Repaint)
        {
            DrawPreview(previewRect);
        }

        EditorGUILayout.Space(10);
        
        // エクスポートボタン
        GUI.backgroundColor = new Color(0.3f, 0.8f, 0.3f); // ボタンを緑色に
        if (GUILayout.Button("PNGとして書き出す (512x512 透過)", GUILayout.Height(50)))
        {
            ExportPNG();
        }
        GUI.backgroundColor = Color.white;
    }

    /// <summary>
    /// プレビュー領域上でのマウスドラッグによる回転操作を処理する。
    /// 左ドラッグ: X軸・Y軸回転、右ドラッグ: Z軸回転、スクロール: ズーム
    /// </summary>
    private void HandlePreviewInput(Rect previewRect)
    {
        Event e = Event.current;
        int controlId = GUIUtility.GetControlID(FocusType.Passive);

        switch (e.GetTypeForControl(controlId))
        {
            case EventType.MouseDown:
                if (previewRect.Contains(e.mousePosition) && (e.button == 0 || e.button == 1))
                {
                    isDragging = true;
                    GUIUtility.hotControl = controlId;
                    e.Use();
                }
                break;

            case EventType.MouseDrag:
                if (isDragging && GUIUtility.hotControl == controlId)
                {
                    if (e.button == 0)
                    {
                        // 左ドラッグ: Y軸（横移動）・X軸（縦移動）回転
                        rotation.y += e.delta.x * RotationSensitivity;
                        rotation.x += e.delta.y * RotationSensitivity;
                    }
                    else if (e.button == 1)
                    {
                        // 右ドラッグ: Z軸回転
                        rotation.z += e.delta.x * RotationSensitivity;
                    }
                    e.Use();
                    Repaint();
                }
                break;

            case EventType.MouseUp:
                if (isDragging && GUIUtility.hotControl == controlId)
                {
                    isDragging = false;
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
                break;

            case EventType.ScrollWheel:
                if (previewRect.Contains(e.mousePosition))
                {
                    // スクロールホイールでズーム調整
                    zoomMultiplier = Mathf.Clamp(zoomMultiplier + e.delta.y * 0.1f, 1.0f, 10.0f);
                    e.Use();
                    Repaint();
                }
                break;
        }
    }

    private void DrawPreview(Rect rect)
    {
        if (previewUtility == null || previewInstance == null) return;

        int width = Mathf.Max(1, Mathf.RoundToInt(rect.width * EditorGUIUtility.pixelsPerPoint));
        int height = Mathf.Max(1, Mathf.RoundToInt(rect.height * EditorGUIUtility.pixelsPerPoint));
        if (previewTexture == null || previewTexture.width != width || previewTexture.height != height)
        {
            DestroyPreviewTexture();
            previewTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        }

        SetupCamera(rect);
        RenderWithAlpha(rect, previewTexture);

        // プレビュー背景用（透過されていることが分かるようにグレーの背景を敷く）
        EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f, 1f));

        // 書き出しと同じ透過結果をGUI上に描画
        GUI.DrawTexture(rect, previewTexture, ScaleMode.ScaleToFit, true);
    }

    private void DestroyPreviewTexture()
    {
        if (previewTexture != null)
        {
            DestroyImmediate(previewTexture);
            previewTexture = null;
        }
    }

    /// <summary>
    /// 背景を黒・白に変えて2回描画し、その差から透明度を求めて destination に書き込む。
    /// シェーダーによっては不透明な面でもアルファを0で出力するため、カメラ出力のアルファをそのまま使うと
    /// モデル全体が透過されて何も表示されない。背景色の影響を受けた量＝透けている量として求めることで、
    /// シェーダーのアルファ出力に依存せずに透過PNGを作る。
    /// </summary>
    private void RenderWithAlpha(Rect rect, Texture2D destination)
    {
        Color[] onBlack = CaptureColors(rect, destination.width, destination.height, Color.black);
        Color[] onWhite = CaptureColors(rect, destination.width, destination.height, Color.white);

        // Linear設定では背景との合成がリニア空間で行われるため、同じ空間で差を取る
        bool isLinear = PlayerSettings.colorSpace == ColorSpace.Linear;
        Color[] result = new Color[onBlack.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = ExtractStraightColor(onBlack[i], onWhite[i], isLinear);
        }

        destination.SetPixels(result);
        destination.Apply();
    }

    /// <summary>
    /// 黒背景での色 = 色 × α、白背景での色 = 色 × α + (1 - α) の関係から、元の色と α を求める。
    /// </summary>
    private static Color ExtractStraightColor(Color onBlack, Color onWhite, bool isLinear)
    {
        if (isLinear)
        {
            onBlack = onBlack.linear;
            onWhite = onWhite.linear;
        }

        float backgroundShowThrough = ((onWhite.r - onBlack.r) + (onWhite.g - onBlack.g) + (onWhite.b - onBlack.b)) / 3f;
        float alpha = Mathf.Clamp01(1f - backgroundShowThrough);
        if (alpha < MinVisibleAlpha) return Color.clear;

        Color straight = new Color(
            Mathf.Clamp01(onBlack.r / alpha),
            Mathf.Clamp01(onBlack.g / alpha),
            Mathf.Clamp01(onBlack.b / alpha),
            alpha);
        return isLinear ? straight.gamma : straight;
    }

    /// <summary>
    /// 指定した背景色でカメラを描画し、width × height のピクセル色を読み出す。
    /// </summary>
    private Color[] CaptureColors(Rect rect, int width, int height, Color background)
    {
        previewUtility.camera.backgroundColor = background;
        previewUtility.BeginPreview(rect, GUIStyle.none);
        previewUtility.camera.Render();
        Texture rendered = previewUtility.EndPreview();

        RenderTexture previous = RenderTexture.active;
        RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(rendered, rt);
        RenderTexture.active = rt;

        Texture2D readback = new Texture2D(width, height, TextureFormat.RGBA32, false);
        readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        Color[] colors = readback.GetPixels();
        DestroyImmediate(readback);
        return colors;
    }

    private void SetupCamera(Rect rect)
    {
        previewUtility.camera.clearFlags = CameraClearFlags.SolidColor;
        previewUtility.camera.allowHDR = false;
        previewUtility.camera.allowMSAA = false;

        previewInstance.transform.position = Vector3.zero;
        previewInstance.transform.rotation = Quaternion.Euler(rotation);

        Renderer[] renderers = System.Array.FindAll(previewInstance.GetComponentsInChildren<Renderer>(),
            renderer => !CaringFailures.EffectRenderers.IsEffect(renderer));
        Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
        if (renderers.Length > 0)
        {
            bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        }

        float distance = bounds.extents.magnitude * zoomMultiplier;
        previewUtility.camera.transform.position = bounds.center + new Vector3(0, 0, -distance);
        previewUtility.camera.transform.LookAt(bounds.center);
        previewUtility.camera.nearClipPlane = 0.1f;
        previewUtility.camera.farClipPlane = distance * 2f;
    }

    private void ExportPNG()
    {
        Rect exportRect = new Rect(0, 0, textureSize, textureSize);
        SetupCamera(exportRect);

        Texture2D tex2D = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        RenderWithAlpha(exportRect, tex2D);

        byte[] bytes = tex2D.EncodeToPNG();
        DestroyImmediate(tex2D);

        string assetPath = AssetDatabase.GetAssetPath(targetPrefab);
        string dir = string.IsNullOrEmpty(assetPath) ? "Assets" : Path.GetDirectoryName(assetPath);
        string savePath = Path.Combine(dir, $"{targetPrefab.name}_Icon.png");

        File.WriteAllBytes(savePath, bytes);
        AssetDatabase.Refresh();
        
        Debug.Log($"<color=cyan>[成功]</color> アイコンを出力しました: {savePath}");
        EditorUtility.DisplayDialog("完了", "アイコン画像の書き出しが完了しました！\n" + savePath, "OK");
    }
}
#endif