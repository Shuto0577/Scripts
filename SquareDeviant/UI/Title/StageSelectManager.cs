using UnityEngine;
using UnityEngine.SceneManagement;

public class StageSelectManager : MonoBehaviour
{
    public void LoadStage(string stageSceneName)
    {
        // ポーズ画面から遷移した際などにTime.timeScaleが0のままになり、次シーンの進行が停止する不具合を防ぐため
        Time.timeScale = 1f;
        SceneManager.LoadScene(stageSceneName);
    }

    public void OpenFeedbackForm()
    {
        Application.OpenURL("https://docs.google.com/forms/d/e/1FAIpQLScwUqL4NxiC-LJVcX2hqd4Z59qwd4uLisigwZSC7oFqEiCyCQ/viewform?usp=publish-editor");
    }

}