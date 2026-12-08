using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using TMPro;
using DG.Tweening;

public class TitleAnimationManager : MonoBehaviour
{
    [Header("タイトルの構成要素")]
    [SerializeField] private SpriteRenderer titleSquareNormal;
    [SerializeField] private SpriteRenderer titleSquareMasked;
    [SerializeField] private SpriteRenderer titleDeviant;
    [SerializeField] private SpriteRenderer symbolMark;
    [SerializeField] private TextMeshProUGUI pressEnterText;

    [Header("紹介動画用")]
    [Tooltip("ONにすると演出のタイミングはそのままに、電磁波と背景以外（文字・シンボル・発光・PressEnter・メニュー）を出さない")]
    [FormerlySerializedAs("hideTitleText")]
    [SerializeField] private bool introVideoMode = false;

    [Header("Deviant 発光演出")]
    [SerializeField] private DeviantGlowSequencer deviantGlowSequencer;
    [SerializeField] private float deviantGlowDelay = 0.5f;

    [Header("電磁波設定")]
    [SerializeField] private Transform shockwaveBaseTransform;
    [SerializeField] private SpriteRenderer shockwavePrefab;
    [SerializeField] private int waveCount = 3;
    [SerializeField] private float waveInterval = 0.5f;
    [SerializeField] private float expandSpeed = 10f;

    [Header("メニュー遷移設定")]
    [SerializeField] private InputActionReference submitActionRef; // InputSystemのActionMapからSubmitをバインド
    [SerializeField] private CanvasGroup mainMenuCanvasGroup;
    [SerializeField] private GameObject firstMenuButton;
    [SerializeField] private float menuFadeDuration = 0.5f;

    [Header("SE設定")]
    [SerializeField] private AudioClip pressEnterSE;
    [SerializeField] private AudioClip waveSE;

    [Header("Effect設定")]
    [SerializeField] private EffectDataSO chargeEffect;
    [SerializeField] private EffectDataSO glowEffect;

    private CancellationTokenSource _cts;
    private CancellationTokenSource _blinkCts;
    private CancellationTokenSource _skipCts;
    private bool _submitPressed;
    private bool _isPlayingSequence;

    private void Start()
    {
        _cts = new CancellationTokenSource();
        _skipCts = new CancellationTokenSource();
        InitializeStates();
        if (introVideoMode) HideTitleRenderers();

        // ロード画面が表示中なので、タイトル演出・PressEnter・メニュー表示はすべて行わない
        if (GameMaster.Instance != null && GameMaster.Instance.SkipTitleAnimation)
        {
            ApplySkippedFinalState();
            return;
        }

        if (submitActionRef != null && submitActionRef.action != null)
        {
            submitActionRef.action.Enable();
            submitActionRef.action.performed += OnSkipPerformed;
        }

        PlayTitleSequenceAsync(_cts.Token).Forget();
    }

    private void OnSkipPerformed(InputAction.CallbackContext context)
    {
        if (_isPlayingSequence && _skipCts != null)
        {
            _skipCts.Cancel();
        }
    }

    private void OnDestroy()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
        }
        if (_blinkCts != null)
        {
            _blinkCts.Cancel();
            _blinkCts.Dispose();
        }
        // 演出中に Destroy された場合のリークを防ぐ
        if (_skipCts != null)
        {
            _skipCts.Cancel();
            _skipCts.Dispose();
        }
    }

    private void InitializeStates()
    {
        // GameMasterによるシーンロード時のフェードイン処理と重複するのを防ぐため、ここでのフェードインは行わない

        if (titleSquareNormal != null) titleSquareNormal.gameObject.SetActive(false);
        if (titleSquareMasked != null) titleSquareMasked.gameObject.SetActive(false);
        if (titleDeviant != null) titleDeviant.gameObject.SetActive(false);
        if (pressEnterText != null) pressEnterText.gameObject.SetActive(false);

        if (deviantGlowSequencer != null) deviantGlowSequencer.gameObject.SetActive(false);

        if (symbolMark != null)
        {
            Color c = symbolMark.color;
            c.a = 0f;
            symbolMark.color = c;
        }

        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.alpha = 0f;
            mainMenuCanvasGroup.interactable = false;
            mainMenuCanvasGroup.blocksRaycasts = false;
        }
    }

    /// <summary>
    /// 演出側はGameObjectのSetActiveやcolorで表示を制御しているため、Rendererだけを無効化すれば演出の進行を変えずに見た目だけを消せる。
    /// </summary>
    private void HideTitleRenderers()
    {
        if (symbolMark != null) symbolMark.enabled = false;
        if (titleSquareNormal != null) titleSquareNormal.enabled = false;
        if (titleSquareMasked != null) titleSquareMasked.enabled = false;
        if (titleDeviant != null)
        {
            // Deviant の "i"（発光部分）は子オブジェクトのため、子も含めて無効化する
            foreach (SpriteRenderer r in titleDeviant.GetComponentsInChildren<SpriteRenderer>(true)) r.enabled = false;
        }
    }

    /// <summary>
    /// ロード画面の裏で状態を構築する際、アニメーションの途中経過が視認されてしまうのを防ぐため、最終表示状態へ即座に移行する。
    /// </summary>
    private void ApplySkippedFinalState()
    {

        if (titleSquareNormal != null) titleSquareNormal.gameObject.SetActive(false);
        if (titleSquareMasked != null)
        {
            titleSquareMasked.gameObject.SetActive(true);
            Color c = titleSquareMasked.color;
            c.a = 1f;
            titleSquareMasked.color = c;
        }

        // 最終表示状態におけるスプライトマスクの表示領域を確保するため
        if (shockwavePrefab != null && shockwaveBaseTransform != null)
        {
            SpriteRenderer shockwave = Instantiate(shockwavePrefab, shockwaveBaseTransform.position, Quaternion.identity);
            shockwave.transform.localScale = new Vector3(20f, 20f, 1f);
        }

        if (titleDeviant != null)
        {
            titleDeviant.gameObject.SetActive(true);
            Color c = titleDeviant.color;
            c.a = 1f;
            titleDeviant.color = c;
        }

        if (deviantGlowSequencer != null)
        {
            deviantGlowSequencer.gameObject.SetActive(true);
            deviantGlowSequencer.SkipToSteady();
        }

        if (symbolMark != null)
        {
            Color c = symbolMark.color;
            c.a = 1f;
            symbolMark.color = c;
        }

        if (pressEnterText != null) pressEnterText.gameObject.SetActive(false);

        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.alpha = 0f;
            mainMenuCanvasGroup.interactable = false;
            mainMenuCanvasGroup.blocksRaycasts = false;
        }
    }

    private async UniTask PlayTitleSequenceAsync(CancellationToken token)
    {
        _isPlayingSequence = true;
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(token, _skipCts.Token);
        var linkedToken = linkedCts.Token;

        try
        {
            // 初回起動時のフェードイン処理が完了する前に演出が進行してしまい、ユーザーが見逃すのを防ぐため
            while (GameMaster.Instance != null && GameMaster.Instance.IsTransitioning)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, linkedToken);
            }


            await UniTask.Delay(System.TimeSpan.FromSeconds(0.5f), cancellationToken: linkedToken);
            if (titleSquareNormal != null && titleSquareMasked != null)
            {
                titleSquareNormal.gameObject.SetActive(true);
                titleSquareMasked.gameObject.SetActive(true); // 電磁波演出によるマスク表示領域内でのみ可視化させるため

                float duration = 1.0f;
                float timer = 0f;
                Color colorNormal = titleSquareNormal.color;
                Color colorMasked = titleSquareMasked.color;
                colorNormal.a = 0f;
                colorMasked.a = 0f;
                titleSquareNormal.color = colorNormal;
                titleSquareMasked.color = colorMasked;

                while (timer < duration)
                {
                    timer += Time.deltaTime;
                    float alpha = Mathf.Lerp(0f, 1f, timer / duration);
                    colorNormal.a = alpha;
                    colorMasked.a = alpha;
                    titleSquareNormal.color = colorNormal;
                    titleSquareMasked.color = colorMasked;
                    await UniTask.Yield(PlayerLoopTiming.Update, linkedToken);
                }
            }


            await UniTask.Delay(System.TimeSpan.FromSeconds(1.0f), cancellationToken: linkedToken);


            AudioManager.Instance.PlaySE(waveSE);
            for (int i = 0; i < waveCount; i++)
            {
                if (shockwavePrefab != null && shockwaveBaseTransform != null)
                {
                    FireShockwave(linkedToken).Forget();
                }
                await UniTask.Delay(System.TimeSpan.FromSeconds(waveInterval), cancellationToken: linkedToken);
            }

            // 電磁波の拡大に伴うスプライトマスクの変化完了を待つため
            await UniTask.Delay(System.TimeSpan.FromSeconds(2f), cancellationToken: linkedToken);

            // Deviant出現開始直前に、titleSquareNormalの重なっていない部分が見えないよう非表示にする
            if (titleSquareNormal != null)
            {
                Color c = titleSquareNormal.color;
                c.a = 0f;
                titleSquareNormal.color = c;
                titleSquareNormal.gameObject.SetActive(false);
            }

            if (titleDeviant != null)
            {
                titleDeviant.gameObject.SetActive(true);

                titleDeviant.color = new Color(1, 1, 1, 0);
                float duration = 1f;
                float timer = 0f;
                while (timer < duration)
                {
                    timer += Time.deltaTime;
                    titleDeviant.color = new Color(1, 1, 1, timer / duration);
                    await UniTask.Yield(PlayerLoopTiming.Update, linkedToken);
                }
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(deviantGlowDelay), cancellationToken: linkedToken);

            if (deviantGlowSequencer != null)
            {
                Vector3 glowPoint = deviantGlowSequencer.transform.position;
                if (chargeEffect != null && !introVideoMode) EffectManager.Instance.PlayEffect(chargeEffect, glowPoint);
                await UniTask.Delay(System.TimeSpan.FromSeconds(0.75f), cancellationToken: linkedToken);
                if (glowEffect != null && !introVideoMode) EffectManager.Instance.PlayEffect(glowEffect, glowPoint, 50f);

                deviantGlowSequencer.gameObject.SetActive(true);
                await deviantGlowSequencer.PlayGlowSequenceAsync(linkedToken);
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(0.1f), cancellationToken: linkedToken);
            if (symbolMark != null)
            {
                float duration = 1f;
                float timer = 0f;
                Color color = symbolMark.color;
                color.a = 0f;
                symbolMark.color = color;
                while (timer < duration)
                {
                    timer += Time.deltaTime;
                    color.a = Mathf.Clamp01(timer / duration);
                    symbolMark.color = color;
                    await UniTask.Yield(PlayerLoopTiming.Update, linkedToken);
                }
                color.a = 1f;
                symbolMark.color = color;
            }

            await UniTask.Delay(System.TimeSpan.FromSeconds(1f), cancellationToken: linkedToken);
        }
        catch (OperationCanceledException)
        {
            if (token.IsCancellationRequested) throw;

            // 状態の不整合を防ぐため、スキップ時は直ちに最終状態を適用する
            if (titleSquareNormal != null && titleSquareMasked != null)
            {
                titleSquareNormal.gameObject.SetActive(false);
                titleSquareMasked.gameObject.SetActive(true);
                Color c = titleSquareMasked.color;
                c.a = 1f;
                titleSquareMasked.color = c;
            }

            // 最終表示状態におけるスプライトマスクの表示領域を確保するため
            if (shockwavePrefab != null && shockwaveBaseTransform != null)
            {
                SpriteRenderer shockwave = Instantiate(shockwavePrefab, shockwaveBaseTransform.position, Quaternion.identity);
                shockwave.transform.localScale = new Vector3(20f, 20f, 1f);
            }

            if (titleDeviant != null)
            {
                titleDeviant.gameObject.SetActive(true);
                Color c = titleDeviant.color;
                c.a = 1f;
                titleDeviant.color = c;
            }

            if (deviantGlowSequencer != null)
            {
                deviantGlowSequencer.gameObject.SetActive(true);
                deviantGlowSequencer.SkipToSteady();
            }

            if (symbolMark != null)
            {
                Color c = symbolMark.color;
                c.a = 1f;
                symbolMark.color = c;
            }
        }
        finally
        {
            _isPlayingSequence = false;
            if (submitActionRef != null && submitActionRef.action != null)
            {
                submitActionRef.action.performed -= OnSkipPerformed;
            }
            _skipCts?.Dispose();
            _skipCts = null;
        }

        // 紹介動画用では電磁波と背景だけを映すため、PressEnter以降（メニュー表示）へ進ませない
        if (introVideoMode) return;

        if (pressEnterText != null)
        {
            pressEnterText.gameObject.SetActive(true);
            _blinkCts = new CancellationTokenSource();
            BlinkPressEnterAsync(_blinkCts.Token).Forget();
        }


        await WaitForSubmitAsync(token);


        if (pressEnterSE != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySE(pressEnterSE);
        }


        var menuController = UnityEngine.Object.FindAnyObjectByType<TitleMenuController>();
        if (menuController != null)
        {
            menuController.PlayTitleBGM();
        }


        _blinkCts?.Cancel();
        _blinkCts?.Dispose();
        _blinkCts = null;

        if (pressEnterText != null)
        {
            await pressEnterText.DOFade(0f, menuFadeDuration)
                .SetUpdate(true)
                .SetLink(pressEnterText.gameObject)
                .ToUniTask(cancellationToken: token);
            pressEnterText.gameObject.SetActive(false);
        }


        if (mainMenuCanvasGroup != null)
        {
            mainMenuCanvasGroup.interactable = true;
            mainMenuCanvasGroup.blocksRaycasts = true;
            await mainMenuCanvasGroup.DOFade(1f, menuFadeDuration)
                .SetUpdate(true)
                .SetLink(mainMenuCanvasGroup.gameObject)
                .ToUniTask(cancellationToken: token);
        }


        if (firstMenuButton != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
            EventSystem.current.SetSelectedGameObject(firstMenuButton);
        }
    }

    private async UniTask FireShockwave(CancellationToken token)
    {
        SpriteRenderer shockwave = Instantiate(shockwavePrefab, shockwaveBaseTransform.position, Quaternion.identity);
        shockwave.transform.localScale = Vector3.zero;

        float duration = expandSpeed;
        float timer = 0f;

        try
        {
            while (timer < duration)
            {
                if (shockwave == null) break;

                timer += Time.deltaTime;
                float scale = Mathf.Lerp(0f, 20f, timer / duration);
                shockwave.transform.localScale = new Vector3(scale, scale, 1f);

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (OperationCanceledException)
        {

        }

        if (shockwave != null)
        {
            shockwave.transform.localScale = new Vector3(20f, 20f, 1f);
        }
    }

    private async UniTask WaitForSubmitAsync(CancellationToken token)
    {
        if (submitActionRef == null || submitActionRef.action == null) return;

        InputAction submitAction = submitActionRef.action;
        submitAction.Enable();

        _submitPressed = false;
        submitAction.performed += OnSubmitPerformed;

        try
        {

            await UniTask.WaitUntil(() => _submitPressed, cancellationToken: token);
        }
        finally
        {
            submitAction.performed -= OnSubmitPerformed;
        }
    }

    private void OnSubmitPerformed(InputAction.CallbackContext context)
    {
        _submitPressed = true;
    }

    private async UniTask BlinkPressEnterAsync(CancellationToken token)
    {
        float speed = 1.0f;
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (pressEnterText != null)
                {
                    // 一定の速度で自然なフェードイン・フェードアウトを繰り返すため
                    pressEnterText.alpha = Mathf.PingPong(Time.time * speed, 1.0f);
                }
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }
        catch (OperationCanceledException) { }
    }
}
