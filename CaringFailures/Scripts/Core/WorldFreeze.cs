using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// ゲームオーバー・クリアが確定したときに、時間・音・プレイヤー操作をまとめて止める。
    /// 暗転の裏で化け物の攻撃や音が続かないようにするため。
    /// 次のシーンへ移るときに SceneFlow が時間と音を元に戻す（プレイヤーはシーンごとに作り直される）。
    /// </summary>
    public static class WorldFreeze
    {
        public static void Freeze()
        {
            Time.timeScale = 0f;
            AudioListener.pause = true;

            var playerInput = Object.FindAnyObjectByType<PlayerInput>();
            if (playerInput != null) playerInput.DeactivateInput();
        }
    }
}
