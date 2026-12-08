using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// チュートリアルボスの発見状態(IsAlerted)の変化を音にする。TutorialBossController と同じ GameObject に置く。
    /// - 見つかった瞬間(IsAlerted が false → true): 発見音(画面全体に鳴る演出音)を鳴らす
    /// - 曲は持たず、追っているかを <see cref="GameBgm"/> に知らせる(追跡の曲への切り替えは GameBgm が行う)
    /// 変化は <see cref="EnemyBaseController.AlertedChanged"/> で受け取る。
    /// </summary>
    [RequireComponent(typeof(TutorialBossController))]
    public sealed class TutorialBossAlertAudio : MonoBehaviour
    {
        [Header("発見音")]
        [Tooltip("見つかった瞬間の演出音。立体音はオフにしておく")]
        [SerializeField]
        private SoundCue _discoverySound;

        private TutorialBossController _boss;

        private void Awake()
        {
            _boss = GetComponent<TutorialBossController>();
        }

        private void Start()
        {
            GameBgm.SetChasing(this, _boss.IsAlerted);
            // 開始時の状態を知らせてから変化を受け取る(それまでの変化は開始時の状態に含まれる)
            _boss.AlertedChanged += OnAlertedChanged;
        }

        private void OnDestroy()
        {
            // Start 前に破棄された場合は購読していないが、外すだけなので問題ない
            _boss.AlertedChanged -= OnAlertedChanged;
            GameBgm.SetChasing(this, false);
        }

        private void OnAlertedChanged(bool isAlerted)
        {
            if (isAlerted)
                GameAudio.PlaySe(_discoverySound, this);
            GameBgm.SetChasing(this, isAlerted);
        }
    }
}
