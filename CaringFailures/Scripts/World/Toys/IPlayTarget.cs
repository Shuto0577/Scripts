using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 化け物が遊びの相手にできるもの。
    /// 部屋に置く遊び道具（BaseToyBehaviour）と、レーザーポインターの光の点が実装する。
    ///
    /// 相手側が持つのは「どこを見て・どこへ近づくか」「どんな遊び方をするか」「どれだけ遊ぶか」だけ。
    /// 移動・アニメーション・遊び時間の消化は遊ぶ側のステート（StillHumanToyPlayState）が担当する。
    /// </summary>
    public interface IPlayTarget
    {
        /// <summary>見つめる・近づく先。光の点のように動き続ける場合もある。</summary>
        Transform PlayFocus { get; }

        /// <summary>
        /// まだ遊べるか。壊れた・消灯した・手から離れた場合は false。
        /// お世話部屋の外にある間も必ず false にすること（CareRoomArea で判定する）。
        /// 遊んでいる最中も毎フレーム見られるので、部屋の外へ出たらそこで遊びが終わる。
        /// </summary>
        bool CanPlay { get; }

        /// <summary>化け物がこの相手で遊ぼうとする確率（0.0〜1.0）。</summary>
        float AutonomousPlayProbability { get; }

        /// <summary>この相手で遊び続ける時間（秒）を抽選する。</summary>
        float PickPlayDuration();

        /// <summary>次に行う遊び方を抽選する。一拍ごとに呼ばれる。</summary>
        ToyPlayAction PickPlayAction();

        /// <summary>
        /// 遊ばれている間、毎フレーム呼ばれる。
        /// 「見つめている間だけ効果が出る」「反応している間ずっと効果が出る」といった
        /// 継続効果を持つ相手だけが実装する。叩かれたときの効果は OnTargetPlay が担当する。
        /// </summary>
        void OnPlayTick(BaseCaringTargetBehaviour target, ToyPlayAction action, float deltaTime);
    }
}
