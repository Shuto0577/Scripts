using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class RC_BaseState : S_EnemyState
{
    protected RecursiveCircleController _rc;

    public RC_BaseState(RecursiveCircleController controller) : base(controller)
    {
        _rc = controller;
    }
}

public class RC_MoveState : RC_BaseState
{
    private float _orbitAngle;
    private float _timer;
    private float _attackInterval = 3.0f;

    public RC_MoveState(RecursiveCircleController controller) : base(controller) { }

    public override void Enter()
    {
        _orbitAngle = Random.Range(0f, Mathf.PI * 2f);
        _timer = 0f;
    }

    public override void FixedUpdate()
    {
        if (_rc.target == null) return;

        float dt = Time.fixedDeltaTime;
        float r = _rc.rotationRadius;

        _orbitAngle += _rc.orbitSpeed * dt;

        Vector2 currentPos = _rc.Rb.position;
        Vector2 targetPos = _rc.target.position;
        Vector2 toTarget = targetPos - currentPos;
        float dist = toTarget.magnitude;

        // 「軌道中心をプレイヤーに向けて移動」+ 「中心からの円オフセット」
        Vector2 trackDir = (dist > 0.01f) ? toTarget.normalized : Vector2.zero;
        float trackMagnitude = Mathf.Clamp(dist - r, -r, r); // プレイヤーから r 離れた点が目標
        Vector2 trackVel = trackDir * Mathf.Clamp(trackMagnitude, -_rc.trackSpeed, _rc.trackSpeed)
                           * _rc.trackSpeed;

        float nextAngle = _orbitAngle + _rc.orbitSpeed * dt;
        Vector2 orbitCurrent = new Vector2(Mathf.Cos(_orbitAngle), Mathf.Sin(_orbitAngle)) * r;
        Vector2 orbitNext = new Vector2(Mathf.Cos(nextAngle), Mathf.Sin(nextAngle)) * r;
        Vector2 orbitVel = (orbitNext - orbitCurrent) / dt;

        _rc.Rb.linearVelocity = trackVel + orbitVel;

        if (_rc.IsSacredBeamReady())
        {
            _rc.ChangeState(new RC_SacredState(_rc));
            return;
        }

        if (_rc.IsS1Ready())
        {
            _rc.ChangeState(new RC_S1State(_rc));
            return;
        }

        _timer += dt;
        if (_timer >= _attackInterval)
        {
            _rc.ChangeState(new RC_AttackState(_rc));
            return;
        }
    }
}

public class RC_AttackState : RC_BaseState
{
    public RC_AttackState(RecursiveCircleController controller) : base(controller) { }

    public override void Enter()
    {
        _rc.Rb.linearVelocity = Vector2.zero;

        if (_rc.CurrentPhase >= 2)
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
        var token = _rc.GetCancellationTokenOnDestroy();
        await UniTask.Delay(1000, cancellationToken: token);
        float speed = 15f;
        float[] angles = new float[] { 0f, 90f, 180f, 270f };

        AudioManager.Instance.PlaySE(_rc.boomerangSE);

        foreach (float ang in angles)
        {
            Vector2 fireDir = Quaternion.Euler(0, 0, ang) * Vector2.up;

            ObjectPoolManager.Instance.GetObject(_rc.boomerangBulletPrefab, _rc.transform.position, Quaternion.identity)
               .GetComponent<BoomerangBullet>()?.InitializeBoomerang(fireDir, speed, _rc.Status.AdjustedAttackPower, _rc.transform);
        }

        AudioManager.Instance.PlaySE(_rc.boomerangCatchSE);
        await UniTask.Delay(2000, cancellationToken: token);
        _rc.ChangeState(new RC_MoveState(_rc));
    }

    private async UniTaskVoid PerformN2Attack()
    {
        var token = _rc.GetCancellationTokenOnDestroy();
        await UniTask.Delay(1000, cancellationToken: token);
        // N2: サイクロイド円盤（複数の軌道からランダム選択）
        int count = Random.Range(3, 5);
        float speed = 5f;

        // SineWaveはS1専用のため除外
        ParametricBullet.CurveType[] curveTypes = new ParametricBullet.CurveType[] {
            ParametricBullet.CurveType.Cycloid,
            ParametricBullet.CurveType.Epicycloid,
            ParametricBullet.CurveType.Hypocycloid,
            ParametricBullet.CurveType.Lemniscate
        };
        ParametricBullet.CurveType selectedCurve = curveTypes[Random.Range(0, curveTypes.Length)];

        AudioManager.Instance.PlaySE(_rc.cycloidSE);

        for (int i = 0; i < count; i++)
        {
            Vector2 dir = (_rc.target.position - _rc.transform.position).normalized;
            float angleOffset = Random.Range(-30f, 30f);
            Vector2 fireDir = Quaternion.Euler(0, 0, angleOffset) * dir;

            GameObject bulletObj = ObjectPoolManager.Instance.GetObject(_rc.cycloidBulletPrefab, _rc.transform.position, Quaternion.identity);
            var parametric = bulletObj.GetComponent<ParametricBullet>();
            if (parametric != null)
            {
                parametric.curveType = selectedCurve;
                parametric.InitializeParametric(fireDir, speed, _rc.Status.AdjustedAttackPower);
            }
        }

        await UniTask.Delay(1000, cancellationToken: token);
        _rc.ChangeState(new RC_MoveState(_rc));
    }
}

public class RC_SacredState : RC_BaseState
{
    public RC_SacredState(RecursiveCircleController controller) : base(controller) { }

    public override void Enter()
    {
        _rc.Rb.linearVelocity = Vector2.zero;
        RunSacredGeometry().Forget();
    }

    private async UniTaskVoid RunSacredGeometry()
    {
        var token = _rc.GetCancellationTokenOnDestroy();

        // 演出のために少しタメ
        await UniTask.Delay(1000, cancellationToken: token);

        await SpawnFlowerOfLife(token);

        await UniTask.Delay(3000, cancellationToken: token);

        _rc.OnSacredBeamFinished();
    }

    private async UniTask SpawnFlowerOfLife(System.Threading.CancellationToken token)
    {
        int layers = Random.Range(_rc.minFlowerOfLifeOverlapCount, _rc.maxFlowerOfLifeOverlapCount);

        float baseR = 4.0f;
        float r = baseR + (layers * 1f);

        float randomAngleOffset = Random.Range(0f, 360f);

        float width = 0.5f;

        Vector2 center = new Vector2((_rc.minScreenX + _rc.maxScreenX) / 2, (_rc.minScreenY + _rc.maxScreenY) / 2);

        List<UniTask> spawnTasks = new List<UniTask>();

        SpawnCircleBeam(center, r, width);

        HashSet<Vector2> centers = new HashSet<Vector2>();
        centers.Add(center);

        for (int i = 1; i < layers; i++)
        {
            Vector2 currentHex = new Vector2(r * i, 0); // 右端からスタート

            for (int j = 0; j < 6; j++)
            {
                for (int k = 0; k < i; k++)
                {
                    float angleDegCurrent = 60f * j + randomAngleOffset;
                    float angleDegNext = 60f * ((j + 1) % 6) + randomAngleOffset;

                    Vector2 p1 = center + GetHexCorner(angleDegCurrent, r * i);
                    Vector2 p2 = center + GetHexCorner(angleDegNext, r * i);

                    // p1 から p2 へ向かって、距離 r ずつ進む (i分割)
                    Vector2 p = Vector2.Lerp(p1, p2, (float)k / i);
                    if (!centers.Contains(p)) centers.Add(p);
                }
            }
        }

        foreach (var p in centers)
        {
            SpawnCircleBeam(p, r, width);
        }

        await UniTask.Yield(token);
    }

    private Vector2 GetHexCorner(float angleDeg, float dist)
    {
        return new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad)) * dist;
    }

    private void SpawnCircleBeam(Vector2 center, float radius, float width)
    {
        if (_rc.sacredBeamPrefab != null)
        {
            GameObject obj = ObjectPoolManager.Instance.GetObject(_rc.sacredBeamPrefab, Vector3.zero, Quaternion.identity);
            var beam = obj.GetComponent<SacredBeam>();
            if (beam != null)
            {
                beam.SetupCircle(center, radius, width, _rc.Status.AdjustedAttackPower / 2, _rc.Status);
            }
        }
    }
}

public class RC_S1State : RC_BaseState
{
    private float _timer;
    private int _phase = 0;
    private float _warningDuration = 1.0f;
    private float _fadeDuration = 0.5f;

    private ParametricBullet parametric;
    private List<LineRenderer> _lines = new List<LineRenderer>();

    public RC_S1State(RecursiveCircleController controller) : base(controller) { }

    public override void Enter()
    {
        _rc.Rb.linearVelocity = Vector2.zero;
        _timer = 0f;
        _phase = 0;

        _rc.UseS1();

        // プレハブからパラメータを取得して警告線を引くために保持
        if (_rc.cycloidBulletPrefab != null)
        {
            parametric = _rc.cycloidBulletPrefab.GetComponent<ParametricBullet>();
        }

        GenerateSineWarningLines();
    }

    private void GenerateSineWarningLines()
    {
        float maxDist = 30f;
        int resolution = 100;
        float amp = parametric.sineAmplitude;
        float freq = parametric.sineFrequency;

        Material mat = new Material(Shader.Find("Sprites/Default"));

        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            GameObject obj = new GameObject("S1SineWarning");
            obj.transform.position = _rc.transform.position;
            obj.transform.rotation = Quaternion.Euler(0, 0, angle);

            LineRenderer lr = obj.AddComponent<LineRenderer>();
            lr.positionCount = resolution;
            lr.startWidth = 0.15f;
            lr.endWidth = 0.15f;
            lr.material = mat;
            lr.startColor = new Color(1, 0, 0, 0);
            lr.endColor = new Color(1, 0, 0, 0);
            lr.useWorldSpace = false;

            for (int p = 0; p < resolution; p++)
            {
                float x = maxDist * p / (resolution - 1f);
                float y = amp * Mathf.Sin(freq * x);
                lr.SetPosition(p, new Vector3(x, y, 0));
            }

            _lines.Add(lr);
        }
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (_phase == 0)
        {
            float alpha = 1f;
            if (_timer < _warningDuration)
            {
                alpha = (_warningDuration - _timer) / _fadeDuration;
            }
            else
            {
                alpha = 1f;
            }

            alpha = Mathf.Clamp01(alpha) * 0.5f;

            foreach (var lr in _lines)
            {
                if (lr != null)
                {
                    lr.startColor = new Color(1, 0, 0, alpha);
                    lr.endColor = new Color(1, 0, 0, alpha);
                }
            }

            if (_timer >= _warningDuration)
            {
                ClearLines();
                ShootSineBullets();
                _phase = 1;
                _timer = 0f;
            }
        }
        else if (_phase == 1)
        {
            if (_timer >= 1.0f)
            {
                _rc.ChangeState(new RC_MoveState(_rc));
            }
        }
    }

    private void ShootSineBullets()
    {
        float bulletSpeed = 40f;

        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            Vector2 fireDir = Quaternion.Euler(0, 0, angle) * Vector2.right;

            GameObject bulletObj = ObjectPoolManager.Instance.GetObject(_rc.cycloidBulletPrefab, _rc.transform.position, Quaternion.identity);

            var spawnedParametric = bulletObj.GetComponent<ParametricBullet>();
            if (spawnedParametric != null)
            {
                spawnedParametric.curveType = ParametricBullet.CurveType.SineWave;

                // 初速度やダメージなどをInitialize (Parametricなので物理移動はせず、tの進行速度で動く)
                spawnedParametric.InitializeParametric(fireDir, bulletSpeed, _rc.Status.AdjustedAttackPower);
            }
        }
    }

    private void ClearLines()
    {
        foreach (var lr in _lines)
        {
            if (lr != null) Object.Destroy(lr.gameObject);
        }
        _lines.Clear();
    }

    public override void Exit()
    {
        ClearLines();
    }
}
