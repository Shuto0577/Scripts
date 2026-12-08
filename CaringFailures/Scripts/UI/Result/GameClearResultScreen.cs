using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 7日間を乗り越えたときのリザルト。画面を暗転させてから、日ごとの日給・不満度と合計日給を出す。
    /// クリアしたことがはっきり伝わるよう、1日ずつ順に弾ませて出し、最後に合計を大きく弾ませる。
    /// </summary>
    public class GameClearResultScreen : RunEndScreen
    {
        [Tooltip("日ごとの行を並べる親（VerticalLayoutGroup を付けておく）")]
        [SerializeField] private Transform _dayRowContainer;
        [Tooltip("1日分の行の見本。非表示にしておき、複製して使う")]
        [SerializeField] private TextMeshProUGUI _dayRowTemplate;
        [SerializeField] private TextMeshProUGUI _totalPayText;

        [Tooltip("{0}=日, {1}=日給, {2}=不満度")]
        [SerializeField] private string _dayRowFormat = "{0}日目　日給 {1:F0} G　不満度 {2:F0}";
        [Tooltip("{0}=合計日給")]
        [SerializeField] private string _totalPayFormat = "合計日給　{0:F0} G";

        [Header("順に出す演出")]
        [Tooltip("1行を出すのにかける時間（秒）")]
        [SerializeField] private float _rowRevealDuration = 0.25f;
        [Tooltip("行と行の間の待ち時間（秒）")]
        [SerializeField] private float _rowInterval = 0.12f;
        [Tooltip("出るときに弾ませる大きさ（元の大きさに対する割合）")]
        [SerializeField] private float _punchScale = 0.2f;

        private readonly List<TextMeshProUGUI> _rows = new List<TextMeshProUGUI>();

        protected override GameStateMachine.GameState TargetState => GameStateMachine.GameState.GameClear;

        protected override void Awake()
        {
            base.Awake();
            _dayRowTemplate.gameObject.SetActive(false);
        }

        protected override async UniTask PrepareAsync(CancellationToken token)
        {
            if (ScreenFader.Instance != null) await ScreenFader.Instance.FadeOutAsync(token);

            ClearRows();

            var records = RunProgress.Instance != null
                ? RunProgress.Instance.DayRecords.OrderBy(r => r.Day).ToList()
                : new List<DayRecord>();

            foreach (var record in records)
            {
                var row = Instantiate(_dayRowTemplate, _dayRowContainer);
                row.gameObject.SetActive(true);
                row.text = string.Format(_dayRowFormat, record.Day, record.Pay, record.Dissatisfaction);
                row.alpha = 0f;
                _rows.Add(row);
            }

            _totalPayText.text = string.Format(_totalPayFormat, records.Sum(r => r.Pay));
            _totalPayText.alpha = 0f;
        }

        protected override async UniTask RevealAsync(CancellationToken token)
        {
            foreach (var row in _rows)
            {
                await PopInAsync(row, token);
                await UniTask.Delay(TimeSpan.FromSeconds(_rowInterval), ignoreTimeScale: true, cancellationToken: token);
            }
            await PopInAsync(_totalPayText, token);
        }

        private UniTask PopInAsync(TextMeshProUGUI text, CancellationToken token)
            => DOTween.Sequence()
                .Join(text.DOFade(1f, _rowRevealDuration))
                .Join(text.transform.DOPunchScale(Vector3.one * _punchScale, _rowRevealDuration, 1, 0.5f))
                .SetUpdate(true)
                .SetLink(text.gameObject)
                .ToUniTask(cancellationToken: token);

        private void ClearRows()
        {
            foreach (var row in _rows)
            {
                if (row != null) Destroy(row.gameObject);
            }
            _rows.Clear();
        }
    }
}
