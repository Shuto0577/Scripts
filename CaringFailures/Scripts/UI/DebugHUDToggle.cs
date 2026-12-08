using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    public class DebugHUDToggle : MonoBehaviour
    {
        [Tooltip("DebugHUDUIの参照")]
        [SerializeField] private DebugHUDUI _debugHUDUI;

        // 本プロジェクトの Active Input Handling は Input System Package のみのため、
        // 旧 UnityEngine.Input（KeyCode）は例外になる。Keyboard.current から読む。
        [Tooltip("トグルするキー")]
        [SerializeField] private Key _toggleKey = Key.F3;

        private bool _isVisible = false;

        private void Awake()
        {
            // 製品版では開けないようにする（HUD 本体は DebugHUDUI.Start で閉じた状態から始まる）
            if (!EditorOnlyDebug.IsAvailable) enabled = false;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[_toggleKey].wasPressedThisFrame)
            {
                if (_debugHUDUI != null)
                {
                    _isVisible = !_isVisible;
                    _debugHUDUI.SetVisible(_isVisible);
                }
            }
        }
    }
}
