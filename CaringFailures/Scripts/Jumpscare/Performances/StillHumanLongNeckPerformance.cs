using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 首だけを伸ばし、プレイヤーの正面へ回り込み続ける演出。
    ///
    /// 伸ばす先を毎フレーム「プレイヤーの顔の正面」へ一定スピードで近づけることで、
    /// 演出開始時は伸びていない状態から、じわじわ迫ってくる見え方にする。
    /// StillHumanNeckStretchRig が weight だけを上げる作りなので、伸ばす先を頭の現在位置から
    /// 始めないと、演出開始の瞬間に首が飛び出して見えてしまう。
    ///
    /// 首は Rig が頭ボーンの位置を直接書き換えるだけなので、壁があっても関係なくすり抜ける
    /// （仕様書どおりの挙動）。体は動かないため、常に通常の待機のままになる。
    /// </summary>
    public class StillHumanLongNeckPerformance : StillHumanPerformance
    {
        [Header("追従")]
        [Tooltip("プレイヤーの顔の位置。一人称カメラの追従先（FPSCameraRoot）を指定する")]
        [SerializeField] private Transform _playerFace;

        [Tooltip("プレイヤーの顔からどれだけ手前で止まるか（m）。0にすると顔にめり込む")]
        [SerializeField] private float _distanceFromFace = 0.45f;

        [Tooltip("首が伸びる速さ（m/秒）。プレイヤーが逃げるとこの速さで追いかけてくる")]
        [SerializeField] private float _stretchSpeed = 1.2f;

        /// <summary>
        /// Rig へ渡す「伸ばす先」。プレイヤーの顔そのものを渡すと一瞬で首が伸びきってしまうため、
        /// 一定スピードで動かす中継点をここで持つ。シーンへ置く手間を増やさないよう実行時に作る。
        /// </summary>
        private Transform _followTarget;

        protected override void Awake()
        {
            base.Awake();

            Assert.IsNotNull(_playerFace, $"[{name}] プレイヤーの顔の位置が未設定のため、首を伸ばす先が決まらない。");

            _followTarget = new GameObject($"{name}_FollowTarget").transform;
            _followTarget.SetParent(transform, worldPositionStays: false);
        }

        protected override void OnStillHumanBegin()
        {
            StillHumanNeckStretchRig rig = StillHuman.NeckStretchRig;
            if (rig == null)
            {
                Debug.LogError($"[{name}] StillHumanNeckStretchRig が見つからないため、首を伸ばせない。", this);
                return;
            }

            // 伸びていない状態から始めるため、いまの頭の位置を出発点にする
            _followTarget.position = rig.Head != null ? rig.Head.position : StillHuman.transform.position;

            // 中継点の位置をそのまま使いたいので、餌用の既定オフセットは打ち消す
            rig.SetStretchTarget(_followTarget, Vector3.zero);
            rig.Enable();
        }

        protected override void OnStillHumanUpdate()
        {
            StillHumanNeckStretchRig rig = StillHuman.NeckStretchRig;
            if (rig == null) return;

            Vector3 desired = _playerFace.position + _playerFace.forward * _distanceFromFace;
            _followTarget.position = Vector3.MoveTowards(_followTarget.position, desired, _stretchSpeed * Time.deltaTime);
        }

        protected override void OnStillHumanEnd()
        {
            StillHuman.NeckStretchRig?.Disable();
        }
    }
}
