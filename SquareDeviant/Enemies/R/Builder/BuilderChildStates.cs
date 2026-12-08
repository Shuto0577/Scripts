using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

public abstract class BChildState : S_EnemyState
{
    protected BuilderChildController con;
    public BChildState(BuilderChildController controller) : base(controller) { con = controller; }
}

public class BChildMoveState : BChildState
{
    private float _areaTimer;
    private CancellationTokenSource _cts;

    public BChildMoveState(BuilderChildController controller) : base(controller) { }

    public override void Enter()
    {
        _areaTimer = 0f;
        _cts = new CancellationTokenSource();
        con.ShouldAutoFacing = false;

        // 画像が下向きで作られているので、+90°の補正を入れている
        float angle = Mathf.Atan2(con.moveDirection.y, con.moveDirection.x) * Mathf.Rad2Deg;
        con.transform.rotation = Quaternion.Euler(0, 0, angle + 90f);

        con.Rb.linearVelocity = con.moveDirection * con.moveSpeed;
    }

    public override void Update()
    {
        con.Rb.linearVelocity = con.moveDirection * con.moveSpeed;

        _areaTimer += Time.deltaTime;
        if (_areaTimer >= con.areaSpawnInterval)
        {
            _areaTimer = 0f;
            SpawnDamageArea();
        }
    }

    public override void Exit()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        con.Rb.linearVelocity = Vector2.zero;
        con.ShouldAutoFacing = true;
        con.transform.rotation = Quaternion.identity;
    }

    private void SpawnDamageArea()
    {
        if (con.damageAreaPrefab == null) return;

        // 台車の「少し後ろ」から、左右にブレさせてコンクリートを落とす
        Vector2 backDir = -con.moveDirection;
        Vector2 rightDir = new Vector2(con.moveDirection.y, -con.moveDirection.x);

        Vector3 spawnPos = con.transform.position
                         + (Vector3)backDir * 0.8f
                         + (Vector3)rightDir * Random.Range(-0.4f, 0.4f);

        var obj = ObjectPoolManager.Instance.GetObject(con.damageAreaPrefab, spawnPos, Quaternion.identity);
        if (obj != null) obj.transform.SetParent(null);
    }
}

public class BChildDeadState : BChildState
{
    public BChildDeadState(BuilderChildController controller) : base(controller) { }

    public override void Enter()
    {
        con.Rb.linearVelocity = Vector2.zero;
        ObjectPoolManager.Instance.Release(con.gameObject);
    }

    public override void Update() { }
}
