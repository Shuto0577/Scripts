using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

namespace CaringFailures
{
    /// <summary>
    /// 1日終了時の給与集計を表示するUIコンポーネント。
    /// 計算ロジックは StageSession が担当し、このクラスは受け取った値を表示するだけです。
    ///
    /// 退勤したら、まず画面をゆっくり暗転させ、真っ暗になってから集計をフェードインで出す。
    /// いきなり表示すると、それまでの不気味な雰囲気が途切れてしまうため。
    /// 自室へ進むときも集計だけを消して暗いまま移る（明るい部屋が一瞬見えないようにする）。
    /// </summary>
    public class DaySummaryUI : MonoBehaviour

    {
        [Header("UI Elements")]
        [SerializeField] private TMP_Text _basePayText;
        [SerializeField] private TMP_Text _dissatisfactionPenaltyText;
        [SerializeField] private TMP_Text _totalPayText;
        [SerializeField] private GameObject _summaryPanel;

        [Header("演出")]
        [Tooltip("画面全体を覆う暗幕。退勤したら真っ黒になるまでフェードさせる")]
        [SerializeField] private Image _dimmer;
        [Tooltip("集計の窓。暗転し終えてからフェードインさせる")]
        [SerializeField] private CanvasGroup _windowGroup;
        [Tooltip("「自室へ戻る」ボタン。集計が出たら選んでおく")]
        [SerializeField] private Button _nextButton;
        [SerializeField] private float _blackoutDuration = 1.2f;
        [SerializeField] private float _windowFadeDuration = 0.8f;
        [Tooltip("集計の窓が出てくるときに、下から持ち上がる量")]
        [SerializeField] private float _windowRise = 30f;

        private bool _isProceeding;

        /// <summary>
        /// 集計の入れ物は最初は隠しておく。
        /// Start ではなく Awake で隠すのは、Canvas ごと非アクティブで置かれていた場合に、
        /// 表示した直後に遅れて呼ばれる Start が入れ物を隠し直してしまうため。
        /// </summary>
        private void Awake()
        {
            if (_summaryPanel != null)
            {
                _summaryPanel.SetActive(false);
            }

            if (_dimmer == null || _windowGroup == null)

                Debug.LogError("[DaySummaryUI] 暗幕（Dimmer）か集計の窓（Window Group）が未設定のため、暗転の演出ができない。" +
                               "インスペクタで割り当てること。", this);
        }

        /// <summary>
        /// 1日の終了時に StageSession から呼び出され、計算済みの給与情報を表示します。
        /// このメソッドはUIの表示のみを担当します（所持金の加算は行いません）。
        /// </summary>
        /// <param name="pay">支払われる給与（StageSessionが計算済み）</param>
        /// <param name="dissatisfaction">最終不満度</param>
        public void ShowSummary(float pay, float dissatisfaction)
        {
            ActivateInactiveAncestors();

            // 集計を見ている間は、プレイヤーを動かさずにボタンを押せるようにする。
            // プレイヤーは自室へ移るとシーンごと破棄されるので、解除はしない
            PlayerControlLock.Acquire(this);

            float basePay = 1000f; // 表示用の基本給（StageSession.BasePay と合わせる）
            float penalty = basePay - pay; // ペナルティ = 基本給 - 実際の給与

            if (_basePayText != null)
                _basePayText.text = $"基本給: {basePay:F0} G";

            if (_dissatisfactionPenaltyText != null)
                _dissatisfactionPenaltyText.text = $"不満度ペナルティ (-{penalty:F0}): 不満度 {Mathf.CeilToInt(dissatisfaction)}";

            if (_totalPayText != null)
                _totalPayText.text = $"本日の給与: {pay:F0} G";

            Debug.Log($"[DaySummaryUI] 表示: 最終不満度={dissatisfaction:F0}, 給与={pay:F0}G");

            ShowSequenceAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid ShowSequenceAsync(CancellationToken token)
        {
            if (_summaryPanel != null) _summaryPanel.SetActive(true);
            if (_dimmer == null || _windowGroup == null) return;

            var windowRect = (RectTransform)_windowGroup.transform;

            Vector2 windowPosition = windowRect.anchoredPosition;

            _windowGroup.alpha = 0f;
            _windowGroup.interactable = false;
            _dimmer.color = new Color(0f, 0f, 0f, 0f);

            await _dimmer.DOFade(1f, _blackoutDuration).SetEase(Ease.InQuad).SetUpdate(true).SetLink(gameObject)
                .ToUniTask(cancellationToken: token);

            windowRect.anchoredPosition = windowPosition - new Vector2(0f, _windowRise);
            await DOTween.Sequence()
                .Join(_windowGroup.DOFade(1f, _windowFadeDuration))
                .Join(windowRect.DOAnchorPos(windowPosition, _windowFadeDuration).SetEase(Ease.OutCubic))
                .SetUpdate(true)
                .SetLink(gameObject)
                .ToUniTask(cancellationToken: token);

            _windowGroup.interactable = true;
            if (_nextButton != null && UINavigationHelper.Instance != null)
                await UINavigationHelper.Instance.ForceSelectAsync(_nextButton.gameObject, token);
        }

        /// <summary>
        /// この画面の Canvas などが非アクティブのまま保存されていると、入れ物だけ表示しても何も映らない
        /// （出口を押してもログしか出ない不具合の原因だった）。上から順に有効にして、必ず映るようにする。
        /// </summary>
        private void ActivateInactiveAncestors()
        {
            var inactive = new List<GameObject>();
            for (var t = transform; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) inactive.Add(t.gameObject);
            }
            if (inactive.Count == 0) return;

            Debug.LogWarning($"[DaySummaryUI] {string.Join(", ", inactive.ConvertAll(go => go.name))} が非アクティブで置かれていたため、" +
                             "表示のために有効にした。シーンでは有効にしておいてよい（集計の入れ物は開始時に自動で隠れる）。", this);
            for (int i = inactive.Count - 1; i >= 0; i--) inactive[i].SetActive(true);
        }

        /// <summary>
        /// 「次へ」ボタンなどのOnClickから呼び出し、ショップや次のシフト画面へ遷移します。
        /// </summary>
        public void ProceedToNext()
        {
            if (_isProceeding) return;

            // 買い物と次のシフト決定は自室シーンで行う（PCデバイスをインタラクトする）
            if (SceneFlow.Instance == null)
            {

                Debug.LogError("[DaySummaryUI] SceneFlow が存在しないため自室へ移動できない。", this);
                return;
            }

            _isProceeding = true;
            ProceedAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid ProceedAsync(CancellationToken token)
        {
            // 暗幕は残したまま集計だけを消す。暗いまま自室へ移るので、世話部屋が一瞬見えることはない
            if (_windowGroup != null)
            {
                _windowGroup.interactable = false;
                await _windowGroup.DOFade(0f, _windowFadeDuration * 0.5f).SetUpdate(true).SetLink(gameObject)
                    .ToUniTask(cancellationToken: token);
            }

            await SceneFlow.Instance.LoadMyRoomSceneAsync();
        }
    }
}
