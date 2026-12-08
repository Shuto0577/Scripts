using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace CaringFailures
{
    /// <summary>
    /// 演出で並べる「見た目だけの世話対象」。複製プレハブのルートに付ける。
    ///
    /// 複製は天井に並んでプレイヤーを首で追うだけなので、本体の AI・攻撃判定・汚れ・音などは持たせない。
    /// 本体のコンポーネントを抱えたまま止める作りだと、本体側の機能を変えるたびに複製でエラーが出るうえ、
    /// 何体も並ぶぶん重くなるため、プレハブは Animator・メッシュ・注視の Rig だけで構成する。
    ///
    /// 首の注視も本体の CaringTargetLookAtRig は使わず、MultiAimConstraint を直接動かす。
    /// CaringTargetLookAtRig は世話対象の行動（居眠り・機嫌による首の傾き・首の可動範囲）を前提にしており、
    /// 複製に持たせるとその行動の部品まで必要になるため。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class CaringTargetVisualCopy : MonoBehaviour
    {
        [Tooltip("首をプレイヤーへ向ける MultiAimConstraint（LookAtRig の下の LookAt）")]
        [SerializeField] private MultiAimConstraint _aimConstraint;

        [Tooltip("MultiAimConstraint の Source Objects に登録した注視点。毎フレームプレイヤーの目の位置へ動かす")]
        [SerializeField] private Transform _aimTarget;

        [Tooltip("首がプレイヤーへ向き切るまでの時間（秒）。本体の CaringTargetLookAtRig の Blend Duration と揃える")]
        [SerializeField, Min(0f)] private float _blendDuration = 0.35f;

        private Transform _gazeTarget;
        private float _weight;

        private void Awake()
        {
            // 待機の Blend Tree に含まれる歩行クリップの足音イベントは、受け取るコンポーネントが無いとエラーになる。
            // 複製は音を出さないので、イベントごと止める
            GetComponent<Animator>().fireEvents = false;

            if (_aimConstraint == null || _aimTarget == null)
            {
                Debug.LogError($"[{name}] Aim Constraint か Aim Target が未設定のため、複製が首でプレイヤーを追えない。", this);
                enabled = false;
            }
        }

        private void OnDisable()
        {
            _gazeTarget = null;
            _weight = 0f;
            if (_aimConstraint != null) _aimConstraint.weight = 0f;
        }

        /// <summary>首でプレイヤーの目の位置を追い始める。演出の間は距離・角度に関係なく見つめ続ける。</summary>
        public void BeginGazingAt(PlayerStats player)
        {
            if (player == null)
            {
                Debug.LogError($"[{name}] 見つめる相手が渡されなかったため、複製が首で追えない。", this);
                return;
            }

            _gazeTarget = PlayerEyePoint.Find(player);
            if (_gazeTarget != null) return;

            Debug.LogError($"[{name}] プレイヤーに {PlayerEyePoint.Tag} タグの付いた視点基準が無いため、" +
                           "プレイヤーの原点を見つめる。", this);
            _gazeTarget = player.transform;
        }

        private void Update()
        {
            if (_gazeTarget == null) return;

            _aimTarget.position = _gazeTarget.position;

            float step = _blendDuration > 0f ? Time.deltaTime / _blendDuration : 1f;
            _weight = Mathf.MoveTowards(_weight, 1f, step);
            _aimConstraint.weight = _weight;
        }
    }
}
