using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.CompilerServices;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 自室で「今なにをすればいいか」を知らせる。
    ///   シフト申請前 … PCで買い物をして、次のシフトを申請する（PCに矢印）
    ///   シフト申請後 … ベッドで眠って次の勤務へ（ベッドに矢印）
    /// 見せ方は ObjectiveGuideView・ObjectiveMarker が担当する。PC・ベッドはシーンから自動で探す。
    /// 耐久度・残量が残りわずかな持ち物があれば、入室後に一度だけ買い替えを勧める通知も出す。
    /// </summary>
    public class MyRoomObjectiveGuide : MonoBehaviour
    {
        [Serializable]
        private class GuideMessage
        {
            [Tooltip("大きく出す見出し")]
            public string Title;
            [Tooltip("すること。左下へ寄せた後も、この段階の間ずっと出す")]
            [TextArea] public string Objective;
            [Tooltip("この案内を出すときの音。音素材ができたら割り当てる")]
            public SoundCue Se;
        }

        [SerializeField] private ObjectiveGuideView _view;
        [SerializeField] private ObjectiveMarker _marker;

        [Header("文言と音")]
        [SerializeField] private GuideMessage _shopMessage = new GuideMessage
        {
            Title = "自室",
            Objective = "PCで買い物をして、次のシフトを申請する",
        };
        [SerializeField] private GuideMessage _sleepMessage = new GuideMessage
        {
            Title = "シフト申請済み",
            Objective = "ベッドで眠って次の勤務へ",
        };

        [Tooltip("シーンが明るくなってから、最初の案内を出すまでの時間（秒）")]
        [SerializeField] private float _firstShowDelay = 1f;

        [Header("買い替えの勧め（耐久度・残量が残りわずかな物があるとき）")]
        [Tooltip("自室に入ってから知らせるまでの時間（秒）。最初の案内が画面中央から左下へ寄った後に出す")]
        [SerializeField, Min(0f)] private float _replaceNoticeDelay = 5f;
        [Tooltip("知らせを出しておく時間（秒）")]
        [SerializeField, Min(0.5f)] private float _replaceNoticeDuration = 6f;
        [Tooltip("{0} に「ボール（耐久 20%）」のような物の一覧が入る")]
        [SerializeField, TextArea] private string _replaceNoticeFormat = "替え時の物があります：{0}\nPCのショップで新品に買い替えられます";

        [Header("餌切れ時の通知")]
        [Tooltip("自室に入ってから知らせるまでの時間（秒）。最初の案内が画面中央から左下へ寄った後に出す")]
        [SerializeField, Min(0f)] private float _noFoodNoticeDelay = 5f;
        [Tooltip("知らせを出しておく時間（秒）")]
        [SerializeField, Min(0.5f)] private float _noFoodNoticeDuration = 6f;
        [Tooltip("餌がないときに表示する文言")]
        [SerializeField, TextArea] private string _noFoodNoticeFormat = "餌がありません！\n次のシフトまでに買い足さないと、ほぼ確実に失敗します。";

        [Header("チュートリアル（1日目の退勤後だけ）")]
        [Tooltip("自室に入ってから知らせるまでの時間（秒）。通知は1つずつしか出せないので、買い替え・餌切れの知らせが消えた後にする")]
        [SerializeField, Min(0f)] private float _tutorialNoticeDelay = 11.5f;
        [Tooltip("知らせを出しておく時間（秒）")]
        [SerializeField, Min(0.5f)] private float _tutorialNoticeDuration = 8f;
        [SerializeField, TextArea] private string _tutorialNotice = "PCのショップで道具・餌・薬を買える\nシフトを申請すると、次の日の化け物の傾向を選べる";


        private ShiftScheduler _scheduler;
        private Transform _computer;
        private Transform _bed;

        private void Awake()
        {
            var computer = FindAnyObjectByType<ComputerTerminal>();
            var bed = FindAnyObjectByType<Bed>();
            if (computer == null) Debug.LogError("[MyRoomObjectiveGuide] PC（ComputerTerminal）がシーンに無いため、矢印で指せない。", this);
            if (bed == null) Debug.LogError("[MyRoomObjectiveGuide] ベッド（Bed）がシーンに無いため、矢印で指せない。", this);
            _computer = computer != null ? computer.transform : null;
            _bed = bed != null ? bed.transform : null;
        }

        private void Start()
        {
            _scheduler = ShiftScheduler.Instance;
            if (_scheduler == null)
            {
                Debug.LogError("[MyRoomObjectiveGuide] ShiftScheduler が無いため、シフトの申請状況で案内を切り替えられない。", this);
                return;
            }

            _scheduler.OnShiftSelected += HandleShiftSelected;

            if (_scheduler.HasSelectedShift) Show(_sleepMessage, _bed);
            else Show(_shopMessage, _computer);

            NotifyItemsToReplaceAsync(this.GetCancellationTokenOnDestroy()).Forget();
            NotifyFeedIsEmptyAsync(this.GetCancellationTokenOnDestroy()).Forget();
            NotifyTutorialAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>チュートリアルを選んだプレイなら、初めて自室に入ったときに自室でできることを一度だけ知らせる。</summary>
        private async UniTaskVoid NotifyTutorialAsync(CancellationToken token)
        {
            const string hintId = "MyRoom";
            if (!TutorialSession.IsRequested || TutorialSession.IsHintShown(hintId)) return;

            await UniTask.Delay(TimeSpan.FromSeconds(_tutorialNoticeDelay), cancellationToken: token);
            if (TutorialSession.TryMarkHintShown(hintId)) ScreenToast.Show(_tutorialNotice, ScreenToast.Kind.Info, _tutorialNoticeDuration);
        }

        /// <summary>
        /// 耐久度・残量が残りわずかな持ち物があれば、自室に入ったときに一度だけ知らせる。
        /// 世話部屋では手に持たないと減り具合が見えないため、買い物をする場所で気付けるようにする。
        /// </summary>
        private async UniTaskVoid NotifyItemsToReplaceAsync(CancellationToken token)
        {
            var registry = OwnedItemRegistry.Instance;
            if (registry == null) return;

            var lines = registry.OwnedCounts.Keys
                .Where(registry.ShouldReplace)
                .Select(item => $"{item.ItemName}（{item.WearLabel} {Mathf.CeilToInt(registry.GetWearRatio(item) * 100f)}%）")
                .ToList();
            if (lines.Count == 0) return;

            await UniTask.Delay(TimeSpan.FromSeconds(_replaceNoticeDelay), cancellationToken: token);
            ScreenToast.Show(string.Format(_replaceNoticeFormat, string.Join("・", lines)), ScreenToast.Kind.Warning,
                _replaceNoticeDuration);
        }

        /// <summary>
        /// 餌が尽きると詰みにつながるので餌が無いときはそれを伝える。
        /// </summary>
        private async UniTaskVoid NotifyFeedIsEmptyAsync(CancellationToken token)
        {
            var registry = OwnedItemRegistry.Instance;
            if (registry == null) return;

            if (!registry.IsOutOfFood()) return;

            await UniTask.Delay(TimeSpan.FromSeconds(_noFoodNoticeDelay), cancellationToken: token);
            ScreenToast.Show(_noFoodNoticeFormat, ScreenToast.Kind.Warning, _noFoodNoticeDuration);
        }

        private void OnDestroy()
        {
            if (_scheduler != null) _scheduler.OnShiftSelected -= HandleShiftSelected;
        }

        private void HandleShiftSelected(ShiftOffer offer) => Show(_sleepMessage, _bed, 0f);

        private void Show(GuideMessage message, Transform target) => Show(message, target, _firstShowDelay);

        private void Show(GuideMessage message, Transform target, float delay)
        {
            _view.Show(message.Title, message.Objective, message.Se, delay);
            _marker.SetTarget(target);
        }
    }
}
