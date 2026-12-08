using UnityEngine;

public class SceneBGMPlayer : MonoBehaviour
{
    [Header("BGM設定")]
    [Tooltip("このシーンで流したいBGMのAudioClip")]
    [SerializeField] private AudioClip sceneBGM;

    [Tooltip("フェードインにかかる時間（秒）")]
    [SerializeField] private float fadeDuration = 1.0f;

    [Tooltip("BGMの音量（0.0 ～ 1.0）")]
    [SerializeField] private float volume = 1.0f;

    private void Start()
    {

        if (sceneBGM != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBGM(sceneBGM, fadeDuration, volume);
        }
    }
}