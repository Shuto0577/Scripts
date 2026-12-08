using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class RS_BaseState : S_EnemyState
{
    protected RecursiveSquareController _rs;

    public RS_BaseState(RecursiveSquareController controller) : base(controller)
    {
        _rs = controller;
    }
}

public class RS_MoveState : RS_BaseState
{
    private float _squareTimer;
    private int _squareStep = 0;
    private const float SideDuration = 1f;  // カクカク感を出すため1辺の移動時間を短くする
    private const float SquareSpeed = 4.0f;

    private float _fireTimer;
    private float _fireInterval;

    private static readonly Vector2[] SquareDirs = {
        Vector2.right,
        Vector2.up,
        Vector2.left,
        Vector2.down,
    };

    public RS_MoveState(RecursiveSquareController controller) : base(controller) { }

    public override void Enter()
    {
        _squareTimer = 0f;
        _squareStep = 0;
        _fireInterval = _rs.fireInterval;
    }

    public override void FixedUpdate()
    {
        if (_rs.target == null) return;

        float dt = Time.fixedDeltaTime;

        _squareTimer += dt;
        if (_squareTimer >= SideDuration)
        {
            _squareTimer -= SideDuration;
            _squareStep = (_squareStep + 1) % 4;
        }

        Vector2 squareVel = SquareDirs[_squareStep] * SquareSpeed;

        Vector2 targetPos = _rs.target.position;
        Vector2 currentPos = _rs.Rb.position;
        Vector2 toTarget = targetPos - currentPos;
        float dist = toTarget.magnitude;
        float desiredDist = 4.0f;

        Vector2 trackVel = Vector2.zero;
        if (dist > desiredDist + 1.0f)
            trackVel = toTarget.normalized * (_rs.Status.Data.moveSpeed);
        else if (dist < desiredDist - 1.0f)
            trackVel = -toTarget.normalized * (_rs.Status.Data.moveSpeed);

        _rs.Rb.linearVelocity = squareVel + trackVel;

        if (_rs.IsS1Available())
        {
            _rs.UseS1();
            _rs.ChangeState(new RS_HilbertState(_rs));
            return;
        }
        if (_rs.IsS2Available())
        {
            _rs.UseS2();
            _rs.ChangeState(new RS_GridBeamState(_rs));
            return;
        }

        _fireTimer += dt;
        if (_fireTimer >= _fireInterval)
        {
            _fireTimer = 0f;
            _rs.ChangeState(new RS_NormalAttackState(_rs));
        }
    }
}

public class RS_NormalAttackState : RS_BaseState
{
    public RS_NormalAttackState(RecursiveSquareController controller) : base(controller) { }

    public override void Enter()
    {
        _rs.Rb.linearVelocity = Vector2.zero;

        if (_rs.CurrentPhase >= 2)
        {
            if (Random.value > 0.5f) PerformN1Attack().Forget();
            else PerformN2Attack().Forget();
        }
        else
        {
            PerformN1Attack().Forget();
        }
    }

    private async UniTaskVoid PerformN1Attack()
    {
        Vector2 dir = (_rs.target.position - _rs.transform.position).normalized;
        if (_rs.gliderProjectilePrefab != null)
        {
            GameObject obj = ObjectPoolManager.Instance.GetObject(_rs.gliderProjectilePrefab, _rs.transform.position, Quaternion.identity);
            var glider = obj.GetComponent<GliderProjectile>();

            if (glider != null)
            {
                // 全5種からランダムにタイプを選択
                var type = (GliderProjectile.GliderType)Random.Range(0, 4);

                glider.Initialize(dir, _rs.Status.AdjustedAttackPower, type);
            }
        }
        await UniTask.Delay(1000);
        _rs.ChangeState(new RS_MoveState(_rs));
    }

    private async UniTaskVoid PerformN2Attack()
    {
        int order = _rs.dragonCurveOrder;
        float speed = 10f;
        float segmentLength = 2.0f;

        Vector2[] dirs = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

        foreach (var dir in dirs)
        {
            ObjectPoolManager.Instance.GetObject(_rs.dragonBulletPrefab, _rs.transform.position, Quaternion.identity)
               .GetComponent<DragonCurveBullet>()?.InitializeDragon(dir, speed, _rs.Status.AdjustedAttackPower, order, segmentLength);
        }
        await UniTask.Delay(1000);
        _rs.ChangeState(new RS_MoveState(_rs));
    }
}

public class RS_HilbertState : RS_BaseState
{
    private List<Vector2> _pathPoints;
    private int _currentPointIndex;
    private float _dashSpeed = 30f;
    private bool _isDashing;

    public RS_HilbertState(RecursiveSquareController controller) : base(controller) { }

    public override void Enter()
    {
        int order = Random.Range(2, _rs.hilbertCurveOrder + 1);
        _pathPoints = GenerateHilbertCurve(order);
        _currentPointIndex = 0;

        RunDashSequence().Forget();
    }

    private async UniTaskVoid RunDashSequence()
    {
        if (_pathPoints.Count > 0)
        {
            Vector2 start = _pathPoints[0];
            float timeToStart = 1.0f;
            float t = 0f;
            Vector2 initialPos = _rs.transform.position;

            while (t < timeToStart)
            {
                t += Time.deltaTime;
                _rs.Rb.MovePosition(Vector2.Lerp(initialPos, start, t / timeToStart));
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }
        }
        _rs.Rb.linearVelocity = Vector2.zero;

        GameObject previewLineObj = new GameObject("HilbertPreviewLine");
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

        if (previewLineObj != null)
        {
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
        }

        _rs.SetWeaponActive(true, _rs.Status.AdjustedAttackPower);
        _rs.IgnorePlayerCollision(true);
        while (_currentPointIndex < _pathPoints.Count)
        {
            Vector2 target = _pathPoints[_currentPointIndex];
            Vector2 current = _rs.transform.position;
            Vector2 dir = (target - current).normalized;
            float dist = Vector2.Distance(target, current);

            if (dist < 0.5f)
            {
                _currentPointIndex++;
            }
            else
            {
                _rs.Rb.linearVelocity = dir * _dashSpeed;
            }
            await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
        }

        _rs.Rb.linearVelocity = Vector2.zero;
        _rs.SetWeaponActive(false, 0);
        _rs.IgnorePlayerCollision(false);
        _rs.ChangeState(new RS_MoveState(_rs));
    }

    private List<Vector2> GenerateHilbertCurve(int order)
    {
        List<Vector2> points = new List<Vector2>();
        int N = 1 << order;
        int nPoints = N * N;

        for (int d = 0; d < nPoints; d++)
        {
            Vector2 p = Hilbert2D(N, d);
            float x = Mathf.Lerp(_rs.minScreenX, _rs.maxScreenX, p.x / (N - 1));
            float y = Mathf.Lerp(_rs.minScreenY, _rs.maxScreenY, p.y / (N - 1));
            points.Add(new Vector2(x, y));
        }
        return points;
    }

    private Vector2 Hilbert2D(int N, int d)
    {
        int rx, ry, s, t = d;
        int x = 0;
        int y = 0;

        for (s = 1; s < N; s *= 2)
        {
            rx = 1 & (t / 2);
            ry = 1 & (t ^ rx);
            Rot(s, ref x, ref y, rx, ry);
            x += s * rx;
            y += s * ry;
            t /= 4;
        }
        return new Vector2(x, y);
    }

    private void Rot(int n, ref int x, ref int y, int rx, int ry)
    {
        if (ry == 0)
        {
            if (rx == 1)
            {
                x = n - 1 - x;
                y = n - 1 - y;
            }
            int temp = x;
            x = y;
            y = temp;
        }
    }
}

public class RS_GridBeamState : RS_BaseState
{
    public RS_GridBeamState(RecursiveSquareController controller) : base(controller) { }

    public override void Enter()
    {
        RunGridBeamSequence().Forget();
    }

    private async UniTaskVoid RunGridBeamSequence()
    {
        _rs.Rb.linearVelocity = Vector2.zero;

        float angleOffset = Random.Range(0f, 90f);
        int lines = 5;
        float spacing = 3.0f;
        float width = 1.0f;

        Vector2 center = Vector2.zero;

        Vector2 right = new Vector2(Mathf.Cos(angleOffset * Mathf.Deg2Rad), Mathf.Sin(angleOffset * Mathf.Deg2Rad));
        Vector2 up = new Vector2(-Mathf.Sin(angleOffset * Mathf.Deg2Rad), Mathf.Cos(angleOffset * Mathf.Deg2Rad));

        for (int i = -lines / 2; i <= lines / 2; i++)
        {
            Vector2 pos = center + up * (i * spacing);
            Vector2 start = pos - right * 15f;
            Vector2 end = pos + right * 15f;
            SpawnBeam(start, end, width);
            await UniTask.Delay(100);
        }

        for (int i = -lines / 2; i <= lines / 2; i++)
        {
            Vector2 pos = center + right * (i * spacing);
            Vector2 start = pos - up * 15f;
            Vector2 end = pos + up * 15f;
            SpawnBeam(start, end, width);
        }

        await UniTask.Delay(2000);

        _rs.ChangeState(new RS_MoveState(_rs));
    }

    private void SpawnBeam(Vector2 start, Vector2 end, float width)
    {
        if (_rs.gridBeamPrefab != null)
        {
            GameObject prefab = _rs.gridBeamPrefab != null ? _rs.gridBeamPrefab : _rs.lifeCellBulletPrefab;

            GameObject obj = ObjectPoolManager.Instance.GetObject(prefab, Vector3.zero, Quaternion.identity);
            var beam = obj.GetComponent<SacredBeam>();
            if (beam != null)
            {
                beam.Setup(start, end, width, _rs.Status.AdjustedAttackPower, _rs.Status);
            }
        }
    }
}
