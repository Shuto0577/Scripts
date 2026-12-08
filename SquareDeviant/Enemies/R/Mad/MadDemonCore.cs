using UnityEngine;
using UnityEngine.UI;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace SquareWar
{
    [RequireComponent(typeof(DestructibleObject))]
    public class MadDemonCore : MonoBehaviour
    {
        [Header("外観（上半球だけ回転する）")]
        [SerializeField] private Transform hemisphereTop;

        [Header("開閉アニメーション設定")]
        [SerializeField] private float openCloseFrequency = 0.8f;
        [SerializeField] private float maxOpenAngle = 80f;
        [SerializeField] private float totalExperimentTime = 15f;

        [Header("画面グリーン演出")]
        [SerializeField] private SpriteRenderer greenOverlayRenderer;

        [Header("UI設定 (暗転用)")]
        [SerializeField] private GameObject blackoutUI;
        [SerializeField] private AudioClip[] glitchSounds;

        [Header("SE")]
        [SerializeField] private float maxVolume = 0.5f;
        [SerializeField] private float quickFadeOutTime = 0.3f;

        private Transform _playerTransform;
        private Transform _madTransform;
        private DestructibleObject _destructible;
        private bool _killTriggered = false;
        private bool _resetRequested = false;

        private AudioSource _audioSource;
        private CancellationTokenSource _audioCts;
        private CancellationTokenSource _routineCts;

        public bool IsBroken => _resetRequested;

        public System.Action OnResetRequested;
        public System.Action OnKillTriggered;

        private void Awake()
        {
            _destructible = GetComponent<DestructibleObject>();

            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = true;
            _audioSource.spatialBlend = 0;
        }

        private void OnEnable()
        {
            _killTriggered = false;
            _resetRequested = false;
            if (_destructible != null)
                _destructible.OnDestroyed += HandleReset;

            if (_audioSource != null)
            {
                _audioSource.volume = 0f;
                _audioSource.Stop();
            }
            _audioCts?.Cancel();
            _audioCts = new CancellationTokenSource();

            _routineCts?.Cancel();
            _routineCts = new CancellationTokenSource();

            if (blackoutUI != null) blackoutUI.SetActive(false);

            Shader.SetGlobalFloat("_BlockGlitchIntensity", 0f);
            Shader.SetGlobalFloat("_ScanlineIntensity", 0f);
        }

        private void OnDisable()
        {
            _routineCts?.Cancel();
            _routineCts?.Dispose();
            _routineCts = null;

            _audioCts?.Cancel();
            _audioCts?.Dispose();
            _audioCts = null;

            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.volume = 0f;
            }

            if (_destructible != null)
                _destructible.OnDestroyed -= HandleReset;
            if (greenOverlayRenderer != null)
            {
                Color c = greenOverlayRenderer.color;
                c.a = 0f;
                greenOverlayRenderer.color = c;
            }
            if (hemisphereTop != null)
                hemisphereTop.localRotation = Quaternion.identity;
            
            // 死亡演出中（_killTriggered=true）はシェーダーをリセットしない。
            // TriggerInstantKillSequence が生存中にグローバル値を管理するため。
            if (!_killTriggered)
            {
                Shader.SetGlobalFloat("_BlockGlitchIntensity", 0f);
                Shader.SetGlobalFloat("_ScanlineIntensity", 0f);
            }
        }

        public void Initialize(Transform mad, Transform player, SpriteRenderer greenOverlay, AudioClip se = null, float experimentTime = 15f)
        {
            _madTransform = mad;
            _playerTransform = player;
            greenOverlayRenderer = greenOverlay;
            totalExperimentTime = experimentTime;

            if (_audioSource != null && se != null)
            {
                _audioSource.clip = se;
                _audioSource.volume = 0f;
                _audioSource.Play();
            }

            ExperimentRoutine().Forget();
        }

        private void HandleReset()
        {
            if (!_killTriggered)
            {
                _resetRequested = true;
                OnResetRequested?.Invoke();
                QuickFadeOutAudio().Forget();
            }
        }

        private async UniTaskVoid QuickFadeOutAudio()
        {
            if (_audioSource == null || _audioCts == null) return;
            var token = _audioCts.Token;

            try
            {
                float startVol = _audioSource.volume;
                float elapsed = 0f;
                while (elapsed < quickFadeOutTime)
                {
                    elapsed += Time.deltaTime;
                    _audioSource.volume = Mathf.Lerp(startVol, 0f, elapsed / quickFadeOutTime);
                    await UniTask.Yield(token);
                }
                _audioSource.volume = 0f;
                _audioSource.Stop();
            }
            catch (System.OperationCanceledException)
            {
            }
        }

        private async UniTaskVoid ExperimentRoutine()
        {
            if (_routineCts == null) return;
            var token = _routineCts.Token;

            try
            {
                float elapsed = 0f;

                while (elapsed < totalExperimentTime && !_killTriggered)
                {
                    float dt = Time.deltaTime;
                    elapsed += dt;

                    float progress = elapsed / totalExperimentTime;

                    float currentMaxAngle = Mathf.Lerp(maxOpenAngle, 0f, progress);

                    float openFactor = (Mathf.Sin(elapsed * openCloseFrequency * Mathf.PI * 2f) + 2f) * 0.5f;
                    float currentAngle = currentMaxAngle * openFactor;

                    if (hemisphereTop != null)
                        hemisphereTop.localRotation = Quaternion.Euler(0f, 0f, -currentAngle);

                    UpdateGreenOverlay(progress);

                    // ScanlineShaderをGlobalFloatで制御(最大にすると画面が見えないので-0.25fしている)
                    Shader.SetGlobalFloat("_ScanlineIntensity", progress - 0.25f);

                    if (_madTransform != null)
                    {
                        transform.position = _madTransform.position + _madTransform.up * 1.5f;
                    }

                    if (_audioSource != null && _audioSource.isPlaying)
                    {
                        float fadeTargetTime = Mathf.Max(0.1f, totalExperimentTime - 1.0f);
                        _audioSource.volume = Mathf.Lerp(0f, maxVolume, Mathf.Min(1f, elapsed / fadeTargetTime));
                    }

                    await UniTask.Yield(token);
                }

                if (!_killTriggered && !_resetRequested)
                {
                    await ForceCloseRoutine(token);
                }
            }
            catch (System.OperationCanceledException)
            {
            }
            finally
            {
                if (!_killTriggered)
                {
                    Shader.SetGlobalFloat("_BlockGlitchIntensity", 0f);
                    Shader.SetGlobalFloat("_ScanlineIntensity", 0f);
                }
            }
        }

        private async UniTask ForceCloseRoutine(CancellationToken token)
        {
            float elapsed = 0f;
            float closeTime = 0.6f;
            float startAngle = hemisphereTop != null
                ? hemisphereTop.localRotation.eulerAngles.z
                : 0f;
            if (startAngle > 180f) startAngle -= 360f;

            while (elapsed < closeTime)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / closeTime;
                float angle = Mathf.Lerp(startAngle, 0f, t);
                if (hemisphereTop != null)
                    hemisphereTop.localRotation = Quaternion.Euler(0f, 0f, angle);
                // 閉じるアニメ中も Mad 本体への追従を継続する
                if (_madTransform != null)
                    transform.position = _madTransform.position + _madTransform.up * 1.5f;
                UpdateGreenOverlay(1f);
                await UniTask.Yield(token);
            }

            if (hemisphereTop != null)
                hemisphereTop.localRotation = Quaternion.identity;

            _killTriggered = true;
            TriggerInstantKill();
        }
        private void UpdateGreenOverlay(float dangerProgress)
        {
            if (greenOverlayRenderer == null) return;
            Color c = greenOverlayRenderer.color;
            c.a = Mathf.Clamp01(dangerProgress) * 0.8f;
            greenOverlayRenderer.color = c;
        }

        private void TriggerInstantKill()
        {
            if (_playerTransform == null) return;
            OnKillTriggered?.Invoke();
            TriggerInstantKillSequence().Forget();
        }

        private async UniTaskVoid TriggerInstantKillSequence()
        {
            var token = this.GetCancellationTokenOnDestroy();
            try
            {
                Time.timeScale = 0f;

                if (_playerTransform != null)
                {
                    var playerStatus = _playerTransform.GetComponent<CharacterStatus>();
                    if (playerStatus == null) playerStatus = _playerTransform.GetComponentInParent<CharacterStatus>();
                    if (playerStatus != null) playerStatus.SetInvincible(true);

                    var monoBehaviours = _playerTransform.GetComponents<MonoBehaviour>();
                    foreach (var mb in monoBehaviours)
                    {
                        if (mb is CharacterStatus) continue;
                        // PlayerInput を無効化すると BattleManager.StopAllEntities() 経由で
                        // GameMaster.SwitchActionMap("UI") を呼んだ際に ActionMap の切り替えが
                        // 機能せず、その後のゲームオーバーパネルで UI 選択が不可能になるため除外する
                        if (mb is UnityEngine.InputSystem.PlayerInput) continue;
                        mb.enabled = false;
                    }
                    var rb = _playerTransform.GetComponent<Rigidbody2D>();
                    if (rb != null)
                    {
                        rb.linearVelocity = Vector2.zero;
                        rb.bodyType = RigidbodyType2D.Kinematic;
                    }
                }

                Shader.SetGlobalFloat("_ScanlineIntensity", 1f);

                if (glitchSounds != null && glitchSounds.Length > 0 && AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySE(glitchSounds[Random.Range(0, glitchSounds.Length)]);
                }            

                Shader.SetGlobalFloat("_BlockGlitchIntensity", 1f);

                // BlockGlitchの演出見せのためのDelay            
                await UniTask.Delay(System.TimeSpan.FromSeconds(1.0f), ignoreTimeScale: true, cancellationToken: token);
                
                Shader.SetGlobalFloat("_BlockGlitchIntensity", 0f);
                Shader.SetGlobalFloat("_ScanlineIntensity", 0f);

                if (blackoutUI != null) blackoutUI.SetActive(true);
                
                await UniTask.Delay(System.TimeSpan.FromSeconds(1.0f), ignoreTimeScale: true, cancellationToken: token);

                if (BattleManager.Instance != null)
                {
                    BattleManager.Instance.OnPlayerDied(null, false);
                }

                if (greenOverlayRenderer != null)
                {
                    Color c = greenOverlayRenderer.color;
                    c.a = 0f;
                    greenOverlayRenderer.color = c;
                }

                // 死亡演出中は絶対にプールへ返却しない。
                // ObjectPoolManager.Release を呼ぶと OnDisable が走り、
                // blackoutUI が非表示になったりシェーダーがリセットされてしまう。
                // シーン遷移またはゲームオーバー処理でオブジェクトは破棄される。
            }
            catch (System.OperationCanceledException)
            {
            }
            finally
            {
                Shader.SetGlobalFloat("_BlockGlitchIntensity", 0f);
                Shader.SetGlobalFloat("_ScanlineIntensity", 0f);
            }
        }
    }
}
