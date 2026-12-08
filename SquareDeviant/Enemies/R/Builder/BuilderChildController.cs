using UnityEngine;
using Cysharp.Threading.Tasks;

/// <summary>
/// Builder N3 の手下コントローラー。
/// 画面端からスポーンし、指定方向へ直進する。移動中にダメージエリアを設置。
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyStatus))]
public class BuilderChildController : S_EnemyBaseController
{
    [Header("移動設定")]
    public float moveSpeed = 4.5f;
    public Vector2 moveDirection = Vector2.right; // スポーン時に BuilderController から設定

    [Header("ダメージエリア設定")]
    [SerializeField] public GameObject damageAreaPrefab;
    [SerializeField] public float areaSpawnInterval = 0.35f;

    [Header("ビジュアル")]
    [SerializeField] private SpriteRenderer _bodySprite;

    private static AudioSource _sharedCasterAudioSource;
    public void StartBehavior()
    {
        ChangeState(new BChildMoveState(this));
    }

    public static void StartCasterSE(AudioClip clip)
    {
        if (clip == null) return;
        if (_sharedCasterAudioSource == null)
        {
            var go = new GameObject("BuilderChildCasterSE");
            _sharedCasterAudioSource = go.AddComponent<AudioSource>();
            _sharedCasterAudioSource.playOnAwake = false;
            _sharedCasterAudioSource.loop = true;
            _sharedCasterAudioSource.spatialBlend = 0f;
        }
        if (!_sharedCasterAudioSource.isPlaying)
        {
            _sharedCasterAudioSource.clip = clip;
            _sharedCasterAudioSource.Play();
        }
    }

    public static void StopCasterSE()
    {
        if (_sharedCasterAudioSource != null && _sharedCasterAudioSource.isPlaying)
        {
            _sharedCasterAudioSource.Stop();
        }
    }

    protected override void Awake()
    {
        base.Awake();
    }

    protected override void Start()
    {
        base.Start();
        if (_bodySprite == null) _bodySprite = GetComponent<SpriteRenderer>();
    }

    private void OnDeath()
    {
        ChangeState(new BChildDeadState(this));
    }

    public void SetColor(Color color)
    {
        if (_bodySprite != null) _bodySprite.color = color;
    }

    protected override void Update()
    {
        base.Update();
        float margin = 2f;
        Vector3 pos = transform.position;
        if (pos.x < minScreenX - margin || pos.x > maxScreenX + margin ||
            pos.y < minScreenY - margin || pos.y > maxScreenY + margin)
        {
            gameObject.SetActive(false);
        }
    }
}
