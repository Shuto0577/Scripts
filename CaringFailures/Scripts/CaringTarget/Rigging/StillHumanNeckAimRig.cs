using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 首（Neck）の MultiAimConstraint で、顔をプレイヤーの目へ向ける StillHuman 固有の Rig。
    /// 怒り覚醒（WakeUp_angry）の叫ぶ区間だけ、クリップに置いた AnimationEvent（NeckAimStart / NeckAimEnd）でオン・オフする。
    ///
    /// 注視（CaringTargetLookAtRig）は Head を制約しているが、怒り覚醒のクリップは Head にキーフレームを持つ。
    /// Rig は Animator の後に評価されるため、Head を制約すると叫びの頭の動きが上書きされて消える。
    /// 親の Neck を向ければ、Head のキーフレームの動きを残したまま顔ごとプレイヤーへ向けられる。
    ///
    /// AnimationEvent は Animator と同じ GameObject 上のメソッドしか呼べないため、StillHuman のルートに付けること。
    /// 同じ GameObject の StillHumanNeckStretchRig が Enable / Disable というイベントを受けており、
    /// 同名のメソッドを持つと両方が呼ばれてしまうため、イベント名はそれと被らない名前にしている。
    /// </summary>
    public class StillHumanNeckAimRig : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("Neck ボーンを向ける MultiAimConstraint。Constrained Object に Neck、Source Objects に Aim Target を1つだけ登録する")]
        [SerializeField] private MultiAimConstraint _neckAimConstraint;

        [Tooltip("MultiAimConstraint の Source Objects に登録した Transform。向けている間、毎フレームプレイヤーの目の位置へ動かす")]
        [SerializeField] private Transform _aimTarget;

        [Tooltip("首を向け始める・戻すときのブレンド時間（秒）。0にすると瞬時に切り替わる")]
        [SerializeField] private float _blendDuration = 0.15f;

        [Header("調整用")]
        [Tooltip("オンの間、イベントに関係なく首をプレイヤーへ向け続ける。" +
                 "叫ぶ区間は一瞬で見た目を確かめにくいため、再生中にこれをオンにして MultiAimConstraint の Offset などを合わせる")]
        [SerializeField] private bool _holdAimForTuning;

        private BaseCaringTargetBehaviour _behaviour;
        private Transform _playerEyePoint;
        private bool _hasReportedMissingEyePoint;
        private bool _isAiming;
        private float _weight;

        /// <summary>現在の向ける強さ（0＝アニメーションのまま、1＝完全にプレイヤーを向いている）。デバッグ表示用</summary>
        public float CurrentWeight => _weight;

        private void Awake()
        {
            _behaviour = GetComponent<BaseCaringTargetBehaviour>();

            Assert.IsNotNull(_behaviour, $"[{name}] 世話対象のルートに付けないと、誰を見ればよいか決められない。");
            Assert.IsNotNull(_neckAimConstraint, $"[{name}] 首の MultiAimConstraint が未設定のため、首をプレイヤーへ向けられない。");
            Assert.IsNotNull(_aimTarget, $"[{name}] 注視点の Transform が未設定のため、首をプレイヤーへ向けられない。");
        }

        private void OnEnable()
        {
            _isAiming = false;
            _weight = 0f;
            _neckAimConstraint.weight = 0f;
        }

        private void Start()
        {
            // RigBuilder のビルド後に、制約が実際に効く状態かを確かめる
            CaringTargetRigValidator.ValidateRuntime(_neckAimConstraint, "首の注視");
        }

        /// <summary>首をプレイヤーへ向け始めます。怒り覚醒クリップの、叫び始めのフレームの AnimationEvent から呼ぶこと。</summary>
        public void NeckAimStart() => _isAiming = true;

        /// <summary>
        /// 首をアニメーションのままの向きへ戻します。怒り覚醒クリップの、叫び終わりのフレームの AnimationEvent から呼ぶこと。
        /// 叫びの途中で別の行動に切り替わるとイベントが来ないため、行動側（StillHumanAngryWakeUpState）の終了時にも呼ぶ。
        /// </summary>
        public void NeckAimEnd() => _isAiming = false;

        private void Update()
        {
            bool wantsAim = (_isAiming || _holdAimForTuning) && TryMoveAimTargetToPlayerEye();

            float step = _blendDuration > 0f ? Time.deltaTime / _blendDuration : 1f;
            _weight = Mathf.MoveTowards(_weight, wantsAim ? 1f : 0f, step);
            _neckAimConstraint.weight = _weight;
        }

        /// <summary>注視点をプレイヤーの目の位置へ動かします。目の位置が分からなければ false。</summary>
        private bool TryMoveAimTargetToPlayerEye()
        {
            if (_playerEyePoint == null) _playerEyePoint = PlayerEyePoint.Find(_behaviour.TargetPlayer);

            if (_playerEyePoint == null)
            {
                if (!_hasReportedMissingEyePoint)
                {
                    _hasReportedMissingEyePoint = true;
                    Debug.LogError($"[首の注視] プレイヤー、またはプレイヤーの子の {PlayerEyePoint.Tag} タグの付いた視点基準が見つからないため、" +
                                   "首をプレイヤーへ向けられない。", this);
                }
                return false;
            }

            _aimTarget.position = _playerEyePoint.position;
            return true;
        }
    }
}
