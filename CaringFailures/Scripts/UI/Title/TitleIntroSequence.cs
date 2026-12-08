using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 起動時だけ流すタイトルの演出。
    /// 暗い部屋 → 照明が点滅して点く → タイトル文字 → 数秒後に PressStart → 決定でメニューを出す。
    ///
    /// ゲームからタイトルへ戻ってきたときは流さず、照明を点けた状態からすぐメニューを出す。
    /// 起動してから一度流したかどうかは、シーンを読み直しても残るよう static に持つ。
    /// </summary>
    public class TitleIntroSequence : MonoBehaviour
    {
        [SerializeField] private TitleMenuController _menu;
        [SerializeField] private CareRoomTitleFlicker _careRoomFlicker;

        [Header("部屋の照明（世話部屋ではなく、手前の部屋）")]
        [Tooltip("手前の部屋の照明をまとめている親。この下にある Light をすべて入り切りする。" +
                 "世話部屋の照明が含まれない親を選ぶこと（含まれると起動時に世話部屋まで点いてしまう）")]
        [SerializeField] private GameObject _roomLightRoot;

        private Light[] _roomLights = new Light[0];
        [SerializeField] private SoundCue _flickerSound;

        [Header("PressStart")]
        [SerializeField] private TextMeshProUGUI _pressStartText;
        [Tooltip("決定キー。UI/Submit を割り当てる")]
        [SerializeField] private InputActionReference _submitAction;
        [Tooltip("クリック。UI/Click を割り当てる")]
        [SerializeField] private InputActionReference _clickAction;

        [Header("音")]
        [Tooltip("Press Start を押した後、起動時からの BGM（SceneAudio の BGM）に重ねて鳴らす曲。ゲームから戻ったときは最初から重ねる")]
        [SerializeField] private SoundCue _pressStartBgm;

        [Tooltip("Press Start を押した瞬間の音")]
        [SerializeField] private SoundCue _pressStartSe;

        [Header("タイミング（秒）")]
        [Tooltip("真っ暗なまま待つ時間")]
        [SerializeField] private float _darkDuration = 1.2f;
        [Tooltip("照明が点くまで点滅する時間")]
        [SerializeField] private float _lightFlickerDuration = 1.5f;
        [SerializeField] private float _blinkIntervalMin = 0.04f;
        [SerializeField] private float _blinkIntervalMax = 0.18f;
        [Tooltip("タイトル文字が出てから PressStart が出るまで")]
        [SerializeField] private float _pressStartDelay = 2.5f;
        [Tooltip("PressStart の明滅の速さ")]
        [SerializeField] private float _pressStartBlinkSpeed = 1f;
        [SerializeField] private float _pressStartFadeOutDuration = 0.5f;

        private static bool _hasPlayed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => _hasPlayed = false;

        private void Awake()
        {
            // 照明は数が多く名前も同じなので、1つずつ登録させず親からまとめて取る。
            // 非アクティブな子も含める（後から有効化される照明も入り切りの対象にするため）
            if (_roomLightRoot == null)
                Debug.LogError("[TitleIntro] 手前の部屋の照明の親（Room Light Root）が未設定のため、起動時の点滅が起きない。", this);
            else
                _roomLights = _roomLightRoot.GetComponentsInChildren<Light>(true);

            // 起動直後の1フレームだけ照明が点いて見えないよう、描画が始まる前に消しておく
            if (!_hasPlayed) SetRoomLights(false);
        }

        private void Start()
        {
            if (_pressStartText != null)
                _pressStartText.gameObject.SetActive(false);
            
            PlayAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid PlayAsync(CancellationToken token)
        {
            if (_hasPlayed)
            {
                BgmPlayer.Play(_pressStartBgm, BgmLayer.Overlay);
                SetRoomLights(true);
                _careRoomFlicker.Begin();
                await _menu.OpenMainMenuAsync(token);
                return;
            }

            await DelayAsync(_darkDuration, token);
            await FlickerRoomLightsAsync(token);

            // 点滅の最後の点灯と同じフレームでロゴを出す（どちらも即時処理）
            SetRoomLights(true);
            _menu.ShowLogo();

            _careRoomFlicker.Begin();

            await DelayAsync(_pressStartDelay, token);

            await WaitPressStartAsync(token);
            _hasPlayed = true;
            BgmPlayer.Play(_pressStartBgm, BgmLayer.Overlay);
            await _menu.FadeLogo(token);

            await _menu.OpenMainMenuAsync(token);
        }

        /// <summary>
        /// 点灯→消灯を繰り返し、必ず消灯で終わる。
        /// 最後が点灯で終わると、その点灯の間ロゴが出ないまま照明だけ先に点いて見えるため。
        /// 最後の点灯は呼び出し側がロゴと同時に行う。
        /// </summary>
        private async UniTask FlickerRoomLightsAsync(CancellationToken token)
        {
            float endTime = Time.unscaledTime + _lightFlickerDuration;
            while (Time.unscaledTime < endTime)
            {
                SetRoomLights(true);
                WorldSoundPlayer.Play(_flickerSound, transform.position, this);
                await DelayAsync(Random.Range(_blinkIntervalMin, _blinkIntervalMax), token);
                SetRoomLights(false);
                await DelayAsync(Random.Range(_blinkIntervalMin, _blinkIntervalMax), token);
            }
        }

        private async UniTask WaitPressStartAsync(CancellationToken token)
        {
            using var blinkCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            if (_pressStartText != null)
            {
                _pressStartText.gameObject.SetActive(true);

                BlinkPressStartAsync(blinkCts.Token).Forget();
            }

            var pressed = new UniTaskCompletionSource();
            Action<InputAction.CallbackContext> onPressed = _ => pressed.TrySetResult();
            Subscribe(_submitAction, onPressed);
            Subscribe(_clickAction, onPressed);
            try
            {
                await pressed.Task.AttachExternalCancellation(token);
                SoundEffectPlayer.Play(_pressStartSe, this);
            }
            finally
            {
                Unsubscribe(_submitAction, onPressed);
                Unsubscribe(_clickAction, onPressed);
                blinkCts.Cancel();
            }

            if (_pressStartText != null)
            {
                await _pressStartText.DOFade(0f, _pressStartFadeOutDuration)
                    .SetUpdate(true)
                    .SetLink(_pressStartText.gameObject)
                    .ToUniTask(cancellationToken: token);
                _pressStartText.gameObject.SetActive(false);
            }
        }

        private async UniTaskVoid BlinkPressStartAsync(CancellationToken token)
        {
            float startTime = Time.unscaledTime;
            while (!token.IsCancellationRequested)
            {
                // 消えた状態から始まるよう、経過時間で 0→1→0 と往復させる
                _pressStartText.alpha = Mathf.PingPong((Time.unscaledTime - startTime) * _pressStartBlinkSpeed, 1f);
                bool canceled = await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();
                if (canceled) return;
            }
        }

        private void SetRoomLights(bool isOn)
        {
            foreach (var light in _roomLights)
            {
                if (light != null) light.enabled = isOn;
            }
        }

        private static UniTask DelayAsync(float seconds, CancellationToken token)
            => UniTask.Delay(TimeSpan.FromSeconds(seconds), ignoreTimeScale: true, cancellationToken: token);

        private static void Subscribe(InputActionReference reference, Action<InputAction.CallbackContext> handler)
        {
            if (reference == null) return;
            reference.action.Enable();
            reference.action.performed += handler;
        }

        private static void Unsubscribe(InputActionReference reference, Action<InputAction.CallbackContext> handler)
        {
            if (reference == null) return;
            reference.action.performed -= handler;
        }
    }
}
