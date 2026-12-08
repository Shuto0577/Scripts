using UnityEngine;
using UnityEngine.Audio;
using System.Collections.Generic;
using DG.Tweening;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("オーディオミキサー")]
    [Tooltip("作成したAudioMixerの『SE』グループをここにアタッチしてください")]
    [SerializeField] private AudioMixerGroup seMixerGroup;
    [SerializeField] private AudioMixerGroup bgmMixerGroup;
    [Tooltip("MasterVolume / BGMVolume / SEVolume がExposed Parameterとして登録されたルートのAudioMixerをアタッチしてください")]
    [SerializeField] private AudioMixer masterMixer;

    private const string MixerParamMaster = "Master_Volume";
    private const string MixerParamBGM    = "BGM_Volume";
    private const string MixerParamSE     = "SE_Volume";

    [Header("単発SE用プーリング設定")]
    [Tooltip("同時に鳴らせる単発SEの最大数（余裕を持って増やしました）")]
    [SerializeField] private int sePoolSize = 20;

    // SE同時再生時の音切れを防ぐため、複数のAudioSourceをプーリングして使い回す
    private List<AudioSource> _seSourcePool = new List<AudioSource>();
    private AudioSource _bgmAudioSource;

    private AudioSource _loopAudioSource;

    private float _nextPitch = 1.0f;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            InitializeAudioSources();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void InitializeAudioSources()
    {
        _bgmAudioSource = gameObject.AddComponent<AudioSource>();
        _bgmAudioSource.loop = true;
        _bgmAudioSource.playOnAwake = false;
        if (bgmMixerGroup != null) _bgmAudioSource.outputAudioMixerGroup = bgmMixerGroup;

        // BGMとは別に、環境音等のループ再生を独立して制御するため専用のSourceを用意する
        _loopAudioSource = gameObject.AddComponent<AudioSource>();
        _loopAudioSource.playOnAwake = false;
        if (seMixerGroup != null) _loopAudioSource.outputAudioMixerGroup = seMixerGroup;

        for (int i = 0; i < sePoolSize; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            if (seMixerGroup != null) src.outputAudioMixerGroup = seMixerGroup;
            _seSourcePool.Add(src);
        }
    }


    public void PlayBGM(AudioClip clip, float duration = 1.0f, float volume = 1.0f)
    {
        if (clip == null) return;

        // 重複フェードによる音量異常を防ぐため、既存のTweenを確実に破棄する
        _bgmAudioSource.DOKill();

        if (_bgmAudioSource.clip == clip)
        {
            if (!_bgmAudioSource.isPlaying) _bgmAudioSource.Play();
            _bgmAudioSource.DOFade(volume, duration).SetUpdate(true);
        }
        else
        {
            _bgmAudioSource.volume = 0f;
            _bgmAudioSource.clip = clip;
            _bgmAudioSource.Play();
            _bgmAudioSource.DOFade(volume, duration).SetUpdate(true);
        }
    }

    public void StopBGM(float duration = 1.0f)
    {
        _bgmAudioSource.DOFade(0f, duration).SetUpdate(true).OnComplete(() => _bgmAudioSource.Stop());
    }

    public void PlaySE(AudioClip clip)
    {
        PlaySE(clip, 1.0f);
    }

    public void PlaySE(AudioClip clip, float volumeScale)
    {
        if (clip == null) return;

        AudioSource freeSource = GetFreeAudioSource();

        freeSource.pitch = _nextPitch;
        freeSource.PlayOneShot(clip, volumeScale);

        // ピッチ変更が後続のSE再生に波及する副作用を防ぐため、使用後に即座にリセットする
        _nextPitch = 1.0f;
    }

    private AudioSource GetFreeAudioSource()
    {
        foreach (var src in _seSourcePool)
        {
            if (!src.isPlaying) return src;
        }

        // 全プールが使用中の場合は、例外回避と処理落ち防止を優先しインデックス0を強制再利用する
        return _seSourcePool[0];
    }

    public void Pitch(float pitch)
    {
        _nextPitch = pitch;
    }

    // 音量設定（設定パネル / 初期化から呼ばれる）

    /// <summary>
    /// 0〜1の線形スケール音量をAudioMixerのExposed Parameterに反映します。
    /// GameMaster.ApplyAudioSettings() および SettingsController から呼ばれます。
    /// </summary>
    public void ApplyVolume(float master, float bgm, float se)
    {
        if (masterMixer != null)
        {
            masterMixer.SetFloat(MixerParamMaster, LinearToDecibel(master));
            masterMixer.SetFloat(MixerParamBGM,    LinearToDecibel(bgm));
            masterMixer.SetFloat(MixerParamSE,     LinearToDecibel(se));
        }
        else
        {
            float bgmVol = Mathf.Clamp01(bgm * master);
            float seVol  = Mathf.Clamp01(se  * master);

            if (_bgmAudioSource  != null) _bgmAudioSource.volume  = bgmVol;
            if (_loopAudioSource != null) _loopAudioSource.volume = seVol;
            foreach (var src in _seSourcePool)
                if (src != null) src.volume = seVol;
        }
    }

    private static float LinearToDecibel(float linear)
        => linear > 0.0001f ? Mathf.Log10(linear) * 20f : -80f;

    public void SetLoopSound(AudioClip clip)
    {
        SetLoopSound(clip, 1.0f);
    }

    public void SetLoopSound(AudioClip clip, float volumeScale)
    {
        _loopAudioSource.clip = clip;
        _loopAudioSource.loop = true;
        _loopAudioSource.volume = volumeScale;
        _loopAudioSource.Play();
    }

    public void StopLoopSound(AudioClip clip)
    {
        _loopAudioSource.Stop();
    }

    public void StopAllSounds()
    {
        if (_loopAudioSource != null) _loopAudioSource.Stop();

        if (_bgmAudioSource != null) _bgmAudioSource.Stop();

        foreach (var src in _seSourcePool)
        {
            if (src != null) src.Stop();
        }
    }
}
