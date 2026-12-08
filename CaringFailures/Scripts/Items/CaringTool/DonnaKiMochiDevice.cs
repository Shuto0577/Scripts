using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// ドンナキーモチ本体（プレハブに付ける）。スキャンの進行と、ボタン・スキャン中の音を受け持つ。
    /// 化け物に使ったとき DonnaKiMochiData から Scan が呼ばれる。
    ///
    /// 流れ：スキャンボタンが押し込まれる → 画面に「Scanning…」（スキャン中の音）→ 結果を表示。
    /// ボタンを押す音はアイテムの「使ったときの音」（ItemData の Use Sound）が鳴らすので、ここでは鳴らさない。
    ///
    /// 結果は次のスキャンまで残す。スキャン中の再スキャンは無視し、
    /// スキャン中に持ち替えられたら（実体が無効化されたら）中止して前の結果へ戻す。
    /// </summary>
    public class DonnaKiMochiDevice : MonoBehaviour
    {
        [Header("参照")]
        [SerializeField] private DonnaKiMochiScreenView _screen;

        [Tooltip("押し込む見た目にするスキャンボタン")]
        [SerializeField] private Transform _scanButton;

        [Header("スキャン")]
        [Tooltip("「Scanning…」を出している時間（秒）")]
        [SerializeField, Min(0f)] private float _scanDuration = 1.5f;

        [Tooltip("スキャン中に鳴り続ける音")]
        [SerializeField] private SoundCue _scanningLoopSound;

        [Header("ボタンの押し込み")]
        [Tooltip("押し込んだときにボタンを動かす量（ボタンの親から見たローカル座標）。" +
                 "画面とボタンは本体のローカル -Z 側（手前）にあるので、+Z が本体へ押し込む向き")]
        [SerializeField] private Vector3 _buttonPressOffset = new Vector3(0f, 0f, 0.003f);

        [Tooltip("押し込む（戻る）のにかける時間（秒）")]
        [SerializeField, Min(0.01f)] private float _buttonPressDuration = 0.06f;

        private LoopingSound _scanningSound;
        private Vector3 _buttonRestPosition;
        private CancellationTokenSource _scanCts;
        private DonnaKiMochiScanResult _latestResult;

        private bool IsScanning => _scanCts != null;

        private void Awake()
        {
            Assert.IsNotNull(_screen, "[DonnaKiMochiDevice] 画面（DonnaKiMochiScreenView）が未設定。");
            Assert.IsNotNull(_scanButton, "[DonnaKiMochiDevice] スキャンボタンが未設定。");

            _scanningSound = new LoopingSound(gameObject);
            _buttonRestPosition = _scanButton.localPosition;
            _screen.ShowIdle();
        }

        private void OnDisable() => CancelScan();

        private void OnDestroy() => CancelScan();

        /// <summary>化け物をスキャンする。値はこの瞬間のものを写し取る</summary>
        public void Scan(BaseCaringTargetBehaviour target)
        {
            if (IsScanning) return;

            var profile = target.Parameters.SpeciesData.DonnaKiMochiProfile;
            if (profile == null)
            {
                Debug.LogError($"[DonnaKiMochiDevice] {target.name} の種類データに DonnaKiMochiProfile が未設定のため、スキャンできない。", this);
                return;
            }

            var result = DonnaKiMochiScanResult.Capture(target, profile);
            _scanCts = new CancellationTokenSource();
            RunScanAsync(result, _scanCts.Token).Forget();
        }

        private async UniTaskVoid RunScanAsync(DonnaKiMochiScanResult result, CancellationToken ct)
        {
            PressButton();
            _screen.ShowScanning();
            _scanningSound.Play(_scanningLoopSound, this);

            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(_scanDuration), cancellationToken: ct);
            }
            catch (OperationCanceledException)
            {
                // 後始末は中止した側（CancelScan）が済ませている
                return;
            }

            DisposeScanCts();
            _scanningSound.Stop();
            _latestResult = result;
            _screen.ShowResult(result);
        }

        private void PressButton()
        {
            _scanButton.DOKill();
            _scanButton.localPosition = _buttonRestPosition;
            _scanButton.DOLocalMove(_buttonRestPosition + _buttonPressOffset, _buttonPressDuration)
                .SetLoops(2, LoopType.Yoyo)
                .SetLink(gameObject);
        }

        /// <summary>スキャン中なら中止し、音・ボタン・画面をスキャン前に戻す</summary>
        private void CancelScan()
        {
            if (!IsScanning) return;

            _scanCts.Cancel();
            DisposeScanCts();

            // 無効化中はフェードが進まず鳴りかけのまま残るため、すぐ止める
            _scanningSound.StopImmediately();
            _scanButton.DOKill();
            _scanButton.localPosition = _buttonRestPosition;

            if (_latestResult != null) _screen.ShowResult(_latestResult);
            else _screen.ShowIdle();
        }

        private void DisposeScanCts()
        {
            _scanCts?.Dispose();
            _scanCts = null;
        }
    }
}
