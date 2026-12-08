using UnityEngine;
using Cysharp.Threading.Tasks;

public abstract class EChildState : S_EnemyState
{
    protected ExperimentChildController con;
    public EChildState(ExperimentChildController controller) : base(controller)
    {
        con = controller;
    }
}

public class EChildChaseState : EChildState
{
    private float _timer;
    private float _fireTimer;

    public EChildChaseState(ExperimentChildController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        _fireTimer = 0f;
        con.SetColor(Color.white);
    }

    public override void Update()
    {
        if (con.target == null) return;

        _timer += Time.deltaTime;

        Vector2 dir = (con.target.position - con.transform.position).normalized;
        con.Rb.linearVelocity = dir * con.moveSpeed;
        con.ForceFacing(dir);

        _fireTimer += Time.deltaTime;
        if (_fireTimer >= con.fireInterval)
        {
            _fireTimer = 0f;
            FireBullet();
        }

        if (_timer >= con.lifetimeDuration)
        {
            con.ChangeState(new EChildWarningState(con));
        }
    }

    private void FireBullet()
    {
        if (con.bulletPrefab == null) return;
        Vector2 dir = con.target != null ? (con.target.position - con.transform.position).normalized : Vector2.down;

        var obj = ObjectPoolManager.Instance.GetObject(con.bulletPrefab, con.transform.position, Quaternion.identity);
        if (obj != null)
        {
            var bullet = obj.GetComponent<BulletBase>();
            if (bullet != null)
            {
                bullet.Initialize(dir, 7f, 10);

            }
        }
    }
}

public class EChildWarningState : EChildState
{
    private float _timer;
    private Color _blinkColor = Color.red;
    private float _blinkInterval = 0.1f;
    private float _blinkTimer;
    private bool _isRed;
    private bool _hasStopped;

    public EChildWarningState(ExperimentChildController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        _blinkTimer = 0f;
        _isRed = false;
        _hasStopped = false;

        // 追跡ステートではないが、まだ少し追いかけるため
        con.currentMoveSpeed = con.moveSpeed * 2f;

        con.SetColor(Color.white);

        EffectManager.Instance.PlayWarning(con.warningEffect, con.transform.position, con.warningDuration, con.explosionRadius, con.transform);
    }

    public override void Update()
    {
        if (con.target == null) return;

        _timer += Time.deltaTime;
        _blinkTimer += Time.deltaTime;

        // 爆発に巻き込むため、80%経過するまで2倍のスピードで追いかける。
        float progress = _timer / con.warningDuration;
        if (progress < 0.8f)
        {
            Vector2 dir = (con.target.position - con.transform.position).normalized;
            con.Rb.linearVelocity = dir * con.currentMoveSpeed;
            con.ForceFacing(dir);
        }
        else if (!_hasStopped)
        {
            // 爆発位置を固定するため移動ストップ
            _hasStopped = true;
            con.Rb.linearVelocity = Vector2.zero;
        }

        if (_blinkTimer >= _blinkInterval)
        {
            _blinkTimer = 0f;
            _isRed = !_isRed;

            if (_isRed) con.SetColor(_blinkColor);
            else con.SetColor(Color.white);
        }

        if (_timer >= con.warningDuration)
        {
            con.ChangeState(new EChildExplodeState(con));
        }
    }

    public override void Exit()
    {
        con.SetColor(Color.white);
        con.currentMoveSpeed = con.moveSpeed;
    }
}

public class EChildExplodeState : EChildState
{
    public EChildExplodeState(ExperimentChildController controller) : base(controller) { }

    public override void Enter()
    {
        con.Explode();
    }

    public override void Update()
    {
    }
}

public class EChildStunState : EChildState
{
    private float _duration;
    private float _timer;

    public EChildStunState(ExperimentChildController controller, float duration) : base(controller)
    {
        _duration = duration;
    }

    public override void Enter()
    {
        _timer = 0f;
        con.SetColor(Color.blue);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;
        if (_timer >= _duration)
        {
            // スタンから復帰したら再度追跡からやり直し
            con.ChangeState(new EChildChaseState(con));
        }
    }

    public override void Exit()
    {
        con.SetColor(Color.white);
    }
}

public class EChildFormationState : EChildState
{
    private int _type;
    private int _index;
    private int _total;
    private float _param1;
    private float _param2;

    private System.Threading.CancellationTokenSource _cts;

    public EChildFormationState(ExperimentChildController controller, int formationType, int index, int totalCount, float param1 = 0f, float param2 = 0f) : base(controller)
    {
        _type = formationType;
        _index = index;
        _total = totalCount;
        _param1 = param1;
        _param2 = param2;
    }

    public override void Enter()
    {
        _cts = new System.Threading.CancellationTokenSource();
        con.SetColor(new Color(1f, 0.8f, 0.2f));
        con.Rb.linearVelocity = Vector2.zero;

        RunFormationLoop().Forget();
    }

    public override void Update()
    {
        // Updateでの処理は必要なら追加（非同期のRunFormationLoopで移動を制御するため基本は空）
    }

    public override void Exit()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
        }
        con.Rb.linearVelocity = Vector2.zero;
        con.SetColor(Color.white);
    }

    private async UniTaskVoid RunFormationLoop()
    {
        var token = _cts.Token;

        try
        {
            Camera cam = Camera.main;
            float h = cam.orthographicSize;
            float w = h * cam.aspect;
            Vector3 camPos = cam.transform.position;

            float speed = con.currentMoveSpeed;

            if (_type == 0)
            {
                int cols = 5;
                int row = _index / cols;
                int col = _index % cols;

                float spacingX = 2.5f;
                float spacingY = 1f;
                float gridWidth = (cols - 1) * spacingX;
                float startX = camPos.x - (gridWidth / 2f) + (col * spacingX);

                // 画面外上部からスタート（全員が画面外にいる高さ）
                float startY = camPos.y + h + 2f + row * spacingY;

                float moveTime = 1f;
                float dropTime = 0.5f;
                float cycleDuration = moveTime + dropTime;
                float sweepWidth = speed * moveTime;

                while (!token.IsCancellationRequested)
                {
                    // 共通のStartTimeから経過時間を計算し全個体同期
                    float t = Time.time - _param2;

                    int cycles = (int)(t / cycleDuration);
                    float tInCycle = t % cycleDuration;

                    float offsetX = 0f;
                    float offsetY = -(cycles * speed * dropTime);

                    int xPhase = cycles % 2;
                    if (xPhase == 0)
                    {
                        if (tInCycle < moveTime) offsetX = speed * tInCycle;
                        else { offsetX = speed * moveTime; offsetY -= speed * (tInCycle - moveTime); }
                    }
                    else
                    {
                        if (tInCycle < moveTime) offsetX = speed * moveTime - speed * tInCycle;
                        else { offsetX = 0f; offsetY -= speed * (tInCycle - moveTime); }
                    }

                    offsetX -= sweepWidth / 2f;

                    Vector3 pos = new Vector3(startX + offsetX, startY + offsetY, 0);
                    con.Rb.MovePosition(pos);

                    // 画面外（上部）にいる間は壁の衝突を見かけ上無視（Kinematicなので元々無視だが念のため）
                    con.IgnoreWallCollision = (pos.y > camPos.y + h - 0.5f);

                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
            else if (_type == 1)
            {
                // 均等に配置するため、自分のインデックスに応じたオフセット角度を持たせる
                float angleOffset = (_index / (float)_total) * Mathf.PI * 2f;

                Vector3 center = camPos;
                // 初期半径を中心から画面上部までの長さ(h)にする (+少し余裕を持たせる)
                float initialRadius = h + 2f;
                float currentRadius = initialRadius;

                float t = 0f;
                float dir = -1f;

                while (!token.IsCancellationRequested)
                {
                    t = Time.time - _param2;

                    float angle = angleOffset + dir * (t * speed * 0.5f);

                    currentRadius = initialRadius - t;
                    if (currentRadius < 2f) currentRadius = 2f;

                    Vector3 pos = center + new Vector3(Mathf.Cos(angle) * currentRadius, Mathf.Sin(angle) * currentRadius, 0);
                    con.Rb.MovePosition(pos);

                    con.IgnoreWallCollision = (pos.y > camPos.y + h - 0.5f) || (pos.x < camPos.x - w + 0.5f) || (pos.x > camPos.x + w - 0.5f);

                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
            else if (_type == 2)
            {
                // 左右どちらかの上部端からスタート
                float startX = camPos.x + (_param1 < 0 ? -w + 1f : w - 1f);
                float startY = camPos.y + h + 1f;

                float t = 0f;
                float entryDist = 3f;
                float entryTime = entryDist / speed;

                float horizDist = w * 2f - 2f;
                float horizTime = horizDist / speed;

                float dropDist = 1.5f;
                float dropTime = dropDist / speed;

                float waveTime = horizTime + dropTime;

                int startDir = (_param1 < 0) ? 1 : -1;

                while (!token.IsCancellationRequested)
                {
                    t += Time.deltaTime;

                    Vector3 pos = new Vector3(startX, startY, 0);

                    if (t < entryTime)
                    {
                        pos.y -= speed * t;
                    }
                    else
                    {
                        pos.y -= entryDist;
                        float loopT = t - entryTime;

                        int loopCount = (int)(loopT / waveTime);
                        float inLoopT = loopT % waveTime;

                        pos.y -= loopCount * dropDist;

                        int curDir = (loopCount % 2 == 0) ? startDir : -startDir;
                        float currentBaseX = (loopCount % 2 == 0) ? startX : startX + startDir * horizDist;

                        if (inLoopT < horizTime)
                        {
                            float moveX = speed * inLoopT;
                            pos.x = currentBaseX + curDir * moveX;
                        }
                        else
                        {
                            pos.x = currentBaseX + curDir * horizDist;
                            float drop = speed * (inLoopT - horizTime);
                            pos.y -= drop;
                        }
                    }

                    con.Rb.MovePosition(pos);

                    // スイープ時は軌道上で自分で端を折り返す設定なので壁衝突は常に無視してよい
                    // ただし、突進に入ったら無視を解除するため、基本は画面上部等のみ弾く仕様に併せる
                    con.IgnoreWallCollision = true;

                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
            }
        }
        catch (System.OperationCanceledException)
        {
        }
    }
}

public class EChildChargeExplodeState : EChildState
{
    private Vector2 _chargeDir;
    private float _timer;
    private float _maxChargeTime = 5.0f;

    public EChildChargeExplodeState(ExperimentChildController controller) : base(controller) { }

    public override void Enter()
    {
        _timer = 0f;
        con.SetColor(Color.red);

        if (con.target != null)
        {
            _chargeDir = (con.target.position - con.transform.position).normalized;
        }
        else
        {
            _chargeDir = Vector2.down;
        }

        con.Rb.linearVelocity = _chargeDir * (con.moveSpeed * 3f);
        con.ForceFacing(_chargeDir);
    }

    public override void Update()
    {
        _timer += Time.deltaTime;

        if (con.target != null)
        {
            Vector2 toPlayer = (con.target.position - con.transform.position).normalized;
            _chargeDir = Vector2.Lerp(_chargeDir, toPlayer, Time.deltaTime * 3f).normalized;
        }

        con.Rb.linearVelocity = _chargeDir * (con.moveSpeed * 3f);
        con.ForceFacing(_chargeDir);

        con.IgnoreWallCollision = false;

        // プレイヤーに接近したら爆発（Trigger/Collisionがある前提だが距離でも補助）
        if (con.target != null && Vector2.Distance(con.transform.position, con.target.position) < 1.0f)
        {
            con.ChangeState(new EChildExplodeState(con));
            return;
        }

        if (_timer >= _maxChargeTime)
        {
            con.ChangeState(new EChildExplodeState(con));
        }
    }
}
