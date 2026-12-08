using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 掴み行動のあいだ、腕の TwoBoneIKConstraint で手をプレイヤーの位置へ固定する。
    /// 掴みアニメーションだけでは相手の立ち位置に手が合わないため、Rig で補正する
    /// （仕様書：プレイヤーを掴んで移動不可にする行動は Unity の Rig を使って腕を固定する）。
    ///
    /// 手の位置の更新は Update で行う。Rig の評価は Update と LateUpdate の間に走るため、
    /// ここで動かした位置が同じフレームのうちに腕のボーンへ反映される。
    ///
    /// 腕の Rig を持たない世話対象では、このコンポーネント自体を付けないこと。
    /// </summary>
    public class CaringTargetGrabRig : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("掴む腕の TwoBoneIKConstraint。掴んでいる間だけ weight を1へブレンドする")]
        [SerializeField] private TwoBoneIKConstraint _armConstraint;

        [Tooltip("TwoBoneIKConstraint の Target に指定した Transform。毎フレーム掴む位置へ動かす")]
        [SerializeField] private Transform _armTarget;

        [Header("掴む位置")]
        [Tooltip("掴む相手の原点から掴む位置までの高さ")]
        [SerializeField] private float _grabHeightOffset = 1.2f;

        [Tooltip("腕が伸び切らないよう、相手より手前を掴む距離")]
        [SerializeField] private float _grabInset = 0.25f;

        [Tooltip("掴み始めてから完全に腕が固定されるまでの時間（秒）")]
        [SerializeField] private float _blendDuration = 0.2f;

        [Tooltip("手の向きまで Target に合わせるか。" +
                 "このコンポーネントは Target の位置しか動かさないため、有効にすると" +
                 "手が Target の回転（多くの場合は無関係な向き）へ捻じれる。通常は切っておくこと")]
        [SerializeField] private bool _matchHandRotation = false;

        private Transform _grabbedTarget;

        /// <summary>このフレームに「掴み続ける」指示が来たか</summary>
        private bool _isHeldThisFrame;

        private float _weight;

        /// <summary>現在誰かを掴んでいるか</summary>
        public bool IsGrabbing => _grabbedTarget != null;

        /// <summary>現在の腕の固定の強さ（0＝アニメーションのまま、1＝完全に掴む位置へ）。デバッグ表示用</summary>
        public float CurrentWeight => _weight;

        private void Awake()
        {
            Assert.IsNotNull(_armConstraint, $"[{name}] TwoBoneIKConstraint が未設定のため、腕を掴む位置へ固定できない。");
            Assert.IsNotNull(_armTarget, $"[{name}] 腕の目標 Transform が未設定のため、腕を掴む位置へ固定できない。");
        }

        private void OnEnable()
        {
            _weight = 0f;
            _armConstraint.weight = 0f;
        }

        private void Start()
        {
            // RigBuilder のビルド後に、制約が実際に効く状態かを確かめる
            CaringTargetRigValidator.ValidateRuntime(_armConstraint, "掴み");
            ValidateArmConstraintData();
            ApplyRotationWeight();
        }

        /// <summary>
        /// 手の向きを Target に合わせるかどうかを制約へ反映する。
        ///
        /// このコンポーネントは Target の「位置」しか動かさないため、
        /// Target Rotation Weight が残っていると手が Target の回転へ引っぱられ、
        /// 手首から先だけがあらぬ方向へ捻じれる。既定では位置だけを使う。
        /// </summary>
        private void ApplyRotationWeight()
        {
            var data = _armConstraint.data;
            data.targetRotationWeight = _matchHandRotation ? 1f : 0f;
            _armConstraint.data = data;
        }

        /// <summary>
        /// TwoBoneIKConstraint 側の設定漏れを報告する。
        /// Root/Mid/Tip や Target が未設定だと、weight を動かしても腕はまったく動かない。
        /// </summary>
        private void ValidateArmConstraintData()
        {
            var data = _armConstraint.data;

            if (data.root == null || data.mid == null || data.tip == null)
            {
                Debug.LogError("[掴み] TwoBoneIKConstraint の Root / Mid / Tip が揃っていないため、腕がまったく動かない。" +
                               "上腕・前腕・手のボーンを指定すること。", _armConstraint);
            }

            if (data.target == null)
            {
                Debug.LogError("[掴み] TwoBoneIKConstraint の Target が未設定のため、腕がまったく動かない。", _armConstraint);
            }
            else if (data.target != _armTarget)
            {
                Debug.LogError($"[掴み] このコンポーネントが動かしている「{_armTarget.name}」と、" +
                               $"TwoBoneIKConstraint の Target「{data.target.name}」が別のオブジェクトのため、" +
                               "腕がプレイヤーへ向かわない。", _armConstraint);
            }
        }

        /// <summary>
        /// 指定した対象を掴み続ける。掴んでいる間、毎フレーム呼び続けること。
        ///
        /// 呼ばれなくなった時点で自動的に解除される作りにしている。
        /// 「掴み始めたら解除されるまで有効」にすると、解除を呼び損ねた経路が1つでもあると
        /// 腕が固定されたままになり、掴んでいないのに左腕だけ妙な動きをする状態が残ってしまう。
        /// </summary>
        public void HoldGrab(Transform target)
        {
            _grabbedTarget = target;
            _isHeldThisFrame = true;
        }

        /// <summary>掴みを終了する。腕は元のアニメーションへ戻っていく。</summary>
        public void EndGrab()
        {
            _grabbedTarget = null;
            _isHeldThisFrame = false;
        }

        private void Update()
        {
            // このフレームに掴み続ける指示が来ていなければ解除する
            if (!_isHeldThisFrame) _grabbedTarget = null;
            _isHeldThisFrame = false;

            if (_grabbedTarget != null) _armTarget.position = CalculateGrabPoint();

            float step = _blendDuration > 0f ? Time.deltaTime / _blendDuration : 1f;
            _weight = Mathf.MoveTowards(_weight, _grabbedTarget != null ? 1f : 0f, step);
            _armConstraint.weight = _weight;
        }

        /// <summary>
        /// 掴む一点を求める。相手の位置そのままだと腕が伸び切って IK が破綻するため、
        /// 自分の方向へ少しだけ手前に寄せる。
        /// </summary>
        private Vector3 CalculateGrabPoint()
        {
            Vector3 point = _grabbedTarget.position + Vector3.up * _grabHeightOffset;

            Vector3 towardSelf = transform.position - point;
            towardSelf.y = 0f;
            if (towardSelf.sqrMagnitude > 0.0001f)
            {
                point += towardSelf.normalized * _grabInset;
            }

            return point;
        }
    }
}
