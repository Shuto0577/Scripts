using UnityEngine;

namespace SquareWar.Background
{
    public class CloudGenerator : MonoBehaviour
    {
        [Header("プレファブ設定")]
        [SerializeField] private GameObject cloudPrefab;
        [SerializeField] private Sprite[] cloudSprites;

        [Header("スポーン設定")]
        [SerializeField] private float spawnIntervalMin = 0.2f;
        [SerializeField] private float spawnIntervalMax = 0.8f;
        [SerializeField] private float spawnY = 12f; // カメラの視界外から出現させて不自然なポップインを防ぐため
        [SerializeField] private float spawnXMin = -8f;
        [SerializeField] private float spawnXMax = 8f;

        [Header("雲の外観")]
        [SerializeField] private float minScale = 2f;
        [SerializeField] private float maxScale = 6f;
        [SerializeField] private float startAlphaMin = 0.1f;
        [SerializeField] private float startAlphaMax = 0.4f;

        [Header("移動設定")]
        [SerializeField] private float minSpeed = 5f;
        [SerializeField] private float maxSpeed = 15f; 
        [SerializeField] private float minFade = 0.1f;
        [SerializeField] private float maxFade = 0.8f;

        private float timer;
        private float nextSpawnTime;

        void Start()
        {
            SetNextSpawnTime();
        }

        void Update()
        {
            timer += Time.deltaTime;
            if (timer >= nextSpawnTime)
            {
                SpawnCloud();
                timer = 0f;
                SetNextSpawnTime();
            }
        }

        void SetNextSpawnTime()
        {
            nextSpawnTime = Random.Range(spawnIntervalMin, spawnIntervalMax);
        }

        void SpawnCloud()
        {
            if (cloudPrefab == null) return;

            float x = Random.Range(spawnXMin, spawnXMax);
            Vector3 spawnPos = new Vector3(x, spawnY, 10f); // 2D描画でのソート順を保証し、前景のオブジェクトに干渉しないようZ深度を確保する

            cloudPrefab.GetComponent<SpriteRenderer>().sprite = cloudSprites[Random.Range(0, cloudSprites.Length)];
            GameObject cloud = Instantiate(cloudPrefab, spawnPos, Quaternion.identity);
            
            // Hierarchyの肥大化を防ぎ、シーン全体のオブジェクト管理を容易にする
            cloud.transform.SetParent(transform);

            // 同一のSprite素材でもアスペクト比にランダムな揺らぎを与えることで、限られたリソースで多様な形状の雲を表現する
            float baseScale = Random.Range(minScale, maxScale);
            float stretchX = Random.Range(0.8f, 1.5f);
            float stretchY = Random.Range(0.8f, 1.2f);
            cloud.transform.localScale = new Vector3(baseScale * stretchX, baseScale * stretchY, 1f);

            CloudMover mover = cloud.GetComponent<CloudMover>();
            if (mover == null) mover = cloud.AddComponent<CloudMover>();
            
            float speed = Random.Range(minSpeed, maxSpeed);
            float fade = Random.Range(minFade, maxFade);

            // 疑似的なパララックス効果や疾走感を演出するため、速度をランダム化して動きの単調さを回避する
            mover.Setup(speed, fade);

            SpriteRenderer sr = cloud.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                Color c = sr.color;
                c.a = Random.Range(startAlphaMin, startAlphaMax);
                sr.color = c;
                
                sr.sortingOrder = -10; // 確実に他のキャラクターやエフェクトの背面に描画されるようにする
            }
        }
    }
}
