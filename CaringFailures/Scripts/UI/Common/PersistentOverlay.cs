using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// シーンをまたいで使う画面（暗転・ポーズ・確認・ゲームオーバー・リザルト）をまとめて残す。
    /// 暗転は前のシーンから次のシーンへ続けて見せる必要があり、シーンごとに作り直すと途切れるため。
    ///
    /// どのシーンから再生しても使えるよう各シーンに置いておき、2つ目以降は自分ごと消える。
    /// </summary>
    public class PersistentOverlay : MonoBehaviour
    {
        private static PersistentOverlay _instance;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
