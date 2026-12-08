using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 保存されているキー設定を、起動したときに入力アクションへ反映する。共通オーバーレイに1つ置く。
    /// 設定画面を一度も開かなくても、前回変えたキーでゲームが始まるようにするため。
    /// </summary>
    public class SavedKeyBindingApplier : MonoBehaviour
    {
        [Tooltip("キー設定の対象の入力アクション（PlayerInputSystem.inputactions）")]
        [SerializeField] private InputActionAsset _actions;

        private void Awake()
        {
            if (_actions == null)
            {
                Debug.LogError("[キー設定] 入力アクション（PlayerInputSystem.inputactions）が割り当てられていないため、保存したキー設定を反映できない。", this);
                return;
            }
            KeyBindingSettings.Initialize(_actions);
        }
    }
}
