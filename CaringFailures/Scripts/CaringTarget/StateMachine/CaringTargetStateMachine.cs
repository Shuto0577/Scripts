using UnityEngine;

namespace CaringFailures
{
    public class CaringTargetStateMachine : MonoBehaviour
    {
        public CaringTargetState CurrentState { get; private set; }

        /// <summary>
        /// ステートの切り替えを禁止しているか。
        /// ジャンプスケア演出中は、インタラクトの反撃や居眠りの起床といった
        /// 外からの割り込みで演出が中断されないよう、切り替えそのものを止める。
        /// </summary>
        public bool IsLocked { get; private set; }

        /// <summary>
        /// 前のステートを抜けた直後、次のステートに入る前に呼ばれる。
        /// どの行動から切り替わっても必ず行う後始末（当たり判定を閉じる等）に使う。
        /// 次のステートの Enter より前なので、Enter で始めた攻撃を閉じてしまうことはない。
        /// </summary>
        public event System.Action StateExited;

        private void Update()
        {
            CurrentState?.Update();
        }

        /// <summary>
        /// ステートの切り替えを禁止する。演出用のステートへ入れてから呼ぶ。
        /// </summary>
        public void Lock() => IsLocked = true;

        /// <summary>ステートの切り替えの禁止を解除する。</summary>
        public void Unlock() => IsLocked = false;

        /// <summary>
        /// ステートを切り替える。ロック中は何もしない。
        /// 同じステートを指定した場合も Exit → Enter をやり直す。
        /// 待機のやり直しのように「同じステートへ入り直す」遷移が実際に存在し、
        /// ここで弾いてしまうと Enter が走らず、次の行動が決まらないまま停止してしまう。
        /// </summary>
        public void ChangeState(CaringTargetState newState)
        {
            if (IsLocked) return;

            CurrentState?.Exit();
            StateExited?.Invoke();
            CurrentState = newState;
            CurrentState?.Enter();
        }
    }
}
