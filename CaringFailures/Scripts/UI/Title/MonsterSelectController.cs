using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// タイトルの「ゲーム開始」で、世話する化け物を選ぶ。
    /// 化け物ごとに部屋に置いたファイル（紙）へカメラを寄せ、左右の入力で隣の化け物のファイルへカメラが移る。
    /// 紹介は画面右のパネルに出す。決定すると選んだ化け物を返し、戻ると null を返す。
    /// </summary>
    public class MonsterSelectController : MonoBehaviour
    {
        [Serializable]
        private class Entry
        {
            public CaringTargetSpeciesData Species;
            [Tooltip("この化け物のファイル（紙）を映すときのカメラの位置と向き")]
            public Transform FocusPoint;
        }

        [Tooltip("並び順が左右の選択順になる。先頭（StillHuman）から選択を始める")]
        [SerializeField] private List<Entry> _entries = new List<Entry>();

        [SerializeField] private TitleCameraRig _cameraRig;

        [Header("紹介の表示")]
        [SerializeField] private MonsterInfoView _infoPanel;

        [Header("操作表示")]
        [Tooltip("選択中だけ出す操作案内と決定ボタンの入れ物")]
        [SerializeField] private CanvasGroup _selectHud;
        [SerializeField] private Button _startButton;
        [SerializeField] private float _hudFadeDuration = 0.3f;

        [Header("入力")]
        [SerializeField] private InputActionReference _navigateAction;
        [SerializeField] private InputActionReference _submitAction;
        [SerializeField] private InputActionReference _cancelAction;
        [Tooltip("左右の入力とみなす傾きの大きさ")]
        [SerializeField] private float _navigateThreshold = 0.5f;

        private int _index;
        private bool _isRunning;
        private bool _isMoving;

        /// <summary>左右を押しっぱなしにしても1つずつしか移らないよう、一度戻すまで次を受け付けない。</summary>
        private bool _isNavigateHeld;

        private UniTaskCompletionSource<CaringTargetSpeciesData> _result;

        private void Awake()
        {
            SetHudVisible(false, instant: true);
            _startButton.onClick.AddListener(Decide);

            if (_entries.Count == 0)
                Debug.LogError("[MonsterSelect] 選べる化け物が1体も登録されていない。", this);
        }

        private void OnEnable()
        {
            // 左右は「離した」ことも知る必要があるため、入力が 0 に戻ったとき（canceled）も受け取る
            Subscribe(_navigateAction, OnNavigate, includeCanceled: true);
            Subscribe(_submitAction, OnSubmit, includeCanceled: false);
            Subscribe(_cancelAction, OnCancel, includeCanceled: false);
        }

        private void OnDisable()
        {
            Unsubscribe(_navigateAction, OnNavigate);
            Unsubscribe(_submitAction, OnSubmit);
            Unsubscribe(_cancelAction, OnCancel);
        }

        /// <summary>
        /// 選択を始め、決定された化け物を返す。戻った場合は null。
        /// 選び直し（セーブの選択をキャンセルした等）のときは、直前に選んでいた化け物から再開する。
        /// </summary>
        public async UniTask<CaringTargetSpeciesData> RunAsync(bool keepLastSelection, CancellationToken token)
        {
            _result = new UniTaskCompletionSource<CaringTargetSpeciesData>();
            _isRunning = true;
            _isNavigateHeld = false;
            if (!keepLastSelection) _index = 0;

            // 決定キーで開始ボタンが押され、同じ入力で二重に決定されないよう、ボタンは選択状態にしない
            UINavigationHelper.Instance?.ClearSelection();

            await FocusAsync(_index, token);
            SetHudVisible(true, instant: false);

            var selected = await _result.Task.AttachExternalCancellation(token);

            _isRunning = false;
            _result = null;
            SetHudVisible(false, instant: false);
            _infoPanel.Hide();
            return selected;
        }

        private async UniTask FocusAsync(int index, CancellationToken token)
        {
            _isMoving = true;
            _infoPanel.Hide();

            await _cameraRig.MoveToAsync(_entries[index].FocusPoint, token);

            ShowInfo(index);
            _isMoving = false;
        }

        private void OnNavigate(InputAction.CallbackContext context)
        {
            float x = context.ReadValue<Vector2>().x;
            if (Mathf.Abs(x) < _navigateThreshold)
            {
                _isNavigateHeld = false;
                return;
            }

            if (!_isRunning || _isMoving || _isNavigateHeld || _entries.Count <= 1) return;
            _isNavigateHeld = true;

            int next = Mathf.Clamp(_index + (x > 0f ? 1 : -1), 0, _entries.Count - 1);
            if (next == _index) return;

            _index = next;
            UISounds.PlaySelect(this);
            FocusAsync(_index, this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void OnSubmit(InputAction.CallbackContext context) => Decide();

        private void Decide()
        {
            if (!_isRunning || _isMoving) return;
            UISounds.PlayDecide(this);
            _result?.TrySetResult(_entries[_index].Species);
        }

        private void OnCancel(InputAction.CallbackContext context)
        {
            if (!_isRunning || _isMoving) return;
            if (ConfirmPopup.Instance != null && ConfirmPopup.Instance.IsOpen) return;
            UISounds.PlayBack(this);
            _result?.TrySetResult(null);
        }

        private void ShowInfo(int index)
        {
            var species = _entries[index].Species;
            if (species == null)
            {
                Debug.LogError($"[MonsterSelect] {index} 番目のファイルに SpeciesData が未設定。", this);
                return;
            }
            _infoPanel.Show(species);
        }

        private void SetHudVisible(bool visible, bool instant)
        {
            if (_selectHud == null) return;

            _selectHud.interactable = visible;
            _selectHud.blocksRaycasts = visible;
            if (instant)
            {
                _selectHud.alpha = visible ? 1f : 0f;
                return;
            }
            _selectHud.DOFade(visible ? 1f : 0f, _hudFadeDuration).SetUpdate(true).SetLink(_selectHud.gameObject);
        }

        private static void Subscribe(InputActionReference reference, Action<InputAction.CallbackContext> handler,
            bool includeCanceled)
        {
            if (reference == null) return;
            reference.action.Enable();
            reference.action.performed += handler;
            if (includeCanceled) reference.action.canceled += handler;
        }

        private static void Unsubscribe(InputActionReference reference, Action<InputAction.CallbackContext> handler)
        {
            if (reference == null) return;
            reference.action.performed -= handler;
            reference.action.canceled -= handler;
        }
    }
}
