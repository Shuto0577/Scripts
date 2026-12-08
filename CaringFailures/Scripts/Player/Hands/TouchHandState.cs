using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 設置物のスイッチ等へ手を伸ばして触れ、元の状態へ戻る手。
    /// 元の状態（掴んでいる GripPoint や素手）を持ったまま、その上へ触れる先を重ねるので、
    /// 戻るときは掴んでいた位置へ滑らかに戻る。両手持ちなら「左手は掴んだまま、右手だけ触れる」ができる。
    /// </summary>
    public sealed class TouchHandState : IHandState
    {
        private readonly IHandState _returnTo;
        private readonly Vector3 _position;
        private readonly Quaternion _rotation;

        /// <summary>触れる先へ寄っている強さ。0＝元の状態、1＝触れている</summary>
        private float _strength;

        /// <summary>触れ終えたら戻る状態</summary>
        public IHandState ReturnTo => _returnTo;

        /// <param name="returnTo">触れ終えたら戻る状態（今のこの手の状態）</param>
        /// <param name="surfaceOffset">面からどれだけ浮かせるか。手が面へめり込むのを防ぐ</param>
        /// <param name="anchor">手のひらの上方向の基準にする視点</param>
        /// <param name="palmEulerOffset">手のひらが面を向くようにする補正（手のボーンの基準がモデルによって違うため）</param>
        public TouchHandState(IHandState returnTo, Vector3 worldPoint, Vector3 worldNormal, float surfaceOffset,
            Transform anchor, Vector3 palmEulerOffset)
        {
            _returnTo = returnTo;
            Vector3 normal = worldNormal.sqrMagnitude > 0.0001f ? worldNormal.normalized : Vector3.up;
            _position = worldPoint + normal * surfaceOffset;
            _rotation = PalmToward(normal, anchor, palmEulerOffset);
        }

        public HandTarget Tick(HandTarget current, float deltaTime)
            => HandTarget.Overlay(_returnTo.Tick(current, deltaTime), _position, _rotation, _strength);

        /// <summary>手を伸ばし、届いた時点で onContact を呼び、元へ戻す。</summary>
        public async UniTask PlayAsync(float reachDuration, float returnDuration, Action onContact, CancellationToken ct)
        {
            await BlendStrength(1f, reachDuration, ct);
            onContact?.Invoke();
            await BlendStrength(0f, returnDuration, ct);
        }

        private async UniTask BlendStrength(float target, float duration, CancellationToken ct)
        {
            if (duration <= 0f)
            {
                _strength = target;
                return;
            }

            while (!Mathf.Approximately(_strength, target))
            {
                ct.ThrowIfCancellationRequested();
                _strength = Mathf.MoveTowards(_strength, target, Time.deltaTime / duration);
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
        }

        /// <summary>
        /// 面へ手のひらを向ける回転。面の法線と正対させ、モデルごとの手首の基準差は palmEulerOffset で補正する。
        /// 素手で面をなぞる手（BareHandSurfaceState）も同じ向きで面に当てる。
        /// </summary>
        public static Quaternion PalmToward(Vector3 normal, Transform anchor, Vector3 palmEulerOffset)
        {
            Vector3 forward = -normal;
            Vector3 up = anchor.up;

            // 法線と上方向が平行だとLookRotationが破綻するため、その時だけ基準を変える
            if (Mathf.Abs(Vector3.Dot(forward, up)) > 0.99f) up = anchor.forward;

            return Quaternion.LookRotation(forward, up) * Quaternion.Euler(palmEulerOffset);
        }
    }
}
