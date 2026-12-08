using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ゲームオーバーを確定させる。原因はプレイヤーの体力が0になることだけ
    /// （不満度Maxは、化け物がプレイヤーを捕まえて殺しに来るきっかけであり、それ自体では終わらない）。
    ///
    /// 体力0になった瞬間にセーブを消す。化け物の攻撃で倒れた場合は、気を失う演出（PlayerFaintSequence）を
    /// 見せてから確定する。殺害演出が自前で暗転させた後（不満度Maxで捕まった場合）は、すぐ確定する。
    /// 確定では画面を暗転させ、時間と音と操作を全て止める。後ろで何かが動き続けると、暗転しているのに音や攻撃が続いてしまうため。
    /// 画面の表示は GameOverScreen が行う。
    /// </summary>
    public class GameOverHandler : MonoBehaviour
    {
        [SerializeField] private PlayerStats _playerStats;

        private PlayerFaintSequence _faintSequence;
        private bool _isGameOver;

        private void Awake()
        {
            if (_playerStats == null)
                Debug.LogError("[GameOverHandler] PlayerStats が未設定のため、体力が0になってもゲームオーバーにならない。", this);

            _faintSequence = GetComponent<PlayerFaintSequence>();
            if (_faintSequence == null)
                Debug.LogError("[GameOverHandler] 同じオブジェクトに Player Faint Sequence が無いため、" +
                               "体力0で倒れたときに気を失う演出を出さず、その場で暗転する。", this);
        }

        private void OnEnable()
        {
            if (_playerStats != null)
                _playerStats.OnDied += HandlePlayerDied;
        }

        private void OnDisable()
        {
            if (_playerStats != null)
                _playerStats.OnDied -= HandlePlayerDied;
        }

        private void OnDestroy() => GamePause.RemoveBlocker(this);

        private void HandlePlayerDied()
        {
            if (_isGameOver) return;
            _isGameOver = true;

            Debug.Log("[GameOverHandler] ゲームオーバー：体力が0になった");

            // 演出中に強制終了してもその日からやり直せないよう、何よりも先にセーブを消す
            SaveCoordinator.DeleteSave();

            // 殺害演出がすでに暗転させている（不満度Maxで捕まった）なら、気を失う演出を出しても見えない
            bool alreadyBlack = ScreenFader.Instance != null && ScreenFader.Instance.IsBlack;
            if (alreadyBlack || _faintSequence == null)
            {
                ConfirmGameOver();
                return;
            }

            FaintThenConfirmAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>
        /// 気を失う演出を見せてからゲームオーバーを確定する。
        /// 演出の間も時間は止めない（化け物が動き、音も鳴り続けるのをぼやけた視界と音で見せる）。
        /// ただし勤務時間・不満度・化け物の行動の判断・次のジャンプスケアは止める。倒れている間に退勤や不満度Maxが起きないように。
        /// </summary>
        private async UniTaskVoid FaintThenConfirmAsync(CancellationToken ct)
        {
            GameStateMachine.EndCaring();
            // ポーズ画面の裏で演出が終わってゲームオーバーになるのを防ぐ
            GamePause.AddBlocker(this);

            await _faintSequence.PlayAsync(_playerStats, ct);

            ConfirmGameOver();
        }

        private void ConfirmGameOver()
        {
            if (ScreenFader.Instance != null) ScreenFader.Instance.CutToBlack();

            WorldFreeze.Freeze();

            // 暗転と停止の後に外す。先に外すと、暗転する前の一瞬だけ素の画面と音が戻ってしまう。
            // 音量とこもりはここで戻しておかないと、ゲームオーバー画面の音までこもる
            if (_faintSequence != null) _faintSequence.EndEffects();

            GameStateMachine.Instance.TriggerGameOver();
            GamePause.RemoveBlocker(this);
        }

        public void ResetForNewStage() => _isGameOver = false;
    }
}
