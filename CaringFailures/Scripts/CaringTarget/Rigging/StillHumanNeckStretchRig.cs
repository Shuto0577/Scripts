using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// 食事中、頭（Head）だけを餌のトレーへ伸ばす StillHuman 固有の Rig。
    /// 伸ばす先は行動側（StillHumanEatingState）が SetStretchTarget で指定する。
    ///
    /// Animator と同じ GameObject（StillHuman のルート）に付けること。
    /// 有効化・無効化を AnimationEvent から呼ぶため（AnimationEvent は Animator と同じ GameObject のメソッドしか呼べない）。
    ///
    /// 制約は MultiPositionConstraint を使う。毎フレーム目標の現在位置を読むため。
    /// TwoBoneIKConstraint（首の付け根のボーンが無く暴れる）と
    /// OverrideTransform（組んだ瞬間の位置を基準にしか動かない）では正しく動かなかった。
    /// </summary>
    public class StillHumanNeckStretchRig : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("Head ボーンの位置を追従させる MultiPositionConstraint。" +
                 "Constrained Object に Head ボーンを指定し、Source Objects に " +
                 "_neckTarget を1つだけ登録する（Weight=1、Maintain Offset は OFF）")]
        [SerializeField] private MultiPositionConstraint _headPositionConstraint;

        [Tooltip("MultiPositionConstraint の Source Objects に登録した Transform。" +
                 "有効な間、毎フレーム「伸ばす先＋Stretch Offset」の位置へ動かす。" +
                 "MultiPositionConstraint はこの Transform の現在位置を毎フレーム読むだけなので、" +
                 "アニメーションで動くボーンの子でも問題ない")]
        [SerializeField] private Transform _neckTarget;

        [Tooltip("伸ばす先（例：容器の FillPoint）の向きを基準にしたオフセット。" +
                 "トレーぎりぎりまで頭が近づきすぎる場合、Z を負の方向（手前）や " +
                 "Y を正の方向（上）に調整して止める位置を離す。" +
                 "伸ばす先の向き基準（ローカル空間）なので、容器の向きが変わっても同じ見た目を保てる")]
        [SerializeField] private Vector3 _stretchOffset = new Vector3(0f, 0.1f, -0.15f);

        [Tooltip("有効化・無効化それぞれのブレンド時間（秒）。0にすると瞬時に切り替わる")]
        [SerializeField] private float _blendDuration = 0.25f;

        /// <summary>伸ばす先。Enable が呼ばれるより前に、行動側が設定しておくこと</summary>
        private Transform _stretchTarget;

        /// <summary>いま使っているオフセット。SetStretchTarget で指定されなければ _stretchOffset</summary>
        private Vector3 _currentOffset;

        private bool _isEnabled;
        private float _weight;

        /// <summary>
        /// 伸ばしている頭のボーン（MultiPositionConstraint の Constrained Object）。
        /// 「いまの頭の位置から伸ばし始める」ような演出が始点として使う。
        /// </summary>
        public Transform Head => _headPositionConstraint.data.constrainedObject;

        /// <summary>現在の伸びの強さ（0＝アニメーションのまま、1＝完全に伸びきった状態）。デバッグ表示用</summary>
        public float CurrentWeight => _weight;

        /// <summary>いま伸ばすよう指示されているか。デバッグ表示用</summary>
        public bool IsEnabled => _isEnabled;

        private void Awake()
        {
            Assert.IsNotNull(_headPositionConstraint, $"[{name}] MultiPositionConstraint が未設定のため、頭を伸ばせない。");
            Assert.IsNotNull(_neckTarget, $"[{name}] 伸ばす先の Target Transform が未設定のため、頭を伸ばせない。");
        }

        private void OnEnable()
        {
            _weight = 0f;
            _headPositionConstraint.weight = 0f;
            _isEnabled = false;
        }

        private void Start()
        {
            // RigBuilder のビルド後に、制約が実際に効く状態かを確かめる
            CaringTargetRigValidator.ValidateRuntime(_headPositionConstraint, "首伸ばし");
            ValidateConstraintData();
        }

        /// <summary>
        /// MultiPositionConstraint 側の設定漏れを報告します。
        /// Constrained Object 未設定や Source Objects の登録漏れ・weight0だと、
        /// こちらが weight を動かしても頭はまったく動かない。
        /// </summary>
        private void ValidateConstraintData()
        {
            var data = _headPositionConstraint.data;

            if (data.constrainedObject == null)
            {
                Debug.LogError("[首伸ばし] MultiPositionConstraint の Constrained Object が未設定のため、頭がまったく動かない。" +
                               "Head ボーンを指定すること。", _headPositionConstraint);
            }

            var sources = data.sourceObjects;
            if (sources.Count == 0)
            {
                Debug.LogError("[首伸ばし] MultiPositionConstraint の Source Objects が空のため、頭がまったく動かない。" +
                               $"伸ばす先「{(_neckTarget != null ? _neckTarget.name : "未設定")}」を登録すること。", _headPositionConstraint);
                return;
            }

            float totalWeight = 0f;
            bool containsNeckTarget = false;
            for (int i = 0; i < sources.Count; i++)
            {
                totalWeight += sources[i].weight;
                if (sources[i].transform == _neckTarget) containsNeckTarget = true;
            }

            if (totalWeight <= 0f)
            {
                Debug.LogError("[首伸ばし] MultiPositionConstraint の Source Objects の Weight がすべて0のため、頭がまったく動かない。", _headPositionConstraint);
            }

            if (!containsNeckTarget)
            {
                Debug.LogError($"[首伸ばし] このコンポーネントが動かしている「{(_neckTarget != null ? _neckTarget.name : "未設定")}」が " +
                               "MultiPositionConstraint の Source Objects に含まれていないため、頭が伸ばす先へ向かわない。", _headPositionConstraint);
            }
        }

        /// <summary>
        /// 伸ばす先を指定します。Enable より前に呼ぶこと。
        /// Enable 中に呼び変えた場合も、次のフレームから新しい対象へ伸び先が切り替わります。
        /// </summary>
        public void SetStretchTarget(Transform target) => SetStretchTarget(target, _stretchOffset);

        /// <summary>
        /// 伸ばす先を、既定とは違うオフセットで指定します。
        /// 既定の Stretch Offset は餌のトレーへ伸ばす用の値なので、ジャンプスケアのように
        /// 伸ばす先の位置をそのまま使いたい場合は Vector3.zero を渡します。
        /// </summary>
        public void SetStretchTarget(Transform target, Vector3 offset)
        {
            _stretchTarget = target;
            _currentOffset = offset;
        }

        /// <summary>
        /// 頭を伸ばし始めます。食事アニメーションの特定フレームに仕込んだ AnimationEvent から
        /// 直接呼ぶこと（このコンポーネントが Animator と同じ GameObject に付いていれば、
        /// Animation の Events で Function に直接選べる）。
        /// SetStretchTarget が呼ばれていない場合、伸ばす先が無いため何もしません。
        /// </summary>
        public void Enable()
        {
            if (_stretchTarget == null)
            {
                Debug.LogWarning($"[{name}] 伸ばす先が指定されていないため、首伸ばしを開始できない。" +
                                 "先に SetStretchTarget で対象を指定すること。", this);
                return;
            }

            _isEnabled = true;
        }

        /// <summary>
        /// 頭を伸ばすのをやめます。首はアニメーションのままの動きへ戻ります。
        /// 食事アニメーションの AnimationEvent から直接呼ぶこと。
        /// </summary>
        public void Disable() => _isEnabled = false;

        private void Update()
        {
            if (_isEnabled && _stretchTarget != null)
                _neckTarget.position = _stretchTarget.TransformPoint(_currentOffset);

            float step = _blendDuration > 0f ? Time.deltaTime / _blendDuration : 1f;
            _weight = Mathf.MoveTowards(_weight, _isEnabled ? 1f : 0f, step);
            _headPositionConstraint.weight = _weight;
        }
    }
}
