using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 部屋の面を「モップで拭ける対象」として扱うためのアダプタ。
    ///
    /// 視線先の対象は PlayerInteraction が GetComponentInParent で解決するため、
    /// 部屋のルート GameObject に1つ付けるだけで、その配下の床・壁・家具すべてが拭ける面になる。
    /// 掃除そのもののロジックは持たず、DirtSystem へ橋渡しするだけに留める。
    /// </summary>
    public class RoomDirtSurface : MonoBehaviour, IItemTarget, IAimDependentTarget
    {
        [Tooltip("モップの使用モーションが Surface 以外のとき、1回の使用で何秒ぶんなぞったとみなすか。" +
                 "Thrust（突き出し）のままでも掃除できるようにするための補正であり、" +
                 "なぞる感触を出したい場合はモップの ItemData の UseMotion を Surface にすること")]
        [SerializeField] private float _strokeSeconds = 0.3f;

        [Tooltip("視線先からこの距離（m、モップの掃除半径に足す）以内にシミがあるときだけ「汚れを拭く」を出す。" +
                 "モップは視線先を中心に前後へ動くので、その振れ幅（Player の PlayerInteraction → Surface Stroke → Sweep Amplitude）に合わせる")]
        [SerializeField, Min(0f)] private float _aimMargin = 0.3f;

        [Header("Debug")]
        [Tooltip("確認用。ONにすると汚れが無い所でもモップの拭く動作ができる（モップを当てる角度・動きの確認用）。" +
                 "ふだんはOFFにしておくこと")]
        [SerializeField] private bool _debugWipeWithoutDirt;

        public bool CanInteract(ItemData selectedItem)
            => selectedItem is CaringToolData tool && tool.ToolType == CaringToolType.Mop;

        /// <summary>汚れの無い所では拭いても何も起きないので、使える対象として扱わない。</summary>
        public bool HasEffectAt(ItemData selectedItem, Vector3 aimPoint)
            => _debugWipeWithoutDirt
               || (DirtSystem.Instance != null && selectedItem is CaringToolData tool
                   && DirtSystem.Instance.IsTouchingStain(aimPoint, tool.CleanRadius + _aimMargin));

        public void OnInteract(PlayerInteraction interactor) => Wipe(interactor);

        public void OnInteractHold(PlayerInteraction interactor) => Wipe(interactor);

        public string GetInteractPrompt() => "汚れを拭く";

        private void Wipe(PlayerInteraction interactor)
        {
            if (DirtSystem.Instance == null) return;
            if (interactor.GetSelectedItem() is not CaringToolData tool) return;

            // Surface は押している間毎フレーム呼ばれる。Thrust は突き出しの周期でしか呼ばれないため、
            // 1回あたりを一定時間ぶんの掃除として扱わないと極端に落ちが遅くなる。
            float seconds = tool.UseMotion == ItemUseMotion.Surface ? Time.deltaTime : _strokeSeconds;

            // モップを当てている位置（自動で前後に動く）を拭く
            DirtSystem.Instance.Clean(interactor.UsePoint, tool.CleanRadius,
                tool.CleanStrengthPerSecond * seconds, tool);
        }
    }
}
