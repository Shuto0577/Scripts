using UnityEngine;
using Cysharp.Threading.Tasks;

public class ExtraCharacter : MonoBehaviour
{
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private float moveSpeed = 5.0f;
    [SerializeField] private float fireInterval = 0.5f;

    private Rigidbody2D _rb;
    private float _timer;
    private Vector2 _moveDir;

    private float _minX, _maxX, _minY, _maxY;
    private bool _isLeaving = false;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    private Sprite[] _bulletSprites;

    public void Initialize(float minX, float maxX, float minY, float maxY, Sprite[] bulletSprites)
    {
        _minX = minX; _maxX = maxX; _minY = minY; _maxY = maxY;
        _bulletSprites = bulletSprites;
        SetNewTargetPos();
    }

    void Update()
    {
        if (_isLeaving) return;

        _timer += Time.deltaTime;
        if (_timer >= fireInterval)
        {
            _timer = 0f;
            Fire();
        }
    }

    public void SetSprite(Sprite sprite)
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.sprite = sprite;
    }

    void FixedUpdate()
    {
        if (_rb == null) return;

        if (!_isLeaving)
        {
            if (Vector2.Distance(_rb.position, _targetPos) < 1.0f)
            {
                SetNewTargetPos();
            }
        }

        _rb.linearVelocity = _moveDir * moveSpeed;

        if (!_isLeaving)
        {
            Vector2 pos = _rb.position;
            Vector2 clampedPos = pos;
            bool hit = false;

            if (pos.x < _minX) { clampedPos.x = _minX + 0.1f; hit = true; }
            else if (pos.x > _maxX) { clampedPos.x = _maxX - 0.1f; hit = true; }

            if (pos.y < _minY) { clampedPos.y = _minY + 0.1f; hit = true; }
            else if (pos.y > _maxY) { clampedPos.y = _maxY - 0.1f; hit = true; }

            if (hit)
            {
                _rb.position = clampedPos;
                SetNewTargetPos();
            }
        }
    }

    private Vector2 _targetPos;

    private void SetNewTargetPos()
    {
        if (_isLeaving) return;

        _targetPos = new Vector2(
            Random.Range(_minX + 1f, _maxX - 1f),
            Random.Range(_minY + 1f, _maxY - 1f)
        );
        _moveDir = (_targetPos - (Vector2)transform.position).normalized;
    }

    private void Fire()
    {
        if (bulletPrefab != null)
        {
            GameObject bullet = ObjectPoolManager.Instance.GetObject(bulletPrefab, transform.position, Quaternion.identity);

            var b = bullet.GetComponent<BulletBase>();
            if (b != null)
            {
                Vector2 randomDir = Random.insideUnitCircle.normalized;
                b.Initialize(randomDir, 10f, 0);
                b.useGravity = false;
                b.useReflection = true;
                b.ApplyPhysicsSetting();

                if (_bulletSprites != null && _bulletSprites.Length > 0)
                {
                    var sr = b.GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        sr.sprite = _bulletSprites[Random.Range(0, _bulletSprites.Length)];
                    }
                }
            }

            CleanerController controller = FindFirstObjectByType<CleanerController>();
            if (controller != null)
            {
                controller.RegisterVacuumBullet(bullet);
            }
        }
    }

    public void LeaveScreen()
    {
        _isLeaving = true;
        Vector2 pos = transform.position;
        float dLeft = Mathf.Abs(pos.x - _minX);
        float dRight = Mathf.Abs(pos.x - _maxX);
        float dBottom = Mathf.Abs(pos.y - _minY);
        float dTop = Mathf.Abs(pos.y - _maxY);

        float min = Mathf.Min(dLeft, dRight, dBottom, dTop);

        if (min == dLeft) _moveDir = Vector2.left;
        else if (min == dRight) _moveDir = Vector2.right;
        else if (min == dBottom) _moveDir = Vector2.down;
        else _moveDir = Vector2.up;

        Destroy(gameObject, 2.0f);
    }
}
