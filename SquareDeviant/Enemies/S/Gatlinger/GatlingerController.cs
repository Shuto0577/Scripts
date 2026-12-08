using UnityEngine;
using Cysharp.Threading.Tasks;

public class GatlingerController : S_EnemyBaseController
{
    [Header("Gatlinger 設定")]
    public GameObject bulletPrefab;
    public float fireRate = 0.05f;
    public int baseMaxAmmo = 60;
    public float bulletSpeed = 40f;
    public float baseReloadTime = 3.5f;
    public float shootRange = 10f;
    public float optimalDistance = 8f;

    [Header("S1 設定")]
    public float s1Cooldown = 15f;
    private float _lastS1Time;

    [Header("S2 設定")]
    public float s2Cooldown = 20f;
    private float _lastS2Time;

    [Header("Audio")]
    public AudioClip shootSound;
    public AudioClip reloadStartSound;
    public AudioClip reloadingSound;
    public AudioClip reloadEndSound;

    private AudioSource _loopAudioSource;

    public int maxAmmo;
    public float reloadTime;

    protected override void OnEnable()
    {
        base.OnEnable();
        _lastS1Time = Time.time;
        _lastS2Time = Time.time;

        StopLoopSound();
    }

    protected override void Awake()
    {
        base.Awake();
        _loopAudioSource = gameObject.AddComponent<AudioSource>();
        _loopAudioSource.loop = true;
        _loopAudioSource.playOnAwake = false;
        _loopAudioSource.spatialBlend = 0f;
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void SetInitialState()
    {
        ChangeState(new GatlingerIdleState(this));
    }

    protected override void Update()
    {
        base.Update();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        StopLoopSound();
    }

    public bool CanUseS1()
    {
        return Time.time - _lastS1Time >= s1Cooldown;
    }

    public void UseS1()
    {
        _lastS1Time = Time.time;
    }

    public bool CanUseS2()
    {
        return Time.time - _lastS2Time >= s2Cooldown;
    }

    public void UseS2()
    {
        _lastS2Time = Time.time;
    }

    public override void OnParried(Vector2 knockbackForce)
    {
        ChangeState(new GatlingerStunState(this, 2.0f));
        base.OnParried(knockbackForce);
    }

    public void PlayLoopSound(AudioClip clip, float volume = 1.0f)
    {
        if (_loopAudioSource == null || clip == null) return;

        if (_loopAudioSource.clip == clip && _loopAudioSource.isPlaying)
        {
            _loopAudioSource.volume = volume;
            return;
        }

        _loopAudioSource.clip = clip;
        _loopAudioSource.volume = volume;
        _loopAudioSource.loop = true;
        _loopAudioSource.Play();
    }

    public void StopLoopSound()
    {
        if (_loopAudioSource != null)
        {
            _loopAudioSource.Stop();
            _loopAudioSource.clip = null;
            _loopAudioSource.loop = false;
        }
    }

    protected override void ApplyDifficultySettings()
    {
        maxAmmo = baseMaxAmmo;
        reloadTime = baseReloadTime;

        if (DifficultyManager.Instance == null) return;

        switch (DifficultyManager.Instance.CurrentDifficulty)
        {
            case DifficultyManager.DifficultyLevel.Easy:
                maxAmmo = (int)(baseMaxAmmo * 0.75f);
                reloadTime = baseReloadTime * 1.5f;
                break;
            case DifficultyManager.DifficultyLevel.Normal:
                break;
            case DifficultyManager.DifficultyLevel.Hard:
                maxAmmo = (int)(baseMaxAmmo * 2f);
                reloadTime = baseReloadTime * 0.5f;
                break;
        }
    }
}
