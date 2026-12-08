using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System;

public enum ChemicalColor
{
    Red,
    Blue,
    Green,
    Yellow
}

public class MadFlask : BulletBase
{
    [SerializeField] private float flightMinTime = 1.0f;
    [SerializeField] private float flightMaxTime = 3.0f;
    [SerializeField] private GameObject damageAreaPrefab;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private AudioClip breakSound;
    private ChemicalColor _flaskColor;
    private bool _isBroken = false;
    private CancellationTokenSource _spinCts;

    protected override void OnEnable()
    {
        base.OnEnable();
        _spinCts = new CancellationTokenSource();
        RotateFlask(_spinCts.Token).Forget();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (_spinCts != null)
        {
            _spinCts.Cancel();
            _spinCts.Dispose();
            _spinCts = null;
        }
    }

    public void Initialize(ChemicalColor color, Vector2 targetDir, float speed)
    {
        _flaskColor = color;

        if (spriteRenderer != null)
        {
            switch (_flaskColor)
            {
                case ChemicalColor.Red: spriteRenderer.color = Color.red; break;
                case ChemicalColor.Blue: spriteRenderer.color = Color.blue; break;
                case ChemicalColor.Green: spriteRenderer.color = Color.green; break;
                case ChemicalColor.Yellow: spriteRenderer.color = Color.yellow; break;
            }
        }

        this.usePenetration = true;
        this.useReflection = true;
        this.maxBounceCount = 10;
        this.reflectType = ReflectType.BounceOnly; // 反射しても敵の弾のままにするため

        base.Initialize(targetDir, speed, 0);
        _isBroken = false;

        BreakAfterTime(UnityEngine.Random.Range(flightMinTime, flightMaxTime)).Forget();
    }

    private async UniTask RotateFlask(CancellationToken token)
    {
        float rotateSpeed = 360f * 3f;

        try
        {
            while (true)
            {
                transform.Rotate(0, 0, rotateSpeed * Time.fixedDeltaTime);
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }


    private async UniTaskVoid BreakAfterTime(float time)
    {
        var token = this.GetCancellationTokenOnDestroy();
        await UniTask.Delay(System.TimeSpan.FromSeconds(time), cancellationToken: token);

        if (!_isBroken && gameObject.activeSelf)
        {
            BreakFlask(transform.position);
        }
    }

    private void BreakFlask(Vector3 breakPosition)
    {
        _isBroken = true;

        AudioManager.Instance.PlaySE(breakSound);

        if (damageAreaPrefab != null)
        {
            var obj = ObjectPoolManager.Instance.GetObject(damageAreaPrefab, breakPosition, Quaternion.identity);
            var area = obj.GetComponent<MadDamageArea>();
            if (area != null)
            {
                area.Initialize(_flaskColor);
            }
        }

        base.Deactivate();
    }
}
