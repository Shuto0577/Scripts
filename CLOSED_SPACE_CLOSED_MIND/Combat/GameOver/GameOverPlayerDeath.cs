using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// ゲームオーバーの演出の最後に、プレイヤーを倒れた扱いにする（Timeline のシグナルから呼ぶ）。
    /// 倒れた後は、倒れた時のいつもの流れ（PlayerStatus.OnDied を受ける各部品）に任せる。
    /// 被弾ではないので、ダメージではなく <see cref="PlayerStatus.DieImmediately"/> で倒す。
    /// </summary>
    public sealed class GameOverPlayerDeath : MonoBehaviour
    {
        /// <summary>プレイヤーを倒れた扱いにする。</summary>
        public void KillPlayer()
        {
            PlayerController player = PlayerRegistry.Current;
            if (player == null || !player.TryGetComponent(out PlayerStatus status))
            {
                Debug.LogError(
                    "[ゲームオーバー] プレイヤー（PlayerStatus）が見つからないため、倒れた扱いにできません"
                );
                return;
            }
            status.DieImmediately();
        }
    }
}
