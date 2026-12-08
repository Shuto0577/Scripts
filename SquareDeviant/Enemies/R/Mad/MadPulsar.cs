using UnityEngine;
using Cysharp.Threading.Tasks;

public class MadPulsar : MonoBehaviour
{
    [SerializeField] private float baseRotationSpeed = 90f;
    private float rotationSpeed;
    [SerializeField] private float fireInterval = 0.001f;
    [SerializeField] private float sweepSpeed = 30f;
    [SerializeField] private float baseSweepAngleRange = 45f;
    private float sweepAngleRange;
    [SerializeField] private GameObject pulseBulletPrefab;
    [SerializeField] private float bulletSpeed = 15f;
    [SerializeField] private float duration = 5.0f;

    [Header("ビーム設定 (LineRenderer)")]
    [SerializeField] private LineRenderer beam1;
    [SerializeField] private LineRenderer beam2;
    [SerializeField] private Color beamActiveColor = new Color(1f, 0.8f, 0f, 0.9f);
    [SerializeField] private float beamLength = 50f;
    [SerializeField] private EffectDataSO warningBeamEffect;
    [SerializeField] private float warningBeamWidth = 1.0f;
    [SerializeField] private float warningDuration = 1.5f;
    [SerializeField] private AudioClip pulsarLoopSE;
    [SerializeField] private float fadeOutDuration = 1.0f;
    [SerializeField] private EffectDataSO hitEffect;

    private AudioSource _audioSource;
    private Vector3 _defaultScale;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.loop = true;
        _audioSource.spatialBlend = 0;

        _defaultScale = transform.localScale;
    }

    private void Start()
    {
        ApplyDifficultyVariables();
    }

    private void ApplyDifficultyVariables()
    {
        rotationSpeed = baseRotationSpeed;
        sweepAngleRange = baseSweepAngleRange;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                rotationSpeed = 90f;
                sweepAngleRange = 30f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                rotationSpeed = 105f;
                sweepAngleRange = 45f;
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                rotationSpeed = 120f;
                sweepAngleRange = 60f;
                break;
        }
    } 

    public void Initialize(EnemyStatus sourceStatus, float overrideDuration = -1f)
    {
        if (overrideDuration > 0f) duration = overrideDuration;
        PulsarRoutine(sourceStatus).Forget();
    }

    private void InitBeam(LineRenderer lr, Color color)
    {
        if (lr == null) return;
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.startColor = color;
        lr.endColor = new Color(color.r, color.g, color.b, 0f);
        lr.enabled = true;

        if (lr.material != null && lr.material.HasProperty("_GlowColor"))
        {
            Color glow = lr.material.GetColor("_GlowColor");
            glow.a = color.a;
            lr.material.SetColor("_GlowColor", glow);
        }
    }

    private static Vector2 AngleToDir(float angleDeg)
        => new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad));

    private void UpdateBeam(LineRenderer lr, Vector2 origin, float angleDeg)
    {
        if (lr == null) return;
        Vector2 dir = AngleToDir(angleDeg);
        lr.SetPosition(0, origin);
        lr.SetPosition(1, origin + dir * beamLength);
    }

    private void SetBeamColor(LineRenderer lr, Color startCol, Color endCol)
    {
        if (lr == null) return;
        lr.startColor = startCol;
        lr.endColor = endCol;
    }

    private void HideBeams()
    {
        if (beam1 != null) beam1.enabled = false;
        if (beam2 != null) beam2.enabled = false;
    }

    private async UniTaskVoid PulsarRoutine(EnemyStatus sourceStatus)
    {
        var token = this.GetCancellationTokenOnDestroy();

        Collider2D myCol = GetComponent<Collider2D>();
        if (myCol != null) myCol.enabled = true;

        Collider2D beam1Col = beam1 != null ? beam1.GetComponent<Collider2D>() : null;
        Collider2D beam2Col = beam2 != null ? beam2.GetComponent<Collider2D>() : null;
        if (beam1Col != null) beam1Col.enabled = false;
        if (beam2Col != null) beam2Col.enabled = false;

        BeamWarning beamWarning1 = null;
        BeamWarning beamWarning2 = null;

        if (warningBeamEffect != null)
        {
            float baseAngle0 = transform.eulerAngles.z + 90f;
            Vector2 dir1 = AngleToDir(baseAngle0);
            Vector2 dir2 = AngleToDir(baseAngle0 + 180f);

            Vector2 start = transform.position;
            var obj1 = EffectManager.Instance.PlayBeamWarning(warningBeamEffect, start, start + dir1 * beamLength, warningDuration, warningBeamWidth);
            var obj2 = EffectManager.Instance.PlayBeamWarning(warningBeamEffect, start, start + dir2 * beamLength, warningDuration, warningBeamWidth);
            if (obj1 != null) beamWarning1 = obj1.GetComponent<BeamWarning>();
            if (obj2 != null) beamWarning2 = obj2.GetComponent<BeamWarning>();
        }

        float warnElapsed = 0f;
        while (warnElapsed < warningDuration)
        {
            float dt = Time.deltaTime;

            transform.Rotate(0, 0, rotationSpeed * dt);
            transform.localScale = Vector3.Lerp(_defaultScale * 0.1f, _defaultScale, warnElapsed / warningDuration);

            float baseAngle = transform.eulerAngles.z + 90f;
            float sweepAngle = Mathf.Sin(warnElapsed * sweepSpeed) * (sweepAngleRange * 0.5f);
            float warnAngle1 = baseAngle + sweepAngle;
            float warnAngle2 = warnAngle1 + 180f;

            Vector2 pos = transform.position;
            beamWarning1?.UpdatePositions(pos, pos + AngleToDir(warnAngle1) * beamLength);
            beamWarning2?.UpdatePositions(pos, pos + AngleToDir(warnAngle2) * beamLength);

            warnElapsed += dt;
            await UniTask.Yield(token);
        }
        transform.localScale = _defaultScale;


        float elapsed = 0f;
        float fireTimer = 0f;

        if (pulsarLoopSE != null && _audioSource != null)
        {
            _audioSource.clip = pulsarLoopSE;
            _audioSource.Play();
        }
        InitBeam(beam1, beamActiveColor);
        InitBeam(beam2, beamActiveColor);

        while (elapsed < duration)
        {
            float dt = Time.deltaTime;

            transform.Rotate(0, 0, rotationSpeed * dt);

            float sweepAngle = Mathf.Sin(elapsed * sweepSpeed) * sweepAngleRange;
            float base2Angle = transform.eulerAngles.z + 90f;
            float angle1 = base2Angle + sweepAngle;
            float angle2 = angle1 + 180f;

            float beamSweepAngle = Mathf.Sin(elapsed * sweepSpeed) * (sweepAngleRange * 0.5f);
            float beamAngle1 = base2Angle + beamSweepAngle;
            float beamAngle2 = beamAngle1 + 180f;

            UpdateBeam(beam1, transform.position, beamAngle1);
            UpdateBeam(beam2, transform.position, beamAngle2);

            if (sourceStatus != null)
            {
                int damage = (int)(sourceStatus.Data.attackPower * 0.5f);
                ApplyBeamDamage(transform.position, beamAngle1, damage);
                ApplyBeamDamage(transform.position, beamAngle2, damage);
            }

            fireTimer -= dt;
            if (fireTimer <= 0f && pulseBulletPrefab != null && sourceStatus != null)
            {
                fireTimer = fireInterval;

                BulletPattern.AngleChangingFire(
                    pulseBulletPrefab,
                    transform.position,
                    2,
                    bulletSpeed,
                    angle1,
                    sourceStatus.Data.attackPower,
                    onSpawn: (obj) =>
                    {
                        var b = obj.GetComponent<BulletBase>();
                        if (b != null) { b.useGravity = false; b.ApplyPhysicsSetting(); }
                    }
                );
            }

            elapsed += dt;
            await UniTask.Yield(token);
        }

        await FadeOutRelease(token);
    }

    private void ApplyBeamDamage(Vector2 origin, float angleDeg, int damage)
    {
        Vector2 dir = new Vector2(
            Mathf.Cos(angleDeg * Mathf.Deg2Rad),
            Mathf.Sin(angleDeg * Mathf.Deg2Rad)
        );

        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, dir, beamLength);
        foreach (var hit in hits)
        {
            if (hit.collider != null && hit.collider.CompareTag("Player"))
            {
                var status = hit.collider.GetComponent<CharacterStatus>()
                          ?? hit.collider.GetComponentInParent<CharacterStatus>();
                if (status != null && !status.IsInvincible)
                {
                    EffectManager.Instance.PlayEffect(hitEffect, hit.transform.position);
                    status.TakeDamage(damage);
                }
            }
        }
    }

    private async UniTask FadeOutRelease(System.Threading.CancellationToken token)
    {
        float elapsed = 0f;

        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        Color srStartColor = sr != null ? sr.color : Color.white;
        float startVolume = _audioSource != null ? _audioSource.volume : 1f;

        Collider2D myCol = GetComponent<Collider2D>();
        Collider2D beam1Col = beam1 != null ? beam1.GetComponent<Collider2D>() : null;
        Collider2D beam2Col = beam2 != null ? beam2.GetComponent<Collider2D>() : null;
        if (myCol != null) myCol.enabled = false;
        if (beam1Col != null) beam1Col.enabled = false;
        if (beam2Col != null) beam2Col.enabled = false;

        float srGlowStartAlpha = 1f;
        float srIntensityStart = 5f;
        if (sr != null && sr.material.HasProperty("_GlowColor"))
            srGlowStartAlpha = sr.material.GetColor("_GlowColor").a;
        if (sr != null && sr.material.HasProperty("_Intensity"))
            srIntensityStart = sr.material.GetFloat("_Intensity");

        float b1GlowStartAlpha = beamActiveColor.a;
        float b1IntensityStart = 5f;
        if (beam1 != null && beam1.material != null)
        {
            if (beam1.material.HasProperty("_GlowColor"))
                b1GlowStartAlpha = beam1.material.GetColor("_GlowColor").a;
            if (beam1.material.HasProperty("_Intensity"))
                b1IntensityStart = beam1.material.GetFloat("_Intensity");
        }

        float b2GlowStartAlpha = beamActiveColor.a;
        float b2IntensityStart = 5f;
        if (beam2 != null && beam2.material != null)
        {
            if (beam2.material.HasProperty("_GlowColor"))
                b2GlowStartAlpha = beam2.material.GetColor("_GlowColor").a;
            if (beam2.material.HasProperty("_Intensity"))
                b2IntensityStart = beam2.material.GetFloat("_Intensity");
        }

        try
        {
            while (elapsed < fadeOutDuration && !token.IsCancellationRequested)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / fadeOutDuration;

                if (sr != null)
                {
                    Color c = sr.color;
                    c.a = Mathf.Lerp(srStartColor.a, 0f, t);
                    sr.color = c;

                    if (sr.material.HasProperty("_GlowColor"))
                    {
                        Color glow = sr.material.GetColor("_GlowColor");
                        glow.a = Mathf.Lerp(srGlowStartAlpha, 0f, t);
                        sr.material.SetColor("_GlowColor", glow);
                    }
                    if (sr.material.HasProperty("_Intensity"))
                    {
                        sr.material.SetFloat("_Intensity", Mathf.Lerp(srIntensityStart, 0f, t));
                    }
                }

                if (beam1 != null)
                {
                    Color currentBeamCol = beamActiveColor;
                    currentBeamCol.a = Mathf.Lerp(beamActiveColor.a, 0f, t);
                    SetBeamColor(beam1, currentBeamCol, new Color(currentBeamCol.r, currentBeamCol.g, currentBeamCol.b, 0f));

                    if (beam1.material != null)
                    {
                        if (beam1.material.HasProperty("_GlowColor"))
                        {
                            Color glow = beam1.material.GetColor("_GlowColor");
                            glow.a = Mathf.Lerp(b1GlowStartAlpha, 0f, t);
                            beam1.material.SetColor("_GlowColor", glow);
                        }
                        if (beam1.material.HasProperty("_Intensity"))
                        {
                            beam1.material.SetFloat("_Intensity", Mathf.Lerp(b1IntensityStart, 0f, t));
                        }
                    }
                }

                if (beam2 != null)
                {
                    Color currentBeamCol = beamActiveColor;
                    currentBeamCol.a = Mathf.Lerp(beamActiveColor.a, 0f, t);
                    SetBeamColor(beam2, currentBeamCol, new Color(currentBeamCol.r, currentBeamCol.g, currentBeamCol.b, 0f));

                    if (beam2.material != null)
                    {
                        if (beam2.material.HasProperty("_GlowColor"))
                        {
                            Color glow = beam2.material.GetColor("_GlowColor");
                            glow.a = Mathf.Lerp(b2GlowStartAlpha, 0f, t);
                            beam2.material.SetColor("_GlowColor", glow);
                        }
                        if (beam2.material.HasProperty("_Intensity"))
                        {
                            beam2.material.SetFloat("_Intensity", Mathf.Lerp(b2IntensityStart, 0f, t));
                        }
                    }
                }

                if (_audioSource != null && _audioSource.isPlaying)
                {
                    _audioSource.volume = Mathf.Lerp(startVolume, 0f, t);
                }

                await UniTask.Yield(token);
            }
        }
        catch (System.OperationCanceledException) { }
        finally
        {
            if (_audioSource != null) _audioSource.Stop();

            HideBeams();

            if (gameObject.activeInHierarchy)
            {
                ObjectPoolManager.Instance.Release(gameObject, 0f);
            }

            if (sr != null)
            {
                sr.color = srStartColor;
                if (sr.material.HasProperty("_GlowColor"))
                {
                    Color glow = sr.material.GetColor("_GlowColor");
                    glow.a = srGlowStartAlpha;
                    sr.material.SetColor("_GlowColor", glow);
                }
                if (sr.material.HasProperty("_Intensity"))
                {
                    sr.material.SetFloat("_Intensity", srIntensityStart);
                }
            }

            if (_audioSource != null) _audioSource.volume = startVolume;

            if (beam1 != null)
            {
                SetBeamColor(beam1, beamActiveColor, new Color(beamActiveColor.r, beamActiveColor.g, beamActiveColor.b, 0f));
                if (beam1.material != null)
                {
                    if (beam1.material.HasProperty("_GlowColor"))
                    {
                        Color glow = beam1.material.GetColor("_GlowColor");
                        glow.a = b1GlowStartAlpha;
                        beam1.material.SetColor("_GlowColor", glow);
                    }
                    if (beam1.material.HasProperty("_Intensity"))
                    {
                        beam1.material.SetFloat("_Intensity", b1IntensityStart);
                    }
                }
            }
            if (beam2 != null)
            {
                SetBeamColor(beam2, beamActiveColor, new Color(beamActiveColor.r, beamActiveColor.g, beamActiveColor.b, 0f));
                if (beam2.material != null)
                {
                    if (beam2.material.HasProperty("_GlowColor"))
                    {
                        Color glow = beam2.material.GetColor("_GlowColor");
                        glow.a = b2GlowStartAlpha;
                        beam2.material.SetColor("_GlowColor", glow);
                    }
                    if (beam2.material.HasProperty("_Intensity"))
                    {
                        beam2.material.SetFloat("_Intensity", b2IntensityStart);
                    }
                }
            }

            if (myCol != null) myCol.enabled = true;
            if (beam1Col != null) beam1Col.enabled = true;
            if (beam2Col != null) beam2Col.enabled = true;
        }
    }
}
