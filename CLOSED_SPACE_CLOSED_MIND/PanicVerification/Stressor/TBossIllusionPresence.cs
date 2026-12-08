using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 幻影がいる間（突っ込んでくる幻影の演出の最中、または偽物が出ている間）だけ、本物に次のことをさせる。
    ///   - 目をゆっくり点滅させる（本物を見分ける手がかり。光り続けるとすぐ分かるため、間隔をばらつかせる）
    ///   - プレイヤーを見失わない（見失って捜索・巡回へ移ると、幻影と一緒に追い込む演出が台無しになるため）
    /// 煙に消えている間は点滅を止める（目だけが宙に光らないように）。
    /// </summary>
    public sealed class TBossIllusionPresence : MonoBehaviour
    {
        [SerializeField]
        private TutorialBossController _boss;

        [SerializeField]
        private TBossIllusionPhase _phase;

        [SerializeField]
        private TBossFakeSpawner _fakeSpawner;

        [Header("本物の目（ゆっくり点滅）")]
        [Tooltip("1回光っている時間（秒）")]
        [SerializeField]
        [Min(0.05f)]
        private float _blinkOnSeconds = 0.4f;

        [Tooltip("消えている時間の最小（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _blinkOffSecondsMin = 2f;

        [Tooltip("消えている時間の最大（秒）")]
        [SerializeField]
        [Min(0.1f)]
        private float _blinkOffSecondsMax = 3f;

        private TutorialBossEyeGlint _eyeGlint;
        private PanicStressorBlink _blink;
        private bool _wasPresent;

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: ボス（_boss）が未設定です");
            Assert.IsNotNull(_phase, $"{name}: 突っ込んでくる幻影の演出（_phase）が未設定です");
            Assert.IsNotNull(_fakeSpawner, $"{name}: 偽物を出す部品（_fakeSpawner）が未設定です");
            _blink = new PanicStressorBlink(
                _blinkOnSeconds,
                _blinkOffSecondsMin,
                _blinkOffSecondsMax,
                new System.Random()
            );
        }

        // ボスは戦闘エリアに入るまで非アクティブなので、同じ GameObject の部品を直接取る
        private void Start()
        {
            _eyeGlint = _boss.GetComponent<TutorialBossEyeGlint>();
            Assert.IsNotNull(
                _eyeGlint,
                $"{_boss.name}: TutorialBossEyeGlint が無く、本物の目を光らせられません"
            );
        }

        private void Update()
        {
            bool isPresent = _phase.IsRunning || _fakeSpawner.HasFake;
            if (isPresent != _wasPresent)
            {
                _wasPresent = isPresent;
                _boss.KeepsPlayerTracked = isPresent;
                _blink.Restart();
                _eyeGlint.SetSustain(false);
            }

            if (!isPresent)
                return;

            if (_boss.IsInSmokeAmbush)
            {
                _eyeGlint.SetSustain(false);
                return;
            }
            if (_blink.Tick(Time.deltaTime))
            {
                _eyeGlint.SetSustain(_blink.IsOn);
            }
        }
    }
}
