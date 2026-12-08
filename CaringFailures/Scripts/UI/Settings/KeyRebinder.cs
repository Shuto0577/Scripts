using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using static UnityEngine.InputSystem.InputActionRebindingExtensions;

namespace CaringFailures
{
    /// <summary>
    /// 次に押されたキー・マウスのボタンを1つ受け取る（キーコンフィグの入力待ち）。
    /// 受け取るだけで、割り当てへの反映は KeyBindingSettings が行う。
    ///
    /// 入力待ちの間は、押したキーがメニューの移動・決定としても働かないよう、EventSystem のキー操作を止める。
    /// 同じ押下が UI の決定・キャンセルとしても同じ頃に届くため、終わってから数フレームは IsActive を保つ
    /// （SettingsPanel はこれを見て、Esc で取り消した入力で設定画面まで閉じないようにする）。
    /// </summary>
    public static class KeyRebinder
    {
        /// <summary>入力待ちの間と、終わった直後の数フレーム。</summary>
        public static bool IsActive { get; private set; }

        /// <summary>入力待ちを取り消すキー。</summary>
        private const string CancelKey = "<Keyboard>/escape";

        /// <summary>押すと、そのキーの割り当てを外すキー。</summary>
        private const string ClearKeyName = "backspace";

        /// <summary>入力待ちが終わってから、UI のキー操作と IsActive を戻すまで待つフレーム数。</summary>
        private const int ReleaseDelayFrames = 3;

        private static RebindingOperation _operation;

        /// <summary>
        /// 押されたキーの書き方（例 "&lt;Keyboard&gt;/w"）を返す。割り当てを外すキーなら空文字、取り消されたら null。
        /// </summary>
        public static async UniTask<string> ListenAsync(CancellationToken token)
        {
            if (IsActive) return null;
            IsActive = true;

            var eventSystem = EventSystem.current;
            bool navigationWasOn = eventSystem != null && eventSystem.sendNavigationEvents;
            if (eventSystem != null) eventSystem.sendNavigationEvents = false;

            var completion = new UniTaskCompletionSource<string>();
            try
            {
                // 決定キーで入力待ちを始めた場合、そのキーがまだ押されたままで、最初の入力として拾われてしまう
                await UniTask.WaitUntil(IsNothingPressed, cancellationToken: token);

                _operation = new RebindingOperation()
                    .WithControlsHavingToMatchPath("<Keyboard>/*")
                    .WithControlsHavingToMatchPath("<Mouse>/leftButton")
                    .WithControlsHavingToMatchPath("<Mouse>/rightButton")
                    .WithControlsHavingToMatchPath("<Mouse>/middleButton")
                    .WithCancelingThrough(CancelKey)
                    // 反映先のアクションは持たない（割り当ての変更は KeyBindingSettings が行う）。Start の必須条件を満たすための空の処理
                    .OnApplyBinding((operation, path) => { })
                    .OnComplete(operation => completion.TrySetResult(ToPath(operation.selectedControl)))
                    .OnCancel(operation => completion.TrySetResult(null))
                    .Start();

                return await completion.Task.AttachExternalCancellation(token);
            }
            finally
            {
                _operation?.Dispose();
                _operation = null;
                ReleaseAsync(eventSystem, navigationWasOn).Forget();
            }
        }

        /// <summary>入力待ちを中断する（設定画面が閉じられたときなど）。</summary>
        public static void Cancel() => _operation?.Cancel();

        private static async UniTaskVoid ReleaseAsync(EventSystem eventSystem, bool navigationWasOn)
        {
            await UniTask.DelayFrame(ReleaseDelayFrames);
            if (eventSystem != null) eventSystem.sendNavigationEvents = navigationWasOn;
            IsActive = false;
        }

        private static bool IsNothingPressed()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            return (keyboard == null || !keyboard.anyKey.isPressed)
                   && (mouse == null || (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed && !mouse.middleButton.isPressed));
        }

        /// <summary>
        /// 押された操作子を割り当ての書き方にする。Input System が作る書き方は配列によって変わることがあるため、
        /// 装置の直下にあるキー・ボタンの名前をそのまま使って組み立てる。
        /// </summary>
        private static string ToPath(InputControl control)
        {
            if (control.name == ClearKeyName) return string.Empty;
            return $"<{control.device.layout}>/{control.name}";
        }
    }
}
