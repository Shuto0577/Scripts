using UnityEngine;
using System.Collections;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(LineRenderer))]
public class SacredBeam : MonoBehaviour
{
    private LineRenderer _lr;
    private BoxCollider2D _col;
    private int _damage;
    private EnemyStatus _enemyStatus;

    [Header("ビームフェーズ時間設定")]
    public float warningDuration = 0.6f;
    public float expandDuration = 0.2f;
    public float activeDuration = 1.0f;
    public float shrinkDuration = 0.2f;

    [Header("SE")]
    [SerializeField] private AudioClip beamWarningSE;
    [SerializeField] private AudioClip beamSE;

    public void Setup(Vector2 start, Vector2 end, float maxWidth, int damage, EnemyStatus enemyStatus)
    {
        _lr = GetComponent<LineRenderer>();
        _damage = damage;
        _enemyStatus = enemyStatus;

        _col = GetComponent<BoxCollider2D>();
        if (_col == null)
        {
            _col = gameObject.AddComponent<BoxCollider2D>();
            _col.isTrigger = true;
        }
        _col.enabled = false;

        _lr.positionCount = 2;
        _lr.SetPosition(0, start);
        _lr.SetPosition(1, end);
        _lr.startWidth = 0.05f;
        _lr.endWidth = 0.05f;
        _lr.loop = false;
        _lr.useWorldSpace = true;

        float lineLength = Vector2.Distance(start, end);
        _col.size = new Vector2(lineLength, maxWidth);

        Vector2 midPoint = (start + end) / 2f;
        transform.position = midPoint;

        Vector2 dir = (end - start).normalized;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        // 回転に対応させるため、ローカル座標で線を引き直す
        _lr.useWorldSpace = false;
        _lr.SetPosition(0, new Vector3(-lineLength / 2, 0, 0));
        _lr.SetPosition(1, new Vector3(lineLength / 2, 0, 0));

        BeamRoutine(maxWidth).Forget();
    }

    public void SetupCircle(Vector2 center, float radius, float maxWidth, int damage, EnemyStatus enemyStatus)
    {
        _lr = GetComponent<LineRenderer>();
        _damage = damage;
        _enemyStatus = enemyStatus;

        EdgeCollider2D edgeCol = GetComponent<EdgeCollider2D>();
        if (edgeCol == null) edgeCol = gameObject.AddComponent<EdgeCollider2D>();
        edgeCol.enabled = false;

        transform.position = center;
        transform.rotation = Quaternion.identity;

        int segments = 60;
        _lr.positionCount = segments;
        _lr.loop = true;
        _lr.useWorldSpace = false;

        Vector2[] points = new Vector2[segments + 1]; // コライダーを閉じるため+1する

        for (int i = 0; i < segments; i++)
        {
            float angle = (360f / segments) * i * Mathf.Deg2Rad;
            float x = Mathf.Cos(angle) * radius;
            float y = Mathf.Sin(angle) * radius;
            _lr.SetPosition(i, new Vector3(x, y, 0));
            points[i] = new Vector2(x, y);
        }
        points[segments] = points[0];
        edgeCol.points = points;
        edgeCol.edgeRadius = maxWidth / 2f;

        _lr.startWidth = 0.05f;
        _lr.endWidth = 0.05f;

        BeamRoutineCircle(maxWidth, edgeCol).Forget();
    }

    private async UniTaskVoid BeamRoutine(float maxWidth)
    {
        var token = this.GetCancellationTokenOnDestroy();
        float t = 0f;

        AudioManager.Instance.PlaySE(beamWarningSE);
        _lr.startWidth = 0.1f;
        _lr.endWidth = 0.1f;
        await UniTask.Delay(System.TimeSpan.FromSeconds(warningDuration), cancellationToken: token);

        AudioManager.Instance.PlaySE(beamSE);
        t = 0f;
        while (t < expandDuration)
        {
            t += Time.deltaTime;
            float w = Mathf.Lerp(0.1f, maxWidth, t / expandDuration);
            _lr.startWidth = w;
            _lr.endWidth = w;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        _lr.startWidth = maxWidth;
        _lr.endWidth = maxWidth;

        if (_col != null) _col.enabled = true;

        await UniTask.Delay(System.TimeSpan.FromSeconds(activeDuration), cancellationToken: token);

        if (_col != null) _col.enabled = false;

        t = 0f;
        while (t < shrinkDuration)
        {
            t += Time.deltaTime;
            float w = Mathf.Lerp(maxWidth, 0f, t / shrinkDuration);
            _lr.startWidth = w;
            _lr.endWidth = w;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        ObjectPoolManager.Instance.Release(gameObject);
    }

    private async UniTaskVoid BeamRoutineCircle(float maxWidth, EdgeCollider2D edgeCol)
    {
        var token = this.GetCancellationTokenOnDestroy();
        float t = 0f;

        _lr.startWidth = 0.1f;
        _lr.endWidth = 0.1f;
        await UniTask.Delay(System.TimeSpan.FromSeconds(warningDuration), cancellationToken: token);

        t = 0f;
        while (t < expandDuration)
        {
            t += Time.deltaTime;
            float w = Mathf.Lerp(0.1f, maxWidth, t / expandDuration);
            _lr.startWidth = w;
            _lr.endWidth = w;
            if (edgeCol != null) edgeCol.edgeRadius = w / 2f;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        _lr.startWidth = maxWidth;
        _lr.endWidth = maxWidth;
        if (edgeCol != null) edgeCol.edgeRadius = maxWidth / 2f;

        if (edgeCol != null) edgeCol.enabled = true;

        await UniTask.Delay(System.TimeSpan.FromSeconds(activeDuration), cancellationToken: token);

        if (edgeCol != null) edgeCol.enabled = false;

        t = 0f;
        while (t < shrinkDuration)
        {
            t += Time.deltaTime;
            float w = Mathf.Lerp(maxWidth, 0f, t / shrinkDuration);
            _lr.startWidth = w;
            _lr.endWidth = w;
            if (edgeCol != null) edgeCol.edgeRadius = w / 2f;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        ObjectPoolManager.Instance.Release(gameObject);
    }

    private void OnDisable()
    {
        // プールに返却される時に状態をリセットしておく（次回再利用のため）
        if (_col != null) _col.enabled = false;

        var edgeCol = GetComponent<EdgeCollider2D>();
        if (edgeCol != null) edgeCol.enabled = false;

        if (_lr != null)
        {
            _lr.startWidth = 0.05f;
            _lr.endWidth = 0.05f;
        }

        _damage = 0;
        _enemyStatus = null;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            var damageable = other.GetComponent<IDamageable>();
            if (damageable != null)
            {
                damageable.TakeDamage(_damage);
                if (_enemyStatus != null) _enemyStatus.AddSpecialGauge(5);
            }
        }
    }
}
