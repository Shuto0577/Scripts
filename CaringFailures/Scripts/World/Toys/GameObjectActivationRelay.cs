using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// GameObject が有効になった・無効になったことだけを通知する。持ち主のスクリプトが実行時に AddComponent して使う。
    ///
    /// 持ち物は、持っている間 IPickupable を実装したコンポーネントが HeldItemMount に無効にされる。
    /// その状態では持ち主自身の OnEnable / OnDisable が呼ばれず、持ち替えで GameObject を無効→有効にしても
    /// 音（AudioSource は無効にされると止まる）を鳴らし直せない。
    /// このコンポーネントは IPickupable ではないので無効にされず、GameObject の切り替わりを必ず受け取れる。
    /// </summary>
    public sealed class GameObjectActivationRelay : MonoBehaviour
    {
        public event Action Activated;
        public event Action Deactivated;

        private void OnEnable() => Activated?.Invoke();

        private void OnDisable() => Deactivated?.Invoke();
    }
}
