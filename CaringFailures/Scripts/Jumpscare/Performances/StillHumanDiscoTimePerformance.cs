using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// ホラーではなく完全にネタに振ったイースターエッグ演出。
    /// 天井にディスコボールを出し、部屋の照明を色とりどりに巡回させ、
    /// 世話対象はその場で踊り続ける。
    ///
    /// 部屋を赤くする通常の演出とは照明の見せ方が違うため UsesDefaultRoomEffects を false にし、
    /// 照明はこの演出から JumpscareRoomLighting のディスコ用の切り替えを呼んで作る。
    /// 照明の元の値を覚える担当を分けないのが狙いで、元に戻せなくなるのを防ぐ。
    /// </summary>
    public class StillHumanDiscoTimePerformance : StillHumanPerformance
    {
        [Header("ディスコボール")]
        [Tooltip("天井に出すディスコボール。演出中だけ表示する")]
        [SerializeField] private GameObject _discoBall;

        [Tooltip("ディスコボールが回る速さ（度/秒）")]
        [SerializeField] private float _discoBallSpinSpeed = 90f;

        [Header("照明")]
        [Tooltip("部屋の照明を巡回させる色")]
        [SerializeField] private Color[] _discoColors =
        {
            new Color(1f, 0.1f, 0.3f),
            new Color(0.2f, 0.4f, 1f),
            new Color(0.2f, 1f, 0.4f),
            new Color(1f, 0.9f, 0.2f),
        };

        [Tooltip("1色あたりの切り替え時間（秒）")]
        [SerializeField] private float _colorInterval = 0.35f;

        [Tooltip("演出中の明るさの倍率")]
        [SerializeField] private float _intensityMultiplier = 1.2f;

        [Tooltip("照明の制御役。JumpscareDirector に設定しているものと同じものを指定する")]
        [SerializeField] private JumpscareRoomLighting _roomLighting;

        public override bool UsesDefaultRoomEffects => false;

        /// <summary>踊っている最中に首だけプレイヤーを追うと踊りが台無しになる</summary>
        protected override bool LooksAtPlayer => false;

        /// <summary>体で踊る演出なので、待機へ引き戻さない</summary>
        protected override bool ForcesBodyToIdle => false;

        protected override void Awake()
        {
            base.Awake();

            Assert.IsNotNull(_roomLighting, $"[{name}] JumpscareRoomLighting が未設定のため、ディスコ照明にならない。");

            if (_discoBall == null)
                Debug.LogError($"[{name}] ディスコボールが未設定のため、照明だけのディスコ演出になる。", this);
            else
                _discoBall.SetActive(false);
        }

        protected override void OnStillHumanBegin()
        {
            StillHuman.Visuals.SetPerformanceBool(StillHumanAnimHashes.Jumpscare_DiscoTime, true);

            if (_discoBall != null) _discoBall.SetActive(true);

            _roomLighting.ApplyDiscoLighting(_discoColors, _colorInterval, _intensityMultiplier);
        }

        protected override void OnStillHumanUpdate()
        {
            if (_discoBall == null) return;

            _discoBall.transform.Rotate(Vector3.up, _discoBallSpinSpeed * Time.deltaTime, Space.World);
        }

        protected override void OnStillHumanEnd()
        {
            StillHuman.Visuals.SetPerformanceBool(StillHumanAnimHashes.Jumpscare_DiscoTime, false);

            if (_discoBall != null) _discoBall.SetActive(false);

            _roomLighting.RestoreLighting();
        }
    }
}
