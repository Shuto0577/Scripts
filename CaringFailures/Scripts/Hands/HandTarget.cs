using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 片手の、そのフレームの追従先と Rig の weight。手のステートが毎フレーム作り、HandController が Rig へ書き込む。
    /// </summary>
    public readonly struct HandTarget
    {
        /// <summary>追従先があるか。無い間は Rig のターゲットを動かさず、weight だけを変える</summary>
        public readonly bool HasTarget;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        /// <summary>0＝ベースアニメーションのまま、1＝追従先に一致</summary>
        public readonly float Weight;

        private HandTarget(bool hasTarget, Vector3 position, Quaternion rotation, float weight)
        {
            HasTarget = hasTarget;
            Position = position;
            Rotation = rotation;
            Weight = weight;
        }

        /// <summary>何もしていない手（腕はベースアニメーション）</summary>
        public static readonly HandTarget Rest = new HandTarget(false, Vector3.zero, Quaternion.identity, 0f);

        public static HandTarget Toward(Vector3 position, Quaternion rotation, float weight)
            => new HandTarget(true, position, rotation, weight);

        /// <summary>追従先を持たず、weight だけを変える（ターゲットは前の位置のまま）</summary>
        public static HandTarget Free(HandTarget current, float weight)
            => new HandTarget(false, current.Position, current.Rotation, weight);

        /// <summary>
        /// 土台の状態（掴んでいる GripPoint 等）の上へ、別の姿勢を strength の強さで重ねる。
        /// 土台に追従先があれば位置を補間し、weight は土台のまま（掴んだ腕を離さない）。
        /// 土台に追従先が無ければ（素手）、重ねる強さがそのまま腕の介入量になる。
        /// </summary>
        public static HandTarget Overlay(HandTarget basis, Vector3 position, Quaternion rotation, float strength)
        {
            if (basis.HasTarget)
            {
                return Toward(
                    Vector3.Lerp(basis.Position, position, strength),
                    Quaternion.Slerp(basis.Rotation, rotation, strength),
                    basis.Weight);
            }
            return strength > 0f ? Toward(position, rotation, strength) : basis;
        }

        /// <summary>weight を target へ duration 秒かけて近づける。deltaTime が0なら動かさない</summary>
        public static float StepWeight(float current, float target, float duration, float deltaTime)
        {
            if (deltaTime <= 0f) return current;
            float step = duration > 0f ? deltaTime / duration : 1f;
            return Mathf.MoveTowards(current, target, step);
        }
    }
}
