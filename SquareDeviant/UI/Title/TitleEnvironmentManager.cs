using UnityEngine;
using System;
using Cysharp.Threading.Tasks;
using System.Threading;

public class TitleEnvironmentManager : MonoBehaviour
{

    [System.Serializable]
    public struct SkyGradientColors
    {
        public Color skyTopColor;
        public Color skyBottomColor;
        public Color buildingTintColor;
    }

    [Header("背景オブジェクト")]
    public SpriteRenderer skyRenderer;
    public SpriteRenderer[] buildingRenderers;

    [Header("時間帯ごとの色設定")]
    public SkyGradientColors dayColors = new SkyGradientColors
    {
        skyTopColor = new Color(0.2f, 0.5f, 1f),
        skyBottomColor = new Color(0.6f, 0.8f, 1f),
        buildingTintColor = Color.white
    };

    public SkyGradientColors eveningColors = new SkyGradientColors
    {
        skyTopColor = new Color(0.8f, 0.3f, 0.1f),
        skyBottomColor = new Color(1f, 0.6f, 0.2f),
        buildingTintColor = new Color(0.8f, 0.5f, 0.4f)
    };

    public SkyGradientColors nightColors = new SkyGradientColors
    {
        skyTopColor = new Color(0.05f, 0.05f, 0.2f),
        skyBottomColor = new Color(0.2f, 0.1f, 0.4f),
        buildingTintColor = new Color(0.3f, 0.3f, 0.5f)
    };

    [SerializeField] private bool debugTime = false;
    [SerializeField] private int debugHour = 12;

    [Header("環境生成プレハブ")]
    public GameObject sparrowPrefab;
    public GameObject crowPrefab;
    public GameObject starPrefab;
    [SerializeField] private int starSpawnCount = 50;

    [Header("鳥の群れ設定")]
    [Range(0f, 1f)]
    [SerializeField] private float flockProbability = 0.3f;
    [SerializeField] private int flockMinCount = 2;
    [SerializeField] private int flockMaxCount = 5;
    [SerializeField] private float flockSpawnInterval = 0.3f;

    private Texture2D _gradientTexture;

    private CancellationTokenSource _cts;

    void Start()
    {
        _cts = new CancellationTokenSource();


        if (skyRenderer != null)
        {
            CreateGradientTexture();
        }


        ApplyTimeOfDayEnvironment();
    }

    private void OnDestroy()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
        }
    }

    // メモリ使用量を最小限に抑えつつ滑らかな空のグラデーションを表現するため、2x1ピクセルのテクスチャをBilinear補間して使用する
    private void CreateGradientTexture()
    {
        _gradientTexture = new Texture2D(1, 2);
        _gradientTexture.wrapMode = TextureWrapMode.Clamp;
        _gradientTexture.filterMode = FilterMode.Bilinear;


        Sprite newSprite = Sprite.Create(_gradientTexture, new Rect(0, 0, 1, 1f), new Vector2(0.5f, 0.5f), 1f);
        skyRenderer.sprite = newSprite;

        // 色の二重乗算による意図しない暗化を防ぐため
        skyRenderer.color = Color.white;
    }

    private void ApplyTimeOfDayEnvironment()
    {

        int currentHour = debugTime ? debugHour : DateTime.Now.Hour;

        if (currentHour >= 6 && currentHour < 16)
        {

            SetEnvironmentColors(dayColors);
            SpawnBirdsAsync(sparrowPrefab, _cts.Token).Forget();
        }
        else if (currentHour >= 16 && currentHour < 19)
        {

            SetEnvironmentColors(eveningColors);
            SpawnBirdsAsync(crowPrefab, _cts.Token).Forget();
        }
        else
        {

            SetEnvironmentColors(nightColors);
            SpawnStars();
        }
    }

    private void SetEnvironmentColors(SkyGradientColors colors)
    {

        if (_gradientTexture != null)
        {
            _gradientTexture.SetPixel(0, 1, colors.skyTopColor);
            _gradientTexture.SetPixel(0, 0, colors.skyBottomColor);
            _gradientTexture.Apply();
        }


        foreach (var building in buildingRenderers)
        {
            if (building != null) building.color = colors.buildingTintColor;
        }
    }

    private async UniTaskVoid SpawnBirdsAsync(GameObject prefab, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (prefab != null)
            {

                bool isFlocking = UnityEngine.Random.value < flockProbability;
                int spawnCount = isFlocking
                    ? UnityEngine.Random.Range(flockMinCount, flockMaxCount + 1)
                    : 1;

                for (int i = 0; i < spawnCount; i++)
                {
                    // 全ての鳥が完全に同じ高さで飛行することによる不自然さを防ぐため
                    float yOffset = isFlocking ? UnityEngine.Random.Range(-0.8f, 0.8f) : 0f;
                    Vector3 spawnPos = new Vector3(-10f, UnityEngine.Random.Range(2f, 8f) + yOffset, 0f);
                    Instantiate(prefab, spawnPos, Quaternion.identity);

                    if (isFlocking && i < spawnCount - 1)
                    {

                        await UniTask.Delay(TimeSpan.FromSeconds(flockSpawnInterval), cancellationToken: token);
                    }
                }
            }

            // 定期的なスポーンによる機械的な印象を防ぐため
            float waitTime = UnityEngine.Random.Range(3f, 8f);
            await UniTask.Delay(TimeSpan.FromSeconds(waitTime), cancellationToken: token);
        }
    }

    private void SpawnStars()
    {
        if (starPrefab == null || Camera.main == null) return;

        float screenHeight = Camera.main.orthographicSize * 2f;
        float screenWidth = screenHeight * Camera.main.aspect * 1.5f;

        for (int i = 0; i < starSpawnCount; i++)
        {

            Vector3 spawnPos = new Vector3(
                UnityEngine.Random.Range(-screenWidth / 2f, screenWidth / 2f),
                UnityEngine.Random.Range(-screenHeight / 2f, screenHeight / 2f),
                0f
            );
            Instantiate(starPrefab, spawnPos, Quaternion.identity);
        }
    }
}
