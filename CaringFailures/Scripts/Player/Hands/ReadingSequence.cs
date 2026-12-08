using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 資料（紙）のように、インベントリに入らない物を両手で持って読む一連の動作。
    /// ① 持っているアイテムを視界の下へ下ろして隠す → ② 紙を手元から読む位置へ持ち上げる →
    /// ③ しまう指示が来るまで、わずかに揺らしながら読む（右手はページの角へ付いていける） →
    /// ④ 紙を手元へしまい、下ろしていたアイテムを持ち直す。
    /// 紙の ItemGripPoints（左右）を両手が掴み、紙と一緒に動く。
    /// </summary>
    [Serializable]
    public sealed class ReadingSequence
    {
        private enum Step { None, TakingOut, Reading, PuttingAway }

        [Tooltip("持っているアイテムを視界の下へ下ろす時間（資料を出す前）。持ち直すときも同じ時間で上げる")]
        [SerializeField] private float _itemLowerDuration = 0.18f;
        [Tooltip("アイテムを下ろす量（視点基準。下へ下げて画面外へ出す）")]
        [SerializeField] private Vector3 _itemLowerOffset = new Vector3(0f, -0.4f, -0.05f);
        [Tooltip("紙を手元から読む位置まで持ち上げる時間")]
        [SerializeField] private float _takeOutDuration = 0.55f;
        [SerializeField] private Ease _takeOutEase = Ease.OutCubic;
        [Tooltip("紙を手元へしまう時間")]
        [SerializeField] private float _putAwayDuration = 0.4f;
        [SerializeField] private Ease _putAwayEase = Ease.InCubic;
        [Tooltip("読んでいる間、手が完全には止まらない揺れの大きさ（m）。0で止める")]
        [SerializeField] private float _swayDistance = 0.003f;
        [Tooltip("読んでいる間の揺れの傾き（度）")]
        [SerializeField] private float _swayAngle = 0.7f;
        [Tooltip("揺れの速さ（1秒あたりの往復の目安）")]
        [SerializeField] private float _swaySpeed = 0.25f;
        [Tooltip("ページをめくる手が、持っている位置とページの角の間を行き来する時間")]
        [SerializeField] private float _pageHandBlendDuration = 0.18f;

        [NonSerialized] private Step _step;
        [NonSerialized] private GameObject _sheet;
        [NonSerialized] private Pose _storedPose;
        [NonSerialized] private Pose _readPose;
        [NonSerialized] private PageHandState _pageHand;
        [NonSerialized] private Action _onStored;

        /// <summary>しまう指示で止める（出している途中・読んでいる間）</summary>
        [NonSerialized] private CancellationTokenSource _readingCts;

        /// <summary>紙を持ち上げきって読んでいる間か（出す途中・しまう途中は false）</summary>
        public bool IsReading => _step == Step.Reading;

        /// <summary>ページの角へ寄りきるまでの時間。めくる側はこれを待ってからページを回し始める</summary>
        public float PageHandBlendDuration => _pageHandBlendDuration;

        /// <param name="sheet">持つ物。非アクティブのままでよい（ここで表示する）</param>
        /// <param name="storedLocal">しまっているときの姿勢（視点アンカー基準）。ここから持ち上げ、ここへしまう</param>
        /// <param name="readLocal">読むときの姿勢（視点アンカー基準）</param>
        public async UniTask RunAsync(PlayerHands hands, GameObject sheet, Pose storedLocal, Pose readLocal,
            CancellationToken ct)
        {
            _sheet = sheet;
            _storedPose = storedLocal;
            _readPose = readLocal;
            _pageHand = null;
            _onStored = null;

            _readingCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try
            {
                _step = Step.TakingOut;
                await TakeOutAsync(hands, _readingCts.Token);

                _step = Step.Reading;
                await SwayUntilPutAwayAsync(hands, _readingCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // しまう指示（RequestPutAway）で止めた。その位置からしまう
            }
            finally
            {
                _readingCts.Dispose();
                _readingCts = null;
            }

            try
            {
                _step = Step.PuttingAway;
                await PutAwayAsync(hands, ct);
            }
            finally
            {
                _step = Step.None;
            }
        }

        /// <summary>
        /// 資料をしまう。しまい終えた（紙が見えなくなった）時点で onStored が呼ばれる。
        /// 取り出している途中でも呼べる（その位置からしまう）。
        /// </summary>
        /// <returns>出している途中・読んでいる間でなければ false</returns>
        public bool RequestPutAway(Action onStored)
        {
            if (_step != Step.TakingOut && _step != Step.Reading) return false;

            _onStored = onStored;
            _readingCts.Cancel();
            return true;
        }

        /// <summary>
        /// 読んでいる間、右手を一時的にページの角へ付いていかせる。null で持っている位置（GripPoint）へ滑らかに戻る。
        /// </summary>
        public void SetPageHand(Transform corner) => _pageHand?.SetCorner(corner);

        private async UniTask TakeOutAsync(PlayerHands hands, CancellationToken ct)
        {
            // ① 持っているアイテムを視界の下へ下ろしてから隠す（手が両方空く）
            if (hands.HeldInstance != null && hands.HeldData != null)
            {
                var data = hands.HeldData;
                await hands.LerpItemPoseAsync(ItemPose.LocalOf(hands.HeldInstance.transform),
                    () => LoweredPose(hands, data), _itemLowerDuration, ct, Ease.InCubic);
                hands.HideHeldInstance();
            }

            // ② 紙を手元に出し、両手で掴ませる。右手はページをめくれる持ち方にする
            _sheet.transform.SetParent(hands.Anchor, false);
            _sheet.SetActive(true);
            hands.SetHeld(_sheet, null);
            hands.Mount.Hold(_sheet);
            hands.ResolveGrips(_sheet, null, out Transform rightGrip, out Transform leftGrip, forceTwoHanded: true);
            hands.GripWithHands(rightGrip, leftGrip);
            _pageHand = new PageHandState(hands.RightHand.State, _pageHandBlendDuration);
            hands.RightHand.ChangeState(_pageHand);

            var stored = StoredPose;
            hands.SetItemPose(stored);

            // ③ 読む位置まで持ち上げる。手は紙の GripPoint を掴んだまま付いてくる
            await hands.LerpItemPoseAsync(stored, SwayingReadPose, _takeOutDuration, ct, _takeOutEase);
        }

        private async UniTask SwayUntilPutAwayAsync(PlayerHands hands, CancellationToken ct)
        {
            while (true)
            {
                hands.SetItemPose(SwayingReadPose());
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }
        }

        private async UniTask PutAwayAsync(PlayerHands hands, CancellationToken ct)
        {
            // ページをめくっている途中でしまう場合も、手は持っている位置へ戻してからしまう
            _pageHand?.SetCorner(null);

            // 紙を出す前（アイテムを下ろしている途中）に止められた場合は、紙は出ていない
            if (hands.HeldInstance == _sheet)
            {
                await hands.LerpItemPoseAsync(ItemPose.LocalOf(_sheet.transform), () => StoredPose,
                    _putAwayDuration, ct, _putAwayEase);

                _sheet.SetActive(false);
                hands.ClearHeld();
            }
            _pageHand = null;

            var onStored = _onStored;
            _onStored = null;
            onStored?.Invoke();

            // 下ろしていたアイテムを持ち直す（下ろす途中で止められた場合は、その位置から戻す）
            var inventory = hands.Inventory;
            var data = inventory.SelectedItem;
            var instance = inventory.GetSlotInstance(inventory.SelectedIndex);
            if (data == null || instance == null) return;

            bool wasStillHeld = hands.HeldInstance == instance;
            var from = wasStillHeld ? ItemPose.LocalOf(instance.transform) : LoweredPose(hands, data);
            if (!wasStillHeld) hands.ShowHeldInstance(instance, data);

            await hands.LerpItemPoseAsync(from, () => hands.HeldPose(data), _itemLowerDuration, ct, Ease.OutCubic);
        }

        private ItemPose StoredPose => ItemPose.Local(_storedPose.position, _storedPose.rotation);

        /// <summary>アイテムを視界の下へ下ろした姿勢（資料を出している間）</summary>
        private ItemPose LoweredPose(PlayerHands hands, ItemData data)
        {
            var held = hands.Poses.HeldPose(data);
            return ItemPose.Local(held.Position + _itemLowerOffset, held.Rotation);
        }

        /// <summary>
        /// 読む位置に、手で持っている程度のわずかな揺れを足した姿勢。
        /// 完全に止めると画面に貼り付けた板に見えるため、周期の違う揺れを重ねて不規則にする。
        /// </summary>
        private ItemPose SwayingReadPose()
        {
            float t = Time.time * _swaySpeed * 2f * Mathf.PI;
            Vector3 offset = new Vector3(Mathf.Sin(t * 0.83f), Mathf.Sin(t * 1.27f), 0f) * _swayDistance;
            Quaternion sway = Quaternion.Euler(Mathf.Sin(t * 1.1f) * _swayAngle, 0f, Mathf.Sin(t * 0.71f) * _swayAngle);
            return ItemPose.Local(_readPose.position + offset, _readPose.rotation * sway);
        }
    }
}
