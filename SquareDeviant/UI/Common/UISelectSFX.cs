using UnityEngine;


[RequireComponent(typeof(AudioSource))]
public class UISelectSFX : MonoBehaviour
{
    public static UISelectSFX Instance { get; private set; }

    [Header("SE設定")]
    [SerializeField] private AudioClip selectSE;
    [SerializeField] private AudioClip submitSE;
    [SerializeField] private AudioClip cancelSE;

    private AudioSource _audioSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        _audioSource = GetComponent<AudioSource>();
        _audioSource.ignoreListenerPause = true;
        _audioSource.playOnAwake = false;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlaySelectSE()
    {
        if (selectSE != null) _audioSource.PlayOneShot(selectSE);
    }

    public void PlaySubmitSE()
    {
        if (submitSE != null) _audioSource.PlayOneShot(submitSE);
    }

    public void PlayCancelSE()
    {
        if (cancelSE != null) _audioSource.PlayOneShot(cancelSE);
    }


    public void PlayOneShot(AudioClip clip)
    {
        if (clip != null) _audioSource.PlayOneShot(clip);
    }
}
