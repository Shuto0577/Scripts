using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(Rigidbody2D))]
public class CleanerBug : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 8.0f;
    [SerializeField] private float changeDirectionInterval = 0.5f;
    [SerializeField] private GameObject deathEffect;
    [SerializeField] private AudioClip bugLoopSE;

    private Rigidbody2D _rb;
    private float _timer;
    private Vector2 _moveDir;
    private AudioSource _audioSource;

    // 画面端 (簡易的に自動取得も入れる)
    private float minScreenX;
    private float maxScreenX;
    private float minScreenY;
    private float maxScreenY;

    private enum BugState
    {
        Entry,
        Wait,
        Wander
    }

    private BugState _state = BugState.Entry;
    private Vector2 _entryTarget;
    private float _waitTimer;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();

        _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = true;
        _audioSource.spatialBlend = 0f;
    }

    void Start()
    {
        if (bugLoopSE != null)
        {
            _audioSource.clip = bugLoopSE;
            _audioSource.Play();
        }

        if (Camera.main != null)
        {
            float z = -Camera.main.transform.position.z;
            float marginRatioX = 1f / 3.5f;

            Vector3 leftBottom = Camera.main.ViewportToWorldPoint(new Vector3(marginRatioX, 0f, z));
            Vector3 rightTop = Camera.main.ViewportToWorldPoint(new Vector3(1f - marginRatioX, 1f, z));

            minScreenX = leftBottom.x;
            maxScreenX = rightTop.x;
            minScreenY = leftBottom.y;
            maxScreenY = rightTop.y;
        }

        Vector2 center = new Vector2((minScreenX + maxScreenX) / 2, (minScreenY + maxScreenY) / 2);
        Vector2 dirToCenter = (center - (Vector2)transform.position).normalized;

        _entryTarget = (Vector2)transform.position + dirToCenter * 3.0f;
        ChangeDirection();
    }

    void Update()
    {
        if (_state == BugState.Wander)
        {
            _timer += Time.deltaTime;
            if (_timer >= changeDirectionInterval)
            {
                _timer = 0f;
                ChangeDirection();
            }
        }
        else if (_state == BugState.Wait)
        {
            _waitTimer += Time.deltaTime;
            if (_waitTimer >= 0.5f)
            {
                _state = BugState.Wander;
                ChangeDirection();
            }
        }
    }

    void FixedUpdate()
    {
        if (_rb == null) return;

        if (_state == BugState.Entry)
        {
            Vector2 currentPos = _rb.position;
            Vector2 dir = (_entryTarget - currentPos).normalized;
            float dist = Vector2.Distance(currentPos, _entryTarget);

            if (dist < 0.1f)
            {
                _state = BugState.Wait;
                _rb.linearVelocity = Vector2.zero;
            }
            else
            {
                _rb.linearVelocity = dir * (moveSpeed * 0.5f);
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, angle - 90f);
            }
        }
        else if (_state == BugState.Wait)
        {
            _rb.linearVelocity = Vector2.zero;
        }
        else if (_state == BugState.Wander)
        {
            Vector2 nextPos = _rb.position + _moveDir * moveSpeed * Time.fixedDeltaTime;

            if (nextPos.x < minScreenX) { nextPos.x = minScreenX; _moveDir.x *= -1; }
            if (nextPos.x > maxScreenX) { nextPos.x = maxScreenX; _moveDir.x *= -1; }
            if (nextPos.y < minScreenY) { nextPos.y = minScreenY; _moveDir.y *= -1; }
            if (nextPos.y > maxScreenY) { nextPos.y = maxScreenY; _moveDir.y *= -1; }

            _rb.MovePosition(nextPos);

            if (_moveDir != Vector2.zero)
            {
                float angle = Mathf.Atan2(_moveDir.y, _moveDir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, angle - 90f);
            }
        }
    }

    private void ChangeDirection()
    {
        _moveDir = Random.insideUnitCircle.normalized;
    }

    public void Vanish()
    {
        if (deathEffect != null)
        {
            Instantiate(deathEffect, transform.position, Quaternion.identity);
        }

        if (_audioSource != null) _audioSource.Stop();

        Destroy(gameObject);
    }
}
