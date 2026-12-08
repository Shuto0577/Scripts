using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// キーコンフィグの一覧の末尾に置く「初期設定に戻す」ボタン。全てのキーを .inputactions の初期状態へ戻す。
    /// 一覧がスクロールする中にあるため、キー操作で選ばれたときに見える所までスクロールする。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class KeyBindingResetButton : MonoBehaviour, ISelectHandler
    {
        [SerializeField] private string _doneMessage = "キー設定を初期状態に戻した";

        private void Awake() => GetComponent<Button>().onClick.AddListener(OnClicked);

        public void OnSelect(BaseEventData eventData) => ScrollIntoView.OnSelected((RectTransform)transform, eventData);

        private void OnClicked()
        {
            KeyBindingSettings.ResetToDefault();
            ScreenToast.Show(_doneMessage, ScreenToast.Kind.Info);
        }
    }
}
