using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 買ったサプリメントと薬が入る救急箱。インタラクトで開き、画面（FirstAidBoxUI）で選んだ物を取り出す。
    ///
    /// 道具と同じく、世話シーンには商品の実物を事前に全部置いておく。
    /// 薬・サプリメント（WorldItemPickup の ItemData がそれらの物）は、置いた場所に関係なくすべて「救急箱の中身」として扱い、
    /// 最初は隠しておく。買った物だけが救急箱の一覧に並び、取り出したときに救急箱の位置へ出して手に取る。
    /// 置き場所ごとに登録させないのは、物が多く、1つずつ設定するのが手間なため。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class FirstAidBox : MonoBehaviour, IInteractable
    {
        private Animator _animator;

        [Tooltip("取り出した物を出す位置。空なら救急箱の位置に出す")]
        [SerializeField] private Transform _takeOutPoint;

        [Header("音")]
        [SerializeField] private SoundCue _openSound;
        [SerializeField] private SoundCue _closeSound;

        [Header("確認用")]
        [Tooltip("オンにすると、救急箱に入る物（薬・サプリメント）を隠さずに、シーンに置いた場所へ全部出したままにする。" +
                 "買わずに拾って、持ち方と見た目を確認するため。確認が終わったらオフに戻すこと")]
        [SerializeField] private bool _debugLeaveItemsInRoom;

        private readonly List<WorldItemPickup> _stored = new List<WorldItemPickup>();
        private FirstAidBoxUI _ui;

        /// <summary>中に入っている物（買った薬・サプリメントのうち、まだ取り出していない物）。</summary>
        public IEnumerable<ItemData> StoredItems => _stored.Select(pickup => pickup.ItemData);

        private void Awake()
        {
            _ui = FindAnyObjectByType<FirstAidBoxUI>(FindObjectsInactive.Include);
            if (_ui == null)
                Debug.LogError("[救急箱] 救急箱の画面（FirstAidBoxUI）がシーンに無いため開けない。" +
                               "シーンに FirstAidBoxUI を置くこと。", this);

            if (GetComponentInChildren<Collider>() == null)
                Debug.LogError($"[救急箱] {name} に当たり判定（Collider）が無いため、視線が当たらずインタラクトできない。" +
                               "BoxCollider などを追加すること。", this);
            
            _animator = GetComponent<Animator>();
        }

        /// <summary>
        /// 所持品の表示枠の確保（OwnedItemRegistry.TryClaim）は Start で行う。
        /// シーンを読み込むたびに表示枠が空になるのは Awake の後のため。
        /// </summary>
        private void Start()
        {
            var registry = OwnedItemRegistry.Instance;
            if (registry == null)
            {
                Debug.LogError("[救急箱] OwnedItemRegistry が無いため、買った物を判定できない。", this);
                return;
            }

            foreach (var pickup in FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include))
            {
                if (!IsFirstAidItem(pickup.ItemData)) continue;

                if (_debugLeaveItemsInRoom)
                {
                    pickup.gameObject.SetActive(true);
                    continue;
                }

                pickup.gameObject.SetActive(false);
                if (registry.TryClaim(pickup.ItemData)) _stored.Add(pickup);
            }

            // シーン開始時は閉じ終わった姿勢から始める（閉じるアニメーションを頭から再生すると、開いた姿勢から始まって見える）。
            // まだ誰も触っていないので音も鳴らさない
            _animator.SetBool(IsOpenedHash, false);
            _animator.Play(CloseStateHash, BaseLayerIndex, 1f);

            Debug.Log($"[救急箱] 中身:{(_stored.Count > 0 ? string.Join(", ", _stored.Select(p => p.ItemData.ItemName)) : "なし")}");
        }

        /// <summary>救急箱に入る物か（サプリメント・薬）。</summary>
        public static bool IsFirstAidItem(ItemData item) => item is SupplementData || item is MedicineData;

        public bool CanInteract(ItemData selectedItem) => _ui != null;

        public void OnInteract(PlayerInteraction interactor) => _ui.Open(this, interactor);

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt() => "救急箱を開く";

        public enum TakeOutResult
        {
            Taken,
            /// <summary>前に取り出した物を手に取っている途中。</summary>
            HandBusy,
            /// <summary>インベントリに空きが無いなど、手に取れなかった。</summary>
            CannotPickUp,
        }

        /// <summary>
        /// 中身を1つ取り出し、手に取る（拾う演出の後にインベントリへ入る）。
        /// 取り出せなかった場合は救急箱に戻したまま、その理由を返す。
        /// 画面は取り出しても閉じないため、手に取っている途中に次を取り出そうとすることがある。
        /// </summary>
        public TakeOutResult TryTakeOut(ItemData item, PlayerInteraction interactor)
        {
            var pickup = _stored.FirstOrDefault(p => p.ItemData == item);
            if (pickup == null) return TakeOutResult.CannotPickUp;

            var hand = interactor.GetComponent<PlayerHands>();
            if (hand != null && hand.IsBusy) return TakeOutResult.HandBusy;

            var point = _takeOutPoint != null ? _takeOutPoint : transform;
            pickup.transform.SetPositionAndRotation(point.position, point.rotation);
            pickup.gameObject.SetActive(true);

            if (!pickup.TryPickUp(interactor))
            {
                pickup.gameObject.SetActive(false);
                return TakeOutResult.CannotPickUp;
            }

            _stored.Remove(pickup);
            return TakeOutResult.Taken;
        }

        public void OpenBox()
        {
            SwitchLid(open: true);
            WorldSoundPlayer.Play(_openSound, transform.position, this);
        }

        public void CloseBox()
        {
            SwitchLid(open: false);
            WorldSoundPlayer.Play(_closeSound, transform.position, this);
        }

        // ---------------- 蓋の開閉 ----------------
        // Animator（MedicalBox.controller）の遷移は Has Exit Time がオンで、今のアニメーションを最後まで再生し終えるまで
        // 切り替わらないため、押してから動き出すまでが遅い。押した瞬間にコードから切り替える。
        // IsOpened も合わせて書く（書かないと、Animator 側の遷移が条件を満たして勝手に戻る）。

        private static readonly int IsOpenedHash = Animator.StringToHash("IsOpened");
        private static readonly int OpenStateHash = Animator.StringToHash("Open");
        private static readonly int CloseStateHash = Animator.StringToHash("Close");
        private const int BaseLayerIndex = 0;

        /// <summary>切り替えのブレンド時間（秒）。押した瞬間に動き出すよう短くする</summary>
        private const float LidSwitchBlendDuration = 0.05f;

        /// <summary>
        /// 蓋を開く／閉じるアニメーションへ、押した瞬間に切り替える。
        /// 開閉の途中で逆を押した場合は、今の開き具合の位置から逆向きを再生して、蓋が飛ばないようにする
        /// （開く・閉じるのクリップは互いに逆の動きなので、再生し終えた割合を引いた残りが逆向きの開始位置になる）。
        /// </summary>
        private void SwitchLid(bool open)
        {
            _animator.SetBool(IsOpenedHash, open);

            int target = open ? OpenStateHash : CloseStateHash;
            int opposite = open ? CloseStateHash : OpenStateHash;

            AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);
            if (current.shortNameHash == target) return;

            float startTime = current.shortNameHash == opposite && current.normalizedTime < 1f
                ? 1f - Mathf.Clamp01(current.normalizedTime)
                : 0f;
            _animator.CrossFade(target, LidSwitchBlendDuration, BaseLayerIndex, startTime);
        }
    }
}
