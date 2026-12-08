using UnityEngine;
using UnityEngine.AI;

namespace CaringFailures
{
    /// <summary>
    /// アニメーションに焼き込まれた移動（ルートモーション）を、NavMeshAgent を通して体へ反映する。
    /// Animator と同じオブジェクトに付ける（OnAnimatorMove は Animator のオブジェクトでしか呼ばれない）。
    ///
    /// transform を直接動かさず NavMeshAgent.Move で動かすのは、NavMesh の外（壁や家具の中）へ
    /// 出ないよう押し留めるため。NavMesh は Agent の半径ぶん壁から離して焼かれているので、体も壁に埋まらない。
    ///
    /// ルートモーションは常にオンにしておき、途中で切り替えない。
    /// 舞から待機へのブレンド中などにオフへ切り替えると、取り出していた Root の移動が
    /// 見た目の姿勢に戻ってきて体が飛んで見えるおそれがあるため。
    /// Root にキーの無いクリップ（舞以外のすべて）は移動量が常に0なので、オンのままでも動きは変わらない。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class AnimatorRootMotionToAgent : MonoBehaviour
    {
        /// <summary>これより小さい移動量は「動いていない」とみなし、NavMeshAgent へ渡さない（普段の経路移動に触れないため）</summary>
        private const float MinDeltaSqr = 1e-10f;

        private Animator _animator;
        private NavMeshAgent _agent;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _agent = GetComponentInParent<NavMeshAgent>();
            if (_agent == null)
            {
                // 例外にすると同じオブジェクトの他の初期化まで巻き込みかねないため、このコンポーネントだけ止める
                Debug.LogError($"[{name}] 親に NavMeshAgent が無いため、アニメーションの移動を体へ反映できない。", this);
                enabled = false;
                return;
            }

            _animator.applyRootMotion = true;
        }

        /// <summary>
        /// このメソッドがあると Animator は体を自分で動かさなくなる（移動量は deltaPosition で受け取る）。
        /// </summary>
        private void OnAnimatorMove()
        {
            // 演出中（ジャンプスケア・ゲームオーバー）は位置を演出側が持つため、ここからは動かさない
            if (!_agent.isOnNavMesh || !_agent.updatePosition) return;

            // 高さは NavMesh（床）に任せる。上下の移動まで足すと床から浮いたり沈んだりする
            Vector3 delta = _animator.deltaPosition;
            delta.y = 0f;
            if (delta.sqrMagnitude < MinDeltaSqr) return;

            _agent.Move(delta);
        }
    }
}
