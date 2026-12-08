using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

public class ExperimentArmIK : MonoBehaviour
{
    [Header("IK設定")]
    [Tooltip("LimbIK2Dが追うターゲットTransform")]
    public Transform ikTarget;

    [Tooltip("腕の付け根（upper_arm）Transform（ワールド位置計算用）")]
    public Transform shoulder;

    [Tooltip("腕全体のリーチ（upper_arm + forearm の合計長さ）。届かないときの肩移動量の計算に使用。")]
    public float totalArmLength = 10f;

    [Header("待機設定")]
    [Tooltip("待機位置へのスムーズ補間速度")]
    public float returnSpeed = 8f;

    private Vector3 _restWorldPosition;
    private Quaternion _restWorldRotation;
    private bool _initialStateSaved = false;

    private void Start()
    {
        if (ikTarget != null)
        {
            _restWorldPosition = ikTarget.position;
            _restWorldRotation = ikTarget.rotation;
            _initialStateSaved = true;
        }
    }

    /// <summary>IKターゲットを現在位置から指定ワールド座標へLerpで移動する（回転はそのまま）</summary>
    public async UniTask MoveTargetTo(Vector3 worldPos, float duration, CancellationToken token)
    {
        if (ikTarget == null) return;

        Vector3 startPos = ikTarget.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            token.ThrowIfCancellationRequested();
            float t = elapsed / duration;
            ikTarget.position = Vector3.Lerp(startPos, worldPos, t);
            // パンチの振りかぶりなどで手首がねじれないようにするため
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        ikTarget.position = worldPos;
    }

    /// <summary>IKターゲットをfromからtoへLerpでスイープする（薙ぎ払い用）</summary>
    public async UniTask SweepTarget(Vector3 from, Vector3 to, float duration, CancellationToken token)
    {
        if (ikTarget == null) return;

        ikTarget.position = from;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            token.ThrowIfCancellationRequested();
            float t = elapsed / duration;
            // 薙ぎ払いは勢いよく始まり減速させるため
            float easedT = 1f - (1f - t) * (1f - t);
            ikTarget.position = Vector3.Lerp(from, to, easedT);
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        ikTarget.position = to;
    }

    public async UniTask SweepArc(float fromAngleDeg, float toAngleDeg, float peakRadius, float endRadius, float duration, CancellationToken token)
    {
        if (ikTarget == null || shoulder == null) return;

        float elapsed = 0f;
        float startRadius = Vector3.Distance(shoulder.position, ikTarget.position);

        // 180度以上振った際に逆回転になるのを防ぐため
        float angleDiff = toAngleDeg - fromAngleDeg;

        while (elapsed < duration)
        {
            token.ThrowIfCancellationRequested();
            float t = elapsed / duration;
            float easedT = 1f - (1f - t) * (1f - t);

            // 180度以上の軌道で逆回りが発生するのを防ぐため、通常のLerpで回す
            float angle = Mathf.Lerp(fromAngleDeg, toAngleDeg, easedT);
            float rad = angle * Mathf.Deg2Rad;

            float currentRadius;
            if (easedT < 0.5f)
            {
                float subT = easedT * 2f;
                currentRadius = Mathf.Lerp(startRadius, peakRadius, subT * subT);
            }
            else
            {
                float subT = (easedT - 0.5f) * 2f;
                currentRadius = Mathf.Lerp(peakRadius, endRadius, subT);
            }

            Vector3 offset = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * currentRadius;
            ikTarget.position = shoulder.position + offset;

            // 手首の回転スナップを表現するため（前半は遅れて外へ反り、後半で巻き込む）
            float wristBaseAngle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            float wristTwist = Mathf.Lerp(-50f * Mathf.Sign(angleDiff), 50f * Mathf.Sign(angleDiff), easedT);
            float targetZ = wristBaseAngle + wristTwist;

            Vector3 restEuler = _restWorldRotation.eulerAngles;
            // 見た目のZ回転をあわせるためZを反転・補正する
            if (restEuler.y > 90f && restEuler.y < 270f)
            {
                targetZ = 180f - targetZ;
            }

            // 初期状態のX, Yの傾きを保持するため
            ikTarget.rotation = Quaternion.Euler(restEuler.x, restEuler.y, targetZ);

            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }

        float endRad = toAngleDeg * Mathf.Deg2Rad;
        Vector3 finalOffset = new Vector3(Mathf.Cos(endRad), Mathf.Sin(endRad), 0f) * endRadius;
        ikTarget.position = shoulder.position + finalOffset;

        float finalWristBase = Mathf.Atan2(finalOffset.y, finalOffset.x) * Mathf.Rad2Deg;
        float finalWristTwist = 50f * Mathf.Sign(angleDiff);
        float finalTargetZ = finalWristBase + finalWristTwist;

        Vector3 finalRestEuler = _restWorldRotation.eulerAngles;
        if (finalRestEuler.y > 90f && finalRestEuler.y < 270f)
        {
            finalTargetZ = 180f - finalTargetZ;
        }
        ikTarget.rotation = Quaternion.Euler(finalRestEuler.x, finalRestEuler.y, finalTargetZ);
    }

    public async UniTask ReturnToRest(float duration, CancellationToken token)
    {
        if (ikTarget == null || !_initialStateSaved) return;

        Vector3 startPos = ikTarget.position;
        Quaternion startRot = ikTarget.rotation;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            token.ThrowIfCancellationRequested();
            float t = elapsed / duration;
            ikTarget.position = Vector3.Lerp(startPos, _restWorldPosition, t);
            ikTarget.rotation = Quaternion.Lerp(startRot, _restWorldRotation, t);

            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, token);
        }
        ikTarget.position = _restWorldPosition;
        ikTarget.rotation = _restWorldRotation;
    }

    public void SnapToRest()
    {
        if (ikTarget == null || !_initialStateSaved) return;
        ikTarget.position = _restWorldPosition;
        ikTarget.rotation = _restWorldRotation;
    }

    public Vector3 GetTargetWorldPos() => ikTarget != null ? ikTarget.position : transform.position;
}
