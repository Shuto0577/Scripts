using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;

public class RT_BaseState : S_EnemyState
{
    protected RecursiveTriangleController _rt;

    public RT_BaseState(RecursiveTriangleController controller) : base(controller)
    {
        _rt = controller;
    }
}

public class RT_MoveState : RT_BaseState
{
    private Vector2 _baseDir;
    private float _changeDirTimer;

    private Vector2 _triDir;
    private float _triTimer;
    private const float TriSideDuration = 0.8f;
    private const float TriSpeed = 3.0f;
    private const float BaseSpeed = 1.5f;
    private const float ChangeDirInterval = 4.0f;

    private float _attackTimer;
    private float _attackInterval = 4.0f;

    public RT_MoveState(RecursiveTriangleController controller) : base(controller) { }

    public override void Enter()
    {
        _changeDirTimer = 0f;
        _triTimer = 0f;
        _attackTimer = 0f;

        ChangeBaseDirection();

        _triDir = Vector2.up;
    }

    public override void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        _changeDirTimer += dt;
        if (_changeDirTimer >= ChangeDirInterval)
        {
            ChangeBaseDirection();
        }

        _triTimer += dt;
        if (_triTimer >= TriSideDuration)
        {
            _triTimer -= TriSideDuration;
            _triDir = Quaternion.Euler(0, 0, 120f) * _triDir;
        }

        if (CheckOutOfBounds())
        {
            Vector2 toCenter = (Vector2.zero - _rt.Rb.position).normalized;
            _baseDir = toCenter;
            _changeDirTimer = 0f;
        }

        Vector2 velocity = _baseDir * BaseSpeed + _triDir * TriSpeed;
        _rt.Rb.linearVelocity = velocity;

        _attackTimer += dt;
        if (_attackTimer >= _attackInterval)
        {
            _attackTimer = 0f;
            _rt.ChangeState(new RT_NormalAttackState(_rt));
        }

        if (_rt.IsS1Available())
        {
            _rt.UseS1();
            _rt.ChangeState(new RT_KochState(_rt));
            return;
        }
        if (_rt.IsS2Available())
        {
            _rt.UseS2();
            _rt.ChangeState(new RT_DelaunayState(_rt));
            return;
        }
    }

    private void ChangeBaseDirection()
    {
        _changeDirTimer = 0f;
        float angle = Random.Range(0f, 360f);
        _baseDir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
    }

    private bool CheckOutOfBounds()
    {
        float x = _rt.transform.position.x;
        float y = _rt.transform.position.y;
        float limitX = 8f;
        float limitY = 4.5f;
        return Mathf.Abs(x) > limitX || Mathf.Abs(y) > limitY;
    }
}

public class RT_NormalAttackState : RT_BaseState
{
    public RT_NormalAttackState(RecursiveTriangleController controller) : base(controller) { }

    public override void Enter()
    {
        _rt.Rb.linearVelocity = Vector2.zero;

        if (_rt.CurrentPhase >= 2)
        {
            if (Random.value > 0.5f) PerformN1Attack().Forget();
            else PerformN2Attack().Forget();
        }
        else
        {
            PerformN1Attack().Forget();
        }
    }

    private async UniTask PerformN1Attack()
    {
        if (_rt.gasketBombPrefab != null)
        {
            GameObject obj = Object.Instantiate(_rt.gasketBombPrefab, _rt.transform.position, Quaternion.identity);
            var bomb = obj.GetComponent<GasketBomb>();

            if (bomb != null)
            {
                bomb.Initialize(
                    _rt.maxRecursiveDepth,
                    _rt.Status.AdjustedAttackPower,
                    _rt.gasketBombPrefab,
                    Vector2.zero
                );
            }
        }
        await UniTask.Delay(500);
        _rt.ChangeState(new RT_MoveState(_rt));
    }

    private async UniTask PerformN2Attack()
    {
        float rotationDuration = 1.0f;
        float t = 0f;
        float startAngle = _rt.transform.eulerAngles.z;
        float targetAngle = startAngle + 360f * 2 + Random.Range(0f, 360f);

        while (t < rotationDuration)
        {
            t += Time.deltaTime;
            float angle = Mathf.Lerp(startAngle, targetAngle, t / rotationDuration);
            _rt.transform.rotation = Quaternion.Euler(0, 0, angle);
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
        }

        float currentZ = _rt.transform.eulerAngles.z;

        for (int i = 0; i < 3; i++)
        {
            float angle = currentZ + (i * 120f) + 90f;

            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            Vector2 spawnPos = (Vector2)_rt.transform.position + dir * 1.0f; // 少し外側から出す

            SpawnLaser(spawnPos, dir);
        }

        await UniTask.Delay(1000);
        _rt.ChangeState(new RT_MoveState(_rt));
    }

    private void SpawnLaser(Vector2 pos, Vector2 dir)
    {
        if (_rt.laserBeamPrefab != null)
        {
            GameObject obj = ObjectPoolManager.Instance.GetObject(_rt.laserBeamPrefab, Vector3.zero, Quaternion.identity);
            var beam = obj.GetComponent<SacredBeam>();
            if (beam != null)
            {
                float range = 30f;
                float width = 1.0f;
                beam.Setup(pos, pos + dir * range, width, _rt.Status.AdjustedAttackPower, _rt.Status);
            }
        }
    }
}

public class RT_DelaunayState : RT_BaseState
{
    public RT_DelaunayState(RecursiveTriangleController controller) : base(controller) { }

    public override void Enter()
    {
        RunDelaunaySequence().Forget();
    }

    private async UniTaskVoid RunDelaunaySequence()
    {
        _rt.Rb.linearVelocity = Vector2.zero;

        int pointCount = 10;
        List<Vector2> points = new List<Vector2>();

        points.Add(_rt.transform.position);
        if (_rt.target != null) points.Add(_rt.target.position);

        for (int i = 0; i < pointCount; i++)
        {
            float x = Random.Range(_rt.minScreenX, _rt.maxScreenX);
            float y = Random.Range(_rt.minScreenY, _rt.maxScreenY);
            points.Add(new Vector2(x, y));
        }

        HashSet<string> edges = new HashSet<string>();
        List<Vector2Int> edgeIndices = new List<Vector2Int>();

        for (int i = 0; i < points.Count; i++)
        {
            for (int j = i + 1; j < points.Count; j++)
            {
                for (int k = j + 1; k < points.Count; k++)
                {
                    if (IsDelaunay(points, i, j, k))
                    {
                        AddEdge(i, j, edges, edgeIndices);
                        AddEdge(j, k, edges, edgeIndices);
                        AddEdge(k, i, edges, edgeIndices);
                    }
                }
            }
        }

        if (_rt.delaunayNodePrefab != null)
        {
            foreach (var p in points)
            {
                Object.Instantiate(_rt.delaunayNodePrefab, p, Quaternion.identity);
            }
        }

        foreach (var edge in edgeIndices)
        {
            Vector2 start = points[edge.x];
            Vector2 end = points[edge.y];

            SpawnBeam(start, end);
            await UniTask.Delay(50);
        }

        await UniTask.Delay(2000);

        _rt.ChangeState(new RT_MoveState(_rt));
    }

    private bool IsDelaunay(List<Vector2> points, int i, int j, int k)
    {
        Vector2 p1 = points[i];
        Vector2 p2 = points[j];
        Vector2 p3 = points[k];

        Vector2 center;
        float rSq;
        if (!GetCircumcircle(p1, p2, p3, out center, out rSq)) return false;

        for (int m = 0; m < points.Count; m++)
        {
            if (m == i || m == j || m == k) continue;

            float distSq = (points[m] - center).sqrMagnitude;
            if (distSq < rSq - 0.0001f)
            {
                return false;
            }
        }
        return true;
    }

    private bool GetCircumcircle(Vector2 p1, Vector2 p2, Vector2 p3, out Vector2 center, out float rSq)
    {
        center = Vector2.zero;
        rSq = 0f;

        float D = 2 * (p1.x * (p2.y - p3.y) + p2.x * (p3.y - p1.y) + p3.x * (p1.y - p2.y));
        if (Mathf.Abs(D) < 0.0001f) return false;

        float Ux = ((p1.x * p1.x + p1.y * p1.y) * (p2.y - p3.y) + (p2.x * p2.x + p2.y * p2.y) * (p3.y - p1.y) + (p3.x * p3.x + p3.y * p3.y) * (p1.y - p2.y)) / D;
        float Uy = ((p1.x * p1.x + p1.y * p1.y) * (p3.x - p2.x) + (p2.x * p2.x + p2.y * p2.y) * (p1.x - p3.x) + (p3.x * p3.x + p3.y * p3.y) * (p2.x - p1.x)) / D;

        center = new Vector2(Ux, Uy);
        rSq = (center - p1).sqrMagnitude;
        return true;
    }

    private void AddEdge(int a, int b, HashSet<string> edgeSet, List<Vector2Int> edgeList)
    {
        int min = Mathf.Min(a, b);
        int max = Mathf.Max(a, b);
        string key = $"{min}-{max}";

        if (!edgeSet.Contains(key))
        {
            edgeSet.Add(key);
            edgeList.Add(new Vector2Int(min, max));
        }
    }

    private void SpawnBeam(Vector2 start, Vector2 end)
    {
        if (_rt.laserBeamPrefab != null)
        {
            GameObject obj = ObjectPoolManager.Instance.GetObject(_rt.laserBeamPrefab, Vector3.zero, Quaternion.identity);
            var beam = obj.GetComponent<SacredBeam>();
            if (beam != null)
            {
                float width = 0.5f;
                beam.Setup(start, end, width, _rt.Status.AdjustedAttackPower, _rt.Status);
            }
        }
    }
}

public class RT_KochState : RT_BaseState
{
    private List<Vector2> _pathPoints;
    private int _currentPointIndex;
    private float _dashSpeed = 30f;

    private int _playerLayer;
    private int _enemyLayer;

    public RT_KochState(RecursiveTriangleController controller) : base(controller) { }

    public override void Enter()
    {
        int order = _rt.kochIteration;
        _pathPoints = GenerateKochSnowflake(order);
        _currentPointIndex = 0;

        _playerLayer = LayerMask.NameToLayer("Player");
        _enemyLayer = LayerMask.NameToLayer("Enemy");

        RunDashSequence().Forget();
    }

    private async UniTaskVoid RunDashSequence()
    {
        if (_pathPoints.Count > 0)
        {
            Vector2 start = _pathPoints[0];
            float timeToStart = 1.0f;
            float t = 0f;
            Vector2 initialPos = _rt.transform.position;

            while (t < timeToStart)
            {
                t += Time.deltaTime;
                _rt.Rb.MovePosition(Vector2.Lerp(initialPos, start, t / timeToStart));
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }
        }

        GameObject previewLineObj = new GameObject("KochPreviewLine");
        LineRenderer lr = previewLineObj.AddComponent<LineRenderer>();
        lr.positionCount = _pathPoints.Count;
        Vector3[] positions = new Vector3[_pathPoints.Count];
        for (int i = 0; i < _pathPoints.Count; i++) positions[i] = (Vector3)_pathPoints[i];

        lr.SetPositions(positions);
        lr.startWidth = 0.1f;
        lr.endWidth = 0.1f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = new Color(1, 0, 0, 0);
        lr.endColor = new Color(1, 0, 0, 0);

        float fadeTime = 1.0f;
        float tFade = 0f;
        while (tFade < fadeTime)
        {
            tFade += Time.deltaTime;
            float alpha = Mathf.Lerp(0f, 0.5f, tFade / fadeTime);
            lr.startColor = new Color(1, 0, 0, alpha);
            lr.endColor = new Color(1, 0, 0, alpha);
            await UniTask.Yield();
        }

        _rt.SetWeaponActive(true, _rt.Status.AdjustedAttackPower);
        if (_playerLayer != -1 && _enemyLayer != -1)
            Physics2D.IgnoreLayerCollision(_playerLayer, _enemyLayer, true);


        float fadeOutTime = 0.5f;
        float tFadeOut = 0f;
        while (tFadeOut < fadeOutTime)
        {
            tFadeOut += Time.deltaTime;
            float alpha = Mathf.Lerp(0.5f, 0f, tFadeOut / fadeOutTime);
            if (lr != null)
            {
                lr.startColor = new Color(1, 0, 0, alpha);
                lr.endColor = new Color(1, 0, 0, alpha);
            }
            await UniTask.Yield();
        }
        Object.Destroy(previewLineObj);

        while (_currentPointIndex < _pathPoints.Count)
        {
            Vector2 target = _pathPoints[_currentPointIndex];
            Vector2 current = _rt.transform.position;
            Vector2 dir = (target - current).normalized;
            float dist = Vector2.Distance(target, current);

            if (dist < 0.5f)
            {
                _currentPointIndex++;
            }
            else
            {
                _rt.Rb.linearVelocity = dir * _dashSpeed;
            }
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
        }

        _rt.Rb.linearVelocity = Vector2.zero;

        _rt.SetWeaponActive(false, 0);
        if (_playerLayer != -1 && _enemyLayer != -1)
            Physics2D.IgnoreLayerCollision(_playerLayer, _enemyLayer, false);

        _rt.ChangeState(new RT_MoveState(_rt));
    }

    private List<Vector2> GenerateKochSnowflake(int iterations)
    {
        List<Vector2> points = new List<Vector2>();

        float size = 6.0f;
        Vector2 center = Vector2.zero;

        Vector2 p1 = center + new Vector2(0, size);
        Vector2 p2 = center + new Vector2(size * Mathf.Cos(-30 * Mathf.Deg2Rad), size * Mathf.Sin(-30 * Mathf.Deg2Rad));
        Vector2 p3 = center + new Vector2(size * Mathf.Cos(210 * Mathf.Deg2Rad), size * Mathf.Sin(210 * Mathf.Deg2Rad));

        List<Vector2> currentSegment = new List<Vector2> { p1, p2, p3, p1 };

        for (int i = 0; i < iterations; i++)
        {
            List<Vector2> nextSegment = new List<Vector2>();
            for (int j = 0; j < currentSegment.Count - 1; j++)
            {
                Vector2 a = currentSegment[j];
                Vector2 b = currentSegment[j + 1];

                Vector2 v = b - a;
                Vector2 p_1_3 = a + v / 3.0f;
                Vector2 p_2_3 = a + v * 2.0f / 3.0f;

                // ベクトルabの左側へ正三角形を作るため
                Vector2 baseVec = p_2_3 - p_1_3;
                Vector2 heightDir = new Vector2(-baseVec.y, baseVec.x);
                Vector2 heightVec = heightDir * (Mathf.Sqrt(3.0f) / 2.0f);

                Vector2 midBase = (p_1_3 + p_2_3) / 2.0f;
                Vector2 tip = midBase + heightVec;

                nextSegment.Add(a);
                nextSegment.Add(p_1_3);
                nextSegment.Add(tip);
                nextSegment.Add(p_2_3);
            }
            nextSegment.Add(currentSegment[currentSegment.Count - 1]);
            currentSegment = nextSegment;
        }

        return currentSegment;
    }
}
