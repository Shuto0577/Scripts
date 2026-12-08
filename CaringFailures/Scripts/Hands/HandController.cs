using System;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace CaringFailures
{
    /// <summary>
    /// 片手分のRig（Target と MultiParentConstraint）と、その手の今の状態（IHandState）を1つ持ち、
    /// 状態が決めた追従先と weight を Rig へ書き込む。右手用・左手用で1つずつ持つ。
    ///
    /// 毎フレームの更新は持ち主が呼ぶ（アイテムの姿勢を決めたあとに呼ぶ順番が大事なため、自分では Update しない）。
    /// </summary>
    [Serializable]
    public sealed class HandController
    {
        [Tooltip("Rigのターゲット。この手用MultiParentConstraintのSource Objectに指定したTransform")]
        public Transform Target;

        [Tooltip("Rigの制約本体。手の状態に合わせてweightを0（ベースアニメーション）⇔1（追従先）で動かす")]
        public MultiParentConstraint Constraint;

        [NonSerialized] private IHandState _state;
        [NonSerialized] private HandTarget _current = HandTarget.Rest;

        public bool IsAssigned => Target != null && Constraint != null;

        public IHandState State => _state;

        /// <summary>最初の状態を入れ、腕をその場でベースアニメーションへ戻す。使い始める前に必ず呼ぶ</summary>
        public void Initialize(IHandState state)
        {
            _state = state;
            _current = HandTarget.Rest;
            if (Constraint != null) Constraint.weight = 0f;
        }

        /// <summary>状態を切り替える。weight は前の状態から途切れずに続く</summary>
        public void ChangeState(IHandState state) => _state = state;

        /// <param name="deltaTime">0 なら時間を進めず、追従先だけを今の姿勢へ合わせ直す</param>
        public void Tick(float deltaTime)
        {
            _current = _state.Tick(_current, deltaTime);

            if (Target != null && _current.HasTarget) Target.SetPositionAndRotation(_current.Position, _current.Rotation);
            if (Constraint != null) Constraint.weight = _current.Weight;
        }
    }
}
