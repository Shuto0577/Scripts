using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CaringFailures
{
    /// <summary>
    /// メニューのボタン選択を見失わないようにする。
    ///
    /// uGUI は何も無い所をクリックすると選択が外れ、以後キー操作が効かなくなる。
    /// 直前に選んでいたボタンを覚えておき、選択が外れたら戻す。
    /// 画面の切り替え中（IsTransitioning）は、各メニューの入力を受け付けない目印にも使う。
    /// 選ばれている物が見た目で分からないボタンには、縁取りを付けて見失わないようにする（SelectionOutline）。
    /// </summary>
    public class UINavigationHelper : MonoBehaviour
    {
        public static UINavigationHelper Instance { get; private set; }

        public bool IsTransitioning { get; private set; }

        [Header("選ばれている物の縁取り（自分で選択を見せないボタン用）")]
        [SerializeField] private Color _selectionOutlineColor = new Color(1f, 0.85f, 0.3f, 1f);
        [Tooltip("縁取りの太さ")]
        [SerializeField] private float _selectionOutlineThickness = 6f;

        private GameObject _lastSelected;
        private bool _isGuardActive;
        private SelectionOutline _selectionOutline;

        public void BeginTransition() => IsTransitioning = true;

        public void EndTransition() => IsTransitioning = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _selectionOutline = new SelectionOutline(_selectionOutlineColor, _selectionOutlineThickness);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (EventSystem.current == null) return;

            var current = EventSystem.current.currentSelectedGameObject;
            _selectionOutline.Follow(current);

            if (!_isGuardActive || IsTransitioning) return;

            if (current != null)
            {
                _lastSelected = current;
            }
            else if (_lastSelected != null && _lastSelected.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(_lastSelected);
            }
        }

        /// <summary>ボタンを選択状態にし、以後そのメニューで選択を見失わないよう見張る。</summary>
        public async UniTask ForceSelectAsync(GameObject button, CancellationToken token)
        {
            if (button == null || EventSystem.current == null) return;

            // 外している1フレームの間に、見張りが前のボタンへ選択を戻さないよう、先に戻し先を新しいボタンにしておく。
            // （設定画面で決定して詳細へ入った瞬間に、元のグループへ選択が戻ってしまっていた）
            _lastSelected = button;
            _isGuardActive = true;

            // 同じボタンを選び直しても OnSelect が必ず呼ばれるよう、一度外してから選ぶ
            EventSystem.current.SetSelectedGameObject(null);
            await UniTask.Yield(PlayerLoopTiming.Update, token);
            if (EventSystem.current.currentSelectedGameObject != button) EventSystem.current.SetSelectedGameObject(button);
        }

        /// <summary>メニューを閉じたときに呼ぶ。見張りをやめ、選択も外す。</summary>
        public void ClearSelection()
        {
            _lastSelected = null;
            _isGuardActive = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>メニュー内のボタンの選択演出を元へ戻す。</summary>
        public static void ResetAnims(Component parent)
        {
            if (parent == null) return;
            foreach (var anim in parent.GetComponentsInChildren<IButtonAnimResettable>(true)) anim.ResetState();
        }
    }
}
