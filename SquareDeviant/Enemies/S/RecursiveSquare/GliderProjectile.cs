using UnityEngine;
using System.Collections.Generic;

public class GliderProjectile : MonoBehaviour
{
    public enum GliderType
    {
        Glider,
        LWSS,
        Train,
        Shifter
    }

    [Header("設定")]
    [SerializeField] private GameObject cellPrefab;
    [SerializeField] private float generationInterval = 0.1f;
    [SerializeField] private float cellSize = 0.4f;
    [SerializeField] private float maxLifeTime = 10f;

    private int damage = 10;
    private GliderType _currentType;
    
    // GC対策のためHashSetを使い回す
    private HashSet<Vector2Int> _liveCells = new HashSet<Vector2Int>();
    private HashSet<Vector2Int> _nextGenBuffer = new HashSet<Vector2Int>();
    private Dictionary<Vector2Int, int> _neighborCounts = new Dictionary<Vector2Int, int>(64);
    
    // オブジェクトプール対策として内部プールを使用する
    private List<LifeCellBullet> _activeBullets = new List<LifeCellBullet>(64);
    private Queue<LifeCellBullet> _bulletPool = new Queue<LifeCellBullet>(64);

    private float _timer;
    private float _totalLifeTimer;
    private bool _isInitialized = false;

    private float _shiftTimer = 0f;
    private float _shiftInterval = 0.4f;
    private int _shiftDir = 1;

    private readonly Vector2Int[] _patternGlider = new Vector2Int[] {
        new Vector2Int(1,0), new Vector2Int(2,1), new Vector2Int(0,2), new Vector2Int(1,2), new Vector2Int(2,2)
    };

    private readonly Vector2Int[] _patternLWSS = new Vector2Int[] {
        new Vector2Int(1,0), new Vector2Int(4,0),
        new Vector2Int(0,1),
        new Vector2Int(0,2), new Vector2Int(4,2),
        new Vector2Int(0,3), new Vector2Int(1,3), new Vector2Int(2,3), new Vector2Int(3,3)
    };

    public void Initialize(Vector2 direction, int damage, GliderType type)
    {
        this.damage = damage;
        this._currentType = type;
        
        _liveCells.Clear();
        _nextGenBuffer.Clear();
        _neighborCounts.Clear();
        
        ReturnAllBullets();

        float rotationOffset = 0f;

        switch (type)
        {
            case GliderType.Glider:
                AddPatternAt(Vector2Int.zero, _patternGlider);
                rotationOffset = 45f;
                break;
                
            case GliderType.LWSS:
            case GliderType.Shifter:
                AddPatternAt(Vector2Int.zero, _patternLWSS);
                rotationOffset = 0f;
                break;

            case GliderType.Train:
                AddPatternAt(new Vector2Int(0, 0), _patternLWSS);
                AddPatternAt(new Vector2Int(-6, 0), _patternLWSS);
                AddPatternAt(new Vector2Int(-12, 0), _patternLWSS);
                rotationOffset = 0f;
                break;
        }

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle + rotationOffset);

        _isInitialized = true;
        _timer = 0f;
        _totalLifeTimer = 0f;
        _shiftTimer = 0f;

        UpdateVisuals();
    }

    private void AddPatternAt(Vector2Int offset, Vector2Int[] pattern)
    {
        foreach (var p in pattern)
        {
            _liveCells.Add(offset + p);
        }
    }

    private void Update()
    {
        if (!_isInitialized) return;

        float dt = Time.deltaTime;
        _timer += dt;
        _totalLifeTimer += dt;

        if (_totalLifeTimer >= maxLifeTime)
        {
            CleanupAndDestroy();
            return;
        }

        if (_currentType == GliderType.Shifter)
        {
            _shiftTimer += dt;
            if (_shiftTimer >= _shiftInterval)
            {
                _shiftTimer = 0f;
                ApplyShift();
            }
        }

        if (_timer >= generationInterval)
        {
            _timer = 0f;
            Evolve();
            UpdateVisuals();
            CheckOutOfBounds();
        }
    }
    
    private void CleanupAndDestroy()
    {
        _isInitialized = false;
        ReturnAllBullets();
        
        // 実際にはObjectPoolから出されているはずなのでReleaseすべきだが、
        // ObjectPoolManager非依存であればDestroyだが、Poolから出ているならReturnが必要。
        ObjectPoolManager.Instance.Release(this.gameObject);
    }

    private void ApplyShift()
    {
        // 要素数が少ないためHashSetの書き換えは許容し、GC回避のためBufferを使用する
        _nextGenBuffer.Clear();
        int shiftAmount = 2 * _shiftDir;
        _shiftDir *= -1;

        foreach (var cell in _liveCells)
        {
            _nextGenBuffer.Add(new Vector2Int(cell.x, cell.y + shiftAmount));
        }
        
        var temp = _liveCells;
        _liveCells = _nextGenBuffer;
        _nextGenBuffer = temp;
    }

    private void Evolve()
    {
        _neighborCounts.Clear();
        
        foreach (var cell in _liveCells)
        {
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    if (x == 0 && y == 0) continue;
                    Vector2Int n = new Vector2Int(cell.x + x, cell.y + y);
                    
                    if (_neighborCounts.TryGetValue(n, out int count))
                    {
                        _neighborCounts[n] = count + 1;
                    }
                    else
                    {
                        _neighborCounts[n] = 1;
                    }
                }
            }
        }

        _nextGenBuffer.Clear();

        foreach (var kvp in _neighborCounts)
        {
            Vector2Int pos = kvp.Key;
            int count = kvp.Value;
            bool isAlive = _liveCells.Contains(pos);

            if (!isAlive && count == 3)
            {
                _nextGenBuffer.Add(pos);
            }
            else if (isAlive && (count == 2 || count == 3))
            {
                _nextGenBuffer.Add(pos);
            }
        }
        
        var temp = _liveCells;
        _liveCells = _nextGenBuffer;
        _nextGenBuffer = temp;
    }

    // 最適化のため、既存の弾を移動させ、不足分のみ生成、余剰分は非アクティブ化する
    private void UpdateVisuals()
    {
        int cellCount = _liveCells.Count;
        int activeCount = _activeBullets.Count;

        int index = 0;
        foreach (var cell in _liveCells)
        {
            Vector3 localPos = new Vector3(cell.x * cellSize, -cell.y * cellSize, 0);
            Vector3 targetPos = transform.position + (transform.rotation * localPos);

            LifeCellBullet bullet;

            if (index < activeCount)
            {
                bullet = _activeBullets[index];
                bullet.gameObject.SetActive(true);
            }
            else
            {
                if (_bulletPool.Count > 0)
                {
                    bullet = _bulletPool.Dequeue();
                    bullet.gameObject.SetActive(true);
                    _activeBullets.Add(bullet);
                }
                else
                {
                    // ここでは「内部管理」したいので、Global Poolから借りて、自分で保持する。
                    // しかしGlobal Poolの仕様上、Releaseすると他で使われる。
                    // => LifeCellBulletをGlider専用にするか、Global Poolから借りっぱなしにする。
                    
                    GameObject obj = ObjectPoolManager.Instance.GetObject(cellPrefab, targetPos, transform.rotation);
                    bullet = obj.GetComponent<LifeCellBullet>();
                    _activeBullets.Add(bullet);
                }
            }
            
            bullet.transform.position = targetPos;
            bullet.transform.rotation = transform.rotation;
            
            bullet.InitializeCell(0f, damage);

            index++;
        }

        for (int i = activeCount - 1; i >= index; i--)
        {
            var unusedBullet = _activeBullets[i];
            unusedBullet.gameObject.SetActive(false);
            _bulletPool.Enqueue(unusedBullet);
            _activeBullets.RemoveAt(i);
        }
    }
    
    private void ReturnAllBullets()
    {
        foreach (var b in _activeBullets)
        {
            if (b != null) ObjectPoolManager.Instance.Release(b.gameObject);
        }
        _activeBullets.Clear();
        
        foreach (var b in _bulletPool)
        {
            if (b != null) ObjectPoolManager.Instance.Release(b.gameObject);
        }
        _bulletPool.Clear();
    }

    private void CheckOutOfBounds()
    {
        if (_liveCells.Count == 0)
        {
            CleanupAndDestroy();
            return;
        }

        // 重いので時々やるか、あるいはGliderProjectile自体の位置（生成位置）からの距離で十分かも。

        long sumX = 0, sumY = 0;
        foreach (var c in _liveCells) { sumX += c.x; sumY += c.y; }
        
        Vector2Int avg = new Vector2Int((int)(sumX / _liveCells.Count), (int)(sumY / _liveCells.Count));
        Vector3 localPos = new Vector3(avg.x * cellSize, -avg.y * cellSize, 0);
        Vector3 worldPos = transform.position + (transform.rotation * localPos);
        
        if (worldPos.magnitude > 35f)
        {
            CleanupAndDestroy();
        }
    }

    private void OnDisable()
    {
        ReturnAllBullets();
    }
}
