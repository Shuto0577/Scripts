using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 設定画面の左側に並ぶグループ1つ（音量・カメラ感度など）と、右側に出すその詳細パネルの組。
    /// 選ばれる（キーで移る・マウスを乗せる）と Selected、決定すると Submitted を出す。
    /// 詳細を薄く出すか、操作できるように濃くするかの切り替えは SettingsPanel が行う。
    /// </summary>
    public class SettingsGroup : MonoBehaviour, ISelectHandler
    {
        [SerializeField] private Button _button;
        [Tooltip("このグループの詳細パネル（右側）")]
        [SerializeField] private CanvasGroup _page;
        [Tooltip("詳細を操作できるようにしたとき最初に選ぶ項目。未実装のグループでは空にする")]
        [SerializeField] private Selectable _firstItem;
        [Tooltip("未実装のグループで決定したときに弾ませる「未実装」の文")]
        [SerializeField] private RectTransform _notImplementedLabel;

        public event Action<SettingsGroup> Selected;
        public event Action<SettingsGroup> Submitted;

        public Button Button => _button;
        public CanvasGroup Page => _page;
        public Selectable FirstItem => _firstItem;
        public bool IsImplemented => _firstItem != null;

        private void Awake() => _button.onClick.AddListener(() => Submitted?.Invoke(this));

        public void OnSelect(BaseEventData eventData) => Selected?.Invoke(this);

        /// <summary>このグループの詳細を出しているかを切り替える（出していないグループの詳細は消しておく）。</summary>
        public void SetCurrent(bool current)
        {
            if (!current) SetEditing(false);
            _page.gameObject.SetActive(current);
        }

        /// <summary>
        /// 詳細を操作しているかを伝える。操作中は選択が詳細側へ移っても、どのグループかが分かるよう印（文字の左の縦線）を出し続ける。
        /// 操作していないとき（戻るなど他のボタンを選んだとき）は、選ばれている間だけ出す。
        /// </summary>
        public void SetEditing(bool editing)
        {
            // 印は横スライドの演出側が持つ。「文字の一括設定」で演出を付け替えても参照が切れないよう、その都度取得する
            if (TryGetComponent<ButtonAnimSlideGlow>(out var slide)) slide.SetMarkerPinned(editing);
        }

        /// <summary>未実装のグループで決定されたとき、押したことは伝わるよう「未実装」を弾ませる。</summary>
        public void PlayNotImplementedFeedback()
        {
            if (_notImplementedLabel == null) return;
            _notImplementedLabel.DOKill(true);
            _notImplementedLabel.DOPunchScale(Vector3.one * 0.15f, 0.3f, 1, 0.5f).SetUpdate(true).SetLink(_notImplementedLabel.gameObject);
        }
    }
}
