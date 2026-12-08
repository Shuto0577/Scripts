using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア演出の「舞台づくり」を担当する。
    /// プレイヤーと世話対象を、その演出が決めた位置・角度へ移し、演出中は部屋から出られないようにする。
    /// 演出が終われば元の位置へ戻し、何事もなかった状態に復帰させる。
    ///
    /// 立ち位置は演出ごとに違うため JumpscarePerformance が持ち、ここは受け取って移すだけ。
    /// 演出の進行そのものは JumpscareDirector が持つ。
    /// </summary>
    public class JumpscareStage : MonoBehaviour
    {
        [Header("部屋の封鎖")]
        [Tooltip("演出中は開かないようにする出入口のドア。演出が終わると元通り開くようになる")]
        [SerializeField] private CareRoomDoor _exitDoor;

        /// <summary>演出前のプレイヤーの位置・向き。演出後にここへ戻す</summary>
        private Vector3 _playerReturnPosition;
        private Quaternion _playerReturnRotation;

        /// <summary>演出前の世話対象の位置・向き</summary>
        private Vector3 _targetReturnPosition;
        private Quaternion _targetReturnRotation;

        private Rigidbody _playerRigidbody;
        private BaseCaringTargetBehaviour _caringTarget;

        /// <summary>NavMesh の外へ置いたか。戻すときに NavMeshAgent を復帰させる必要があるかの判定に使う</summary>
        private bool _isTargetOffNavMesh;

        /// <summary>NavMesh の外へ置いたときの姿勢。毎フレーム固定し直すために覚えておく</summary>
        private Vector3 _offNavMeshPosition;
        private Quaternion _offNavMeshRotation;

        private bool _isStaged;

        private void Awake()
        {
            Assert.IsNotNull(_exitDoor, $"[{name}] 出入口のドアが未設定のため、演出中に部屋から出られてしまう。");
        }

        /// <summary>
        /// プレイヤーと世話対象を、その演出の位置へ移し、部屋を封鎖します。
        /// 画が切り替わるカメラ演出の最中に呼ぶこと（移動する瞬間が見えないようにするため）。
        /// </summary>
        public void EnterStage(BaseCaringTargetBehaviour caringTarget, Rigidbody playerRigidbody, JumpscarePerformance performance)
        {
            if (_isStaged)
            {
                Debug.LogError($"[{name}] すでに演出位置へ移動済み。二重に呼ぶと元の位置を見失う。", this);
                return;
            }

            _caringTarget = caringTarget;
            _playerRigidbody = playerRigidbody;
            _isTargetOffNavMesh = performance.PlacesTargetOffNavMesh;
            _isStaged = true;

            _playerReturnPosition = playerRigidbody.position;
            _playerReturnRotation = playerRigidbody.rotation;
            _targetReturnPosition = caringTarget.transform.position;
            _targetReturnRotation = caringTarget.transform.rotation;

            Transform playerAnchor = performance.PlayerAnchor;

            // 置き場所は演出が決める。円状に並べる演出のように、アンカーそのものではなく
            // 計算した位置へ置く場合があるため
            performance.GetCaringTargetPose(out Vector3 targetPosition, out Quaternion targetRotation);

            TeleportPlayer(playerAnchor.position, playerAnchor.rotation);

            if (_isTargetOffNavMesh) PlaceCaringTargetOffNavMesh(targetPosition, targetRotation);
            else WarpCaringTarget(targetPosition, targetRotation);

            _exitDoor.SetLocked(true);
        }

        /// <summary>
        /// プレイヤーと世話対象を演出前の位置へ戻し、封鎖を解きます。
        /// EnterStage と同じく、カメラ演出の最中に呼ぶこと。
        /// </summary>
        public void ExitStage()
        {
            if (!_isStaged) return;

            TeleportPlayer(_playerReturnPosition, _playerReturnRotation);

            // NavMesh の外へ置いていた場合は、先に NavMesh 上へ戻してからエージェントへ制御を返す
            if (_isTargetOffNavMesh)
            {
                _caringTarget.transform.SetPositionAndRotation(_targetReturnPosition, _targetReturnRotation);
                RestoreCaringTargetAgentControl();
            }

            WarpCaringTarget(_targetReturnPosition, _targetReturnRotation);

            _exitDoor.SetLocked(false);

            _isStaged = false;
            _isTargetOffNavMesh = false;
            _caringTarget = null;
            _playerRigidbody = null;
        }

        /// <summary>
        /// プレイヤーを瞬間移動させる。
        /// Rigidbody を直接書き換えないと、補間（Interpolate）が移動前後を繋いでしまい、
        /// 部屋を横切って滑っていくように見える。残り速度も消さないと着地点で流される。
        /// </summary>
        private void TeleportPlayer(Vector3 position, Quaternion rotation)
        {
            _playerRigidbody.linearVelocity = Vector3.zero;
            _playerRigidbody.angularVelocity = Vector3.zero;

            // ヨー以外を持ち込むと視点が傾くため、向きは水平成分だけ使う
            _playerRigidbody.position = position;
            _playerRigidbody.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);

            // 本体の向きは視点操作が毎ステップ書き込むため、合わせ直さないと移動前の向きへ戻される
            _playerRigidbody.GetComponent<PlayerCameraController>().SyncYawToBody();
        }

        /// <summary>
        /// 世話対象を NavMesh 上の位置へ瞬間移動させる。
        /// NavMeshAgent は transform を直接動かすと内部の位置とずれて経路が壊れるため、必ず Warp を使う。
        /// </summary>
        private void WarpCaringTarget(Vector3 position, Quaternion rotation)
        {
            if (!_caringTarget.Agent.Warp(position))
            {
                Debug.LogError($"[{name}] {position} が NavMesh 上に無いため、世話対象を移動できなかった。" +
                               "演出位置を NavMesh の上へ置くか、演出側で PlacesTargetOffNavMesh を true にすること。", this);
                return;
            }

            _caringTarget.transform.rotation = rotation;
        }

        /// <summary>
        /// 天井のように NavMesh の無い位置へ世話対象を置く。
        ///
        /// NavMeshAgent を無効化するのではなく、位置と向きの反映だけを切る。
        /// 無効化すると velocity などの参照がエラーになり、歩行速度をアニメーションへ渡している
        /// 通常処理が毎フレームエラーを出し続けてしまう。
        /// </summary>
        private void PlaceCaringTargetOffNavMesh(Vector3 position, Quaternion rotation)
        {
            NavMeshAgent agent = _caringTarget.Agent;
            agent.updatePosition = false;
            agent.updateRotation = false;

            // updateUpAxis は「NavMesh の上方向へ体を起こし続ける」設定で、既定で有効。
            // これを切らないと、天井へ逆さに置いても毎フレーム起こされて元の向きに戻ってしまう。
            agent.updateUpAxis = false;

            _offNavMeshPosition = position;
            _offNavMeshRotation = rotation;

            _caringTarget.transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>NavMeshAgent に位置と向きの制御を返します。</summary>
        private void RestoreCaringTargetAgentControl()
        {
            NavMeshAgent agent = _caringTarget.Agent;
            agent.updatePosition = true;
            agent.updateRotation = true;
            agent.updateUpAxis = true;
        }

        /// <summary>
        /// NavMesh の外へ置いた姿勢を毎フレーム固定し直します。
        ///
        /// LateUpdate ではなく Update で行うのは、Animation Rigging の評価が Update と LateUpdate の
        /// 間に走るため。LateUpdate で体の向きを直すと、注視の Rig は直す前の向きで首を計算しており、
        /// 見つめる先がずれてしまう。
        /// </summary>
        private void Update()
        {
            if (!_isStaged || !_isTargetOffNavMesh) return;

            _caringTarget.transform.SetPositionAndRotation(_offNavMeshPosition, _offNavMeshRotation);
        }
    }
}
