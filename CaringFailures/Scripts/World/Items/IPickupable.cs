using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 回収ボタンでインベントリに回収できるワールドオブジェクト。
    ///
    /// インタラクト（IInteractable）とは独立した操作として扱う。
    /// そのため、素手か道具を持っているかに関わらず、インベントリに空きがあれば回収できる。
    /// ラジカセ・テレビのように単押しインタラクトに別の機能（オンオフ）が割り当てられている
    /// オブジェクトも、回収操作とは競合しない。
    /// </summary>
    public interface IPickupable
    {
        /// <summary>
        /// このオブジェクトをインベントリに回収する（拾う演出の開始）。
        /// 実際の追加はPlayerHandControllerの演出完了後に行われるため、
        /// この呼び出し自体は「演出を開始できたか」を返す。
        /// </summary>
        /// <returns>回収（拾う演出の開始）ができた場合は true</returns>
        bool TryPickUp(PlayerInteraction interactor);

        /// <summary>
        /// 回収操作のUI表示用テキスト。
        /// </summary>
        string GetPickUpPrompt();
    }
}
