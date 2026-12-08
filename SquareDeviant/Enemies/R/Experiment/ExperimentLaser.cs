using UnityEngine;
using Cysharp.Threading.Tasks;

public class ExperimentLaser : MonoBehaviour
{
    private LineRenderer _lineRenderer;
    private EnemyStatus _sourceStatus;

    public bool isWarning = true;

    [Header("レーザー設定")]
    public float damageInterval = 0.5f;
    public float laserLength = 50f;

    // 弾やエフェクトはExperimentControllerから渡す用
    private GameObject bulletPrefab;
    private float bulletSpawnInterval = 0.5f;
    private float splashSpeed = 8f;

    private GameObject startEffectPrefab;
    private EffectDataSO hitEffectPrefab;

    private Transform _startEffectInstance;
    private float _damageTimer = 0f;
    private float _bulletSpawnTimer = 0f;
    private ContactFilter2D _filter;

    public void Initialize(
        EnemyStatus status,
        GameObject bullet,
        EffectDataSO hitEff,
        GameObject startEff,
        float spawnInterval,
        float speed)
    {
        _sourceStatus = status;
        bulletPrefab = bullet;
        hitEffectPrefab = hitEff;
        startEffectPrefab = startEff;
        bulletSpawnInterval = spawnInterval;
        splashSpeed = speed;

        _lineRenderer = GetComponent<LineRenderer>();
        if (_lineRenderer != null)
        {
            // 警告時は半透明にする等のための初期設定
            _lineRenderer.positionCount = 2;
            _lineRenderer.useWorldSpace = true;
        }

        _filter = new ContactFilter2D();
        _filter.SetLayerMask(LayerMask.GetMask("Player", "EdgeWall", "Barrier", "Default"));
        _filter.useTriggers = false;

        if (startEffectPrefab != null)
        {
            var eff = Instantiate(startEffectPrefab, transform.position, Quaternion.identity, transform);
            _startEffectInstance = eff.transform;
            // 警告中は見せないようにするため
            _startEffectInstance.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_startEffectInstance != null)
        {
            Destroy(_startEffectInstance.gameObject);
        }
    }

    private void Update()
    {
        _damageTimer -= Time.deltaTime;
        _bulletSpawnTimer -= Time.deltaTime;

        Vector2 origin = transform.position;
        // レーザーの照射向きが逆に対応するため -transform.up に変更
        Vector2 dir = -transform.up;

        RaycastHit2D hit = default;

        RaycastHit2D[] allHits = Physics2D.RaycastAll(origin, dir, laserLength, _filter.layerMask);

        if (_lineRenderer != null) _lineRenderer.SetPosition(0, origin);

        if (_startEffectInstance != null)
        {
            _startEffectInstance.position = origin;
            _startEffectInstance.up = dir;
            if (isWarning && _startEffectInstance.gameObject.activeSelf)
                _startEffectInstance.gameObject.SetActive(false);
            else if (!isWarning && !_startEffectInstance.gameObject.activeSelf)
                _startEffectInstance.gameObject.SetActive(true);
        }

        // 自身や子オブジェクトを無視して有効なヒットを見つけるため
        foreach (var h in allHits)
        {
            if (h.collider != null && !h.collider.transform.IsChildOf(this.transform.root)) // .rootにして大元(Experiment)の子を全て無視するため
            {
                hit = h;
                break; // 最初に見つかった有効な壁/プレイヤーを終点とするため
            }
        }

        Vector2 endPoint = hit.collider != null ? hit.point : origin + dir * laserLength;
        if (_lineRenderer != null) _lineRenderer.SetPosition(1, endPoint);

        if (hit.collider != null)
        {
            // 警告中は当たり判定を行わないため
            if (isWarning) return;

            if (hit.collider.CompareTag("Player"))
            {
                if (_damageTimer <= 0f)
                {
                    var damageable = hit.collider.GetComponentInParent<CharacterStatus>();
                    if (damageable != null && _sourceStatus != null)
                    {
                        damageable.TakeDamage(_sourceStatus.Data.attackPower);
                        _damageTimer = damageInterval;
                    }
                }
            }
            else if (!hit.collider.CompareTag("PlayerBullet") && !hit.collider.CompareTag("EnemyBullet"))
            {
                if (_bulletSpawnTimer <= 0f && bulletPrefab != null && _sourceStatus != null)
                {
                    // // 発射移動角度をランダムにして、壁から出る弾を一つずつだけ連続で出す
                    // float randomAngle = Random.Range(-60f, 60f); // 法線から±60度をランダムに


                    if (hitEffectPrefab != null)
                    {
                        EffectManager.Instance?.PlayEffect(hitEffectPrefab, endPoint);
                    }

                    _bulletSpawnTimer = bulletSpawnInterval;
                }
            }
        }
    }

    public void SetColor(Color color)
    {
        if (_lineRenderer != null)
        {
            Color start = color;
            Color end = color;
            start.a = _lineRenderer.startColor.a;
            end.a = _lineRenderer.endColor.a;
            _lineRenderer.startColor = start;
            _lineRenderer.endColor = end;
        }
    }

    public void SetAlpha(float alpha)
    {
        if (_lineRenderer != null)
        {
            Color start = _lineRenderer.startColor;
            Color end = _lineRenderer.endColor;
            start.a = alpha;
            end.a = alpha;
            _lineRenderer.startColor = start;
            _lineRenderer.endColor = end;
        }

        if (_startEffectInstance != null)
        {
            var renderers = _startEffectInstance.GetComponentsInChildren<SpriteRenderer>();
            foreach (var sr in renderers)
            {
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }
        }
    }
}
