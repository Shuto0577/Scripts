using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 首（頭）の MultiAimConstraint で、指定された対象を一定時間だけ見つめさせる。
    ///
    /// 常にプレイヤーを見続けると、物で遊んでいる最中まで顔だけプレイヤーを向いてしまい
    /// 行動と視線が食い違う。そのため「見つめろと言われた対象を、言われた時間だけ見る」方式にし、
    /// 誰も指定されていない間はアニメーションのままの首に戻す。
    ///
    /// 見つめる指示は行動側（撫でられた・道具で遊ぶ・攻撃する等）から出す。
    ///
    /// 注視点の更新は Update で行う。Rig の評価は Update と LateUpdate の間に走るため、
    /// ここで動かした注視点が同じフレームのうちに首のボーンへ反映される
    /// （PlayerHands と同じ考え方）。
    /// </summary>
    public class CaringTargetLookAtRig : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("首・頭を向ける MultiAimConstraint。見つめている間だけ weight を1へブレンドする")]
        [SerializeField] private MultiAimConstraint _aimConstraint;

        [Tooltip("MultiAimConstraint の Source Objects に指定した Transform。毎フレームここを注視点へ動かす")]
        [SerializeField] private Transform _aimTarget;

        [Header("プレイヤーを見るとき")]
        [Tooltip("見つめる先。未設定なら、プレイヤーの子から一人称カメラの基準" +
                 "（CinemachineTarget タグ＝ FPSCameraRoot）を自動で探して目の位置を見つめる")]
        [SerializeField] private Transform _playerAimPoint;

        [Tooltip("一人称カメラの基準も見つからなかった場合にだけ使う保険の高さ。" +
                 "プレイヤーの原点から測った目の高さ。原点は足元とは限らない点に注意")]
        [SerializeField] private float _fallbackAimHeight = 0.6f;

        [Header("見つめる条件")]
        [Tooltip("これより離れた対象は見ない")]
        [SerializeField] private float _maxDistance = 12f;

        [Tooltip("正面からこの角度を超える位置にある対象は見ない（首が捻じれないようにする）")]
        [SerializeField] private float _maxAngle = 100f;

        [Tooltip("見つめ始めてから完全に首が向くまでの時間（秒）")]
        [SerializeField] private float _blendDuration = 0.35f;

        [Tooltip("一度見始めたら、最低これだけは見続ける時間（秒）。" +
                 "短いと首が向き切る前に視線が外れ、ちらっと見るだけの不自然な動きになる")]
        [SerializeField] private float _minimumLookDuration = 2.5f;

        private BaseCaringTargetBehaviour _behaviour;
        private Transform _resolvedPlayerAimPoint;
        private bool _hasSearchedAimPoint;

        /// <summary>いま見つめるよう指示されている対象。時間切れで null に戻る</summary>
        private Transform _lookTarget;

        /// <summary>対象の原点からの狙い位置のずらし（プレイヤーの目の位置を自動解決できない場合に使う）</summary>
        private Vector3 _lookOffset;

        /// <summary>行動に伴う注視かどうか。true の間は他からの注視指示で対象を奪われない</summary>
        private bool _isLocked;

        /// <summary>距離・角度・居眠りの制限を無視して見つめ続けるか（ジャンプスケア演出用）</summary>
        private bool _ignoreLookRestrictions;

        private float _lookTimer;
        private float _weight;

        /// <summary>現在の注視の強さ（0＝アニメーションのまま、1＝完全に見つめている）。デバッグ表示用</summary>
        public float CurrentWeight => _weight;

        /// <summary>いま実際に見つめているか。デバッグ表示用</summary>
        public bool IsLooking { get; private set; }

        /// <summary>
        /// 見つめる対象はあるが、首の可動域（角度）の外にあって見られていないか。
        /// 移動していない間は、行動側がこれを見て体ごと向き直る（首だけでは振り向けないため）。
        /// </summary>
        public bool IsTargetOutsideNeckAngle { get; private set; }

        /// <summary>見始めた対象を、他からの（ロックの無い）注視指示で奪わせない期限（Time.time）</summary>
        private float _holdUntil;

        /// <summary>いま見つめている対象の名前。デバッグ表示用</summary>
        public string CurrentLookTargetName => _lookTarget != null ? _lookTarget.name : "なし";

        /// <summary>いま注視している一点。デバッグ表示用</summary>
        public Vector3 CurrentAimPoint { get; private set; }

        /// <summary>首をかしげる角度が目標へ向かう速さ（度/秒）。見つめている最中に付いても、かくっと傾かないようにする</summary>
        private const float HeadTiltSpeed = 60f;

        /// <summary>MultiAimConstraint に元から入っている Offset。かしげる角度はこれに足す</summary>
        private Vector3 _baseOffset;

        /// <summary>首をかしげる回転軸（注視の向き＝ Aim Axis）。この軸の周りに回すと、向きを保ったまま首だけ傾く</summary>
        private Vector3 _tiltAxis;

        private float _targetHeadTilt;
        private float _currentHeadTilt;

        private void Awake()
        {
            _behaviour = GetComponentInParent<BaseCaringTargetBehaviour>();

            Assert.IsNotNull(_behaviour, $"[{name}] 世話対象と同じ階層に付けないと、誰を見ればよいか決められない。");
            Assert.IsNotNull(_aimConstraint, $"[{name}] MultiAimConstraint が未設定のため、首を向けられない。");
            Assert.IsNotNull(_aimTarget, $"[{name}] 注視点の Transform が未設定のため、首を向けられない。");

            if (_aimConstraint != null)
            {
                _baseOffset = _aimConstraint.data.offset;
                _tiltAxis = AxisToVector(_aimConstraint.data.aimAxis);
            }
        }

        private void OnEnable()
        {
            _weight = 0f;
            _aimConstraint.weight = 0f;
            StopLooking();
        }

        private void Start()
        {
            // RigBuilder のビルド後に、制約が実際に効く状態かを確かめる
            CaringTargetRigValidator.ValidateRuntime(_aimConstraint, "注視");
            ValidateAimConstraintData();
        }

        /// <summary>
        /// 指定した対象を一定時間見つめる。
        /// すでに同じ対象を見つめている場合は、残り時間を延長する
        /// （撫でられている間のように、毎フレーム呼び続ける使い方を想定）。
        /// </summary>
        /// <param name="lockTarget">
        /// true にすると、見終わるまで他からの注視指示で対象を奪われない。
        /// 道具で遊ぶ・攻撃するといった「その相手を見ていないと不自然な行動」で使う。
        /// </param>
        public void LookAt(Transform target, float duration, bool lockTarget = false)
        {
            LookAt(target, duration, Vector3.zero, lockTarget);
        }

        /// <summary>プレイヤーの目の位置を一定時間見つめる。</summary>
        public void LookAtPlayer(float duration, bool lockTarget = false)
        {
            var player = _behaviour.TargetPlayer;
            if (player == null) return;

            var eyePoint = ResolvePlayerAimPoint(player);
            if (eyePoint != null) LookAt(eyePoint, duration, Vector3.zero, lockTarget);
            else LookAt(player.transform, duration, Vector3.up * _fallbackAimHeight, lockTarget);
        }

        /// <summary>
        /// 注視の制限（距離・角度・居眠り）を無視するかを切り替える。
        ///
        /// 通常は首が捻じれないよう正面から一定角度・一定距離の対象しか見ないが、
        /// ジャンプスケア演出は「何があってもプレイヤーを見つめ続ける」ことが狙いなので、
        /// 演出中だけ制限を外して、背後に回られても天井に張り付いていても見つめさせる。
        /// </summary>
        public void SetIgnoreLookRestrictions(bool ignore) => _ignoreLookRestrictions = ignore;

        /// <summary>
        /// 見つめるときに首をかしげる角度を指定する（0で真っ直ぐ）。
        /// 回すのは MultiAimConstraint の Offset なので、見つめていない間（weight 0）は傾かず、
        /// 見つめ始めると weight と一緒に傾きが現れる。
        /// </summary>
        public void SetHeadTilt(float degrees) => _targetHeadTilt = degrees;

        /// <summary>見つめるのをやめる。首はアニメーションのままの向きへ戻る。</summary>
        public void StopLooking()
        {
            _lookTarget = null;
            _lookTimer = 0f;
            _isLocked = false;
            _holdUntil = 0f;
        }

        private void LookAt(Transform target, float duration, Vector3 offset, bool lockTarget)
        {
            if (target == null) return;

            // 行動に伴う注視を優先する。
            // 道具を叩いている最中に撫でられて一瞬プレイヤーを向く、といった
            // 行動と食い違う視線移動を防ぐため、ロック中は別の対象を受け付けない。
            if (_isLocked && !lockTarget && _lookTarget != target) return;

            bool isNewTarget = _lookTarget != target;
            if (isNewTarget)
            {
                // 見始めて間もない対象は、ロックの無い指示では奪わない。
                // 奪わせると、首が向き切る前に次々と目移りしてちらちら見るだけになる
                if (!lockTarget && _lookTarget != null && Time.time < _holdUntil) return;

                // 別の対象へ切り替えるときは残り時間を引き継がず、最低限見続ける時間を確保する
                _lookTimer = _minimumLookDuration;
                _holdUntil = Time.time + _minimumLookDuration;
            }

            _lookTarget = target;
            _lookOffset = offset;
            _lookTimer = Mathf.Max(_lookTimer, duration);
            _isLocked = lockTarget;
        }

        private void Update()
        {
            UpdateLookTimer();

            if (_lookTarget != null)
            {
                CurrentAimPoint = _lookTarget.position + _lookOffset;
                _aimTarget.position = CurrentAimPoint;
            }

            IsLooking = _lookTarget != null && IsWithinLookRange(CurrentAimPoint);
            IsTargetOutsideNeckAngle = _lookTarget != null && !IsLooking && IsWithinLookDistance(CurrentAimPoint);

            float step = _blendDuration > 0f ? Time.deltaTime / _blendDuration : 1f;
            _weight = Mathf.MoveTowards(_weight, IsLooking ? 1f : 0f, step);
            _aimConstraint.weight = _weight;

            UpdateHeadTilt();
        }

        private void UpdateHeadTilt()
        {
            // ジャンプスケア・ゲームオーバーの見つめは演出の絵なので、機嫌による傾きを持ち込まない
            bool inPerformance = _behaviour.IsInJumpscare || _behaviour.IsGameOverInProgress;
            float target = inPerformance ? 0f : _targetHeadTilt;

            _currentHeadTilt = Mathf.MoveTowards(_currentHeadTilt, target, HeadTiltSpeed * Time.deltaTime);
            _aimConstraint.data.offset = _baseOffset + _tiltAxis * _currentHeadTilt;
        }

        private static Vector3 AxisToVector(MultiAimConstraintData.Axis axis) => axis switch
        {
            MultiAimConstraintData.Axis.X => Vector3.right,
            MultiAimConstraintData.Axis.X_NEG => Vector3.left,
            MultiAimConstraintData.Axis.Y => Vector3.up,
            MultiAimConstraintData.Axis.Y_NEG => Vector3.down,
            MultiAimConstraintData.Axis.Z => Vector3.forward,
            _ => Vector3.back,
        };

        private void UpdateLookTimer()
        {
            if (_lookTarget == null) return;

            // 居眠り中は眼球が裏返っている想定のため見つめない（演出中は無視して見つめ続ける）
            if (!_ignoreLookRestrictions && _behaviour.StatusController.HasStatus(StatusType.Napping))
            {
                StopLooking();
                return;
            }

            _lookTimer -= Time.deltaTime;
            if (_lookTimer <= 0f) StopLooking();
        }

        /// <summary>首が無理なく向けられる位置にあるかを判定する。</summary>
        private bool IsWithinLookRange(Vector3 point)
        {
            // 演出中は首が捻じれようが構わないので、見つめることだけを優先する
            if (_ignoreLookRestrictions) return true;
            if (!IsWithinLookDistance(point)) return false;

            Vector3 toPoint = point - transform.position;
            toPoint.y = 0f;
            if (toPoint.sqrMagnitude < 0.0001f) return true;

            return Vector3.Angle(_behaviour.transform.forward, toPoint) <= _maxAngle;
        }

        private bool IsWithinLookDistance(Vector3 point)
            => (point - transform.position).sqrMagnitude <= _maxDistance * _maxDistance;

        /// <summary>
        /// プレイヤーの目の位置を表す Transform を解決する。
        /// プレイヤーの原点は足元とは限らない（このプロジェクトでは目が原点から約0.6m）ため、
        /// 高さを数値で決めると当て推量になり視線がずれる。
        /// </summary>
        private Transform ResolvePlayerAimPoint(PlayerStats player)
        {
            if (_playerAimPoint != null) return _playerAimPoint;
            if (_resolvedPlayerAimPoint != null) return _resolvedPlayerAimPoint;
            if (_hasSearchedAimPoint) return null;

            _hasSearchedAimPoint = true;

            _resolvedPlayerAimPoint = PlayerEyePoint.Find(player);
            if (_resolvedPlayerAimPoint != null) return _resolvedPlayerAimPoint;

            Debug.LogWarning($"[注視] プレイヤーに {PlayerEyePoint.Tag} タグの付いた視点基準が見つからないため、" +
                             $"原点から {_fallbackAimHeight}m 上を見つめる。視線が合わない場合は Player Aim Point に" +
                             "プレイヤーの目の位置のオブジェクトを割り当てること。", this);
            return null;
        }

        /// <summary>
        /// MultiAimConstraint 側の設定漏れを報告する。
        /// Constrained Object 未設定や Source Objects の weight が0のままだと、
        /// こちらが weight を動かしても首はまったく動かない。
        /// </summary>
        private void ValidateAimConstraintData()
        {
            var data = _aimConstraint.data;

            if (data.constrainedObject == null)
            {
                Debug.LogError("[注視] MultiAimConstraint の Constrained Object が未設定のため、首がまったく動かない。" +
                               "首または頭のボーンを指定すること。", _aimConstraint);
            }

            var sources = data.sourceObjects;
            if (sources.Count == 0)
            {
                Debug.LogError("[注視] MultiAimConstraint の Source Objects が空のため、首がまったく動かない。" +
                               $"注視点「{(_aimTarget != null ? _aimTarget.name : "未設定")}」を登録すること。", _aimConstraint);
                return;
            }

            float totalWeight = 0f;
            bool containsAimTarget = false;
            for (int i = 0; i < sources.Count; i++)
            {
                totalWeight += sources[i].weight;
                if (sources[i].transform == _aimTarget) containsAimTarget = true;
            }

            if (totalWeight <= 0f)
            {
                Debug.LogError("[注視] MultiAimConstraint の Source Objects の Weight がすべて0のため、首がまったく動かない。", _aimConstraint);
            }

            if (!containsAimTarget)
            {
                Debug.LogError($"[注視] このコンポーネントが動かしている注視点「{(_aimTarget != null ? _aimTarget.name : "未設定")}」が " +
                               "MultiAimConstraint の Source Objects に含まれていないため、首が対象を追わない。", _aimConstraint);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || _aimConstraint == null) return;

            Gizmos.color = IsLooking ? Color.green : Color.gray;
            Gizmos.DrawWireSphere(CurrentAimPoint, 0.15f);

            var constrained = _aimConstraint.data.constrainedObject;
            if (constrained != null) Gizmos.DrawLine(constrained.position, CurrentAimPoint);
        }
    }
}
