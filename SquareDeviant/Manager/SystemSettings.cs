using System;

/// <summary>
/// GameMaster がJSONへシリアライズ/デシリアライズして永続化するためのDTO
/// </summary>
[Serializable]
public class SystemSettings
{
    public string localeCode = "ja";

    public float masterVolume = 1.0f;
    public float bgmVolume = 1.0f;
    public float seVolume = 1.0f;

    public bool isFullscreen = true;
    public int resolutionWidth = 1920;
    public int resolutionHeight = 1080;

    public string inputBindingOverrides = string.Empty;
}
