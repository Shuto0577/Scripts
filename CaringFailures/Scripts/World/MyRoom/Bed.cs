using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 自室のベッド。眠ると次のシフト（世話フェーズ）へ移る。
    ///
    /// PCで次のシフトを申請するまでは眠れない。
    /// 申請していない状態で眠れてしまうと、どのシフトで世話をするのかが決まらないため。
    /// </summary>
    public class Bed : MonoBehaviour, IInteractable
    {
        [Tooltip("シフトを申請する前に眠ろうとしたときに出す警告")]
        [SerializeField] private string _noShiftWarning = "シフトを申請するまで眠れない（PCで申請する）";

        /// <summary>
        /// 申請前でもインタラクト自体は受け付ける。受け付けないと押しても何も起きず、眠れない理由が分からないため。
        /// 理由は押したときだけ伝える（常に出すと邪魔になる）。
        /// </summary>
        public bool CanInteract(ItemData selectedItem) => true;

        /// <summary>
        /// 眠り始めたか。世話シーンの読み込み中も自室は残っていて、その間に押し直すと
        /// 日数が二重に進み、7日目が飛ばされて最終日の前にクリアになってしまう。
        /// </summary>
        private bool _isGoingToNextShift;

        public void OnInteract(PlayerInteraction interactor)
        {
            if (_isGoingToNextShift) return;

            if (ShiftScheduler.Instance == null || !ShiftScheduler.Instance.HasSelectedShift)
            {
                ScreenToast.Show(_noShiftWarning, ScreenToast.Kind.Warning);
                return;
            }
            GoToNextShiftAsync().Forget();
        }

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt()
        {
            // 眠れない理由は、押したときの通知（_noShiftWarning）でだけ伝える
            if (ShiftScheduler.Instance == null || !ShiftScheduler.Instance.HasSelectedShift)
                return "眠る";

            return $"眠る（{ShiftScheduler.Instance.SelectedOffer.ShiftName}）";
        }

        private async UniTaskVoid GoToNextShiftAsync()
        {
            if (DayCycle.Instance == null)
            {
                Debug.LogError("[Bed] DayCycle が存在しないため日数を進められない。", this);
                return;
            }

            if (SceneFlow.Instance == null)
            {
                Debug.LogError("[Bed] SceneFlow が存在しないため世話シーンへ移動できない。", this);
                return;
            }

            _isGoingToNextShift = true;
            DayCycle.Instance.AdvanceDay();

            // 7日を越えた場合は DayCycle 側でゲームクリアになっているので、世話シーンへは進まない
            if (DayCycle.Instance.CurrentDay > DayCycle.TotalDays) return;

            // 世話シーンは「ステージ準備」から始まる（照明スイッチを押すまで世話は始まらない）
            GameStateMachine.Instance?.StartGame();

            await SceneFlow.Instance.LoadCaringSceneAsync();
        }
    }
}
