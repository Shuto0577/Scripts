using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// StillHuman 固有のジャンプスケア演出の基底。
    ///
    /// 演出の中身（専用アニメーション・首の Rig）は世話対象の種類ごとに違うため、
    /// 型付きの参照をここで一度だけ解決し、各演出はそれを使うだけにする。
    /// </summary>
    public abstract class StillHumanPerformance : JumpscarePerformance
    {
        /// <summary>演出中の StillHuman。演出していない間、または種類が違う場合は null</summary>
        protected StillHumanBehaviour StillHuman { get; private set; }

        /// <summary>
        /// 演出の開始時に体を通常の待機へ引き戻すか。
        /// 演出に入った瞬間に攻撃などの単発アニメーションが再生中だと、体だけ動いたままになる。
        /// 体を使う演出（踊りなど）は false にする。
        /// </summary>
        protected virtual bool ForcesBodyToIdle => true;

        protected sealed override void OnBegin()
        {
            StillHuman = Target as StillHumanBehaviour;

            if (StillHuman == null)
            {
                Debug.LogError($"[{name}] この演出は StillHuman 専用だが、世話対象が " +
                               $"{Target.GetType().Name} のため演出を再生できない。", this);
                return;
            }

            if (ForcesBodyToIdle) StillHuman.Visuals.PlayPerformanceBaseIdle();

            OnStillHumanBegin();
        }

        protected sealed override void OnEnd()
        {
            if (StillHuman == null) return;

            OnStillHumanEnd();
            StillHuman = null;
        }

        protected sealed override void OnPerformanceUpdate()
        {
            if (StillHuman == null) return;

            OnStillHumanUpdate();
        }

        protected abstract void OnStillHumanBegin();
        protected abstract void OnStillHumanEnd();
        protected virtual void OnStillHumanUpdate() { }
    }
}
