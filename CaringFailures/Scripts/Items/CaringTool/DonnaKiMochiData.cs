using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ドンナキーモチ：インベントリで選択中、化け物をインタラクトでステータスとパラメータを表示する
    /// （仕様：Docs/ドンナキーモチ仕様書.md）。
    ///
    /// ここが持つのは「持ち方」と「化け物に使ったときの入口」だけ。
    /// スキャンの進行・画面・音は実体側の DonnaKiMochiDevice が受け持つ。
    ///
    /// 持ち方はマイクラの地図と同じ考え方で、視点の上下の角度だけで決まる（アニメーションではない）。
    /// 正面〜上を向いている間は Held Local Position / Rotation（画面の下側・画面は上向き）のまま
    /// 化け物や正面の視界を遮らず、見下ろすほど覗き込み姿勢へ寄る。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/CaringTool/DonnaKiMochi", fileName = "NewDonnaKiMochi")]
    public class DonnaKiMochiData : CaringToolData
    {
        [Header("覗き込み（見下ろしたときの持ち方）")]
        [Tooltip("見下ろしきったときのアイテム位置（視点ローカル）。画面をまっすぐ覗き込める位置にする")]
        [SerializeField] private Vector3 _peekLocalPosition = new Vector3(0f, -0.08f, 0.3f);

        [Tooltip("見下ろしきったときのアイテム角度（視点ローカル）。画面がカメラへ正対する向きにする")]
        [SerializeField, RotationField] private Quaternion _peekLocalRotation = Quaternion.identity;

        [Tooltip("視点がこの角度（度。水平が0、下向きが正）より下を向くと、覗き込み姿勢へ寄り始める")]
        [SerializeField] private float _peekStartPitch = 15f;

        [Tooltip("視点がこの角度（度）まで下を向くと、覗き込み姿勢になりきる")]
        [SerializeField] private float _peekFullPitch = 50f;

        /// <summary>スキャンは画面に映すだけで、化け物の体には触れない</summary>
        public override bool TouchesTarget => false;

        /// <summary>化け物に使うとスキャンする</summary>
        public override bool AffectsCaringTarget => true;

        public override void GetHeldLocalPose(float viewPitchDown, out Vector3 position, out Quaternion rotation)
        {
            float t = Mathf.InverseLerp(_peekStartPitch, _peekFullPitch, viewPitchDown);
            position = Vector3.Lerp(HeldLocalPosition, _peekLocalPosition, t);
            rotation = Quaternion.Slerp(HeldLocalRotation, _peekLocalRotation, t);
        }

        public override void OnUsedOnTarget(BaseCaringTargetBehaviour target, PlayerInteraction interactor)
        {
            var device = interactor.GetHeldItemComponent<DonnaKiMochiDevice>();
            if (device == null)
            {
                Debug.LogError("[DonnaKiMochiData] 手に持っている実体に DonnaKiMochiDevice が無いため、スキャンできない。" +
                               "ドンナキーモチのプレハブに付けること。");
                return;
            }

            device.Scan(target);
        }
    }
}
