using System;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 部屋の照明をまとめて入り切りする。
    ///
    /// 部屋の照明は普通1つではないので、スイッチごとに1灯ずつ持たせず、ここで束ねる。
    /// 触るのは Light.enabled だけで、明るさ（intensity）には手を出さない。
    /// 明るさはちらつき演出（FlickeringLight）やジャンプスケア演出
    /// （JumpscareRoomLighting）が動かすため、担当が重なると元の値へ戻せなくなる。
    /// </summary>
    public class RoomLight : MonoBehaviour
    {
        [Tooltip("この下にある Light をすべて入り切りする。化け物の部屋の照明をまとめている親（例: medbay/lights）を入れる")]
        [SerializeField] private GameObject _lightRoot;

        [Tooltip("開始時に点けておくか。世話部屋は暗い状態から始めるので、既定では消しておく")]
        [SerializeField] private bool _isOnAtStart = false;

        /// <summary>現在照明が点いているかどうか。</summary>
        public bool IsLightOn { get; private set; }

        /// <summary>照明が切り替わったとき（切り替え後の状態）。</summary>
        public event Action<bool> OnLightSwitched;

        private Light[] _lights;

        private void Awake()
        {
            if (_lightRoot == null)
            {
                Debug.LogError($"[RoomLight] {name} の Light Root が未設定のため、" +
                               "スイッチを押しても部屋が明るくならない。", this);
                _lights = new Light[0];
            }
            else
            {
                // 非アクティブな子も含める。後から GameObject ごと有効化される照明も入り切りの対象にするため
                _lights = _lightRoot.GetComponentsInChildren<Light>(true);
            }

            // 他のコンポーネントが Start で状態を読めるよう、Awake のうちに反映しておく
            Apply(_isOnAtStart);
        }

        /// <summary>照明の入り切りを切り替える。</summary>
        public void ToggleLight() => Apply(!IsLightOn);

        /// <summary>照明を指定の状態にする。</summary>
        public void SetLight(bool isOn) => Apply(isOn);

        private void Apply(bool isOn)
        {
            IsLightOn = isOn;

            foreach (var light in _lights)
            {
                light.enabled = isOn;
            }

            OnLightSwitched?.Invoke(isOn);
            Debug.Log($"[RoomLight] 照明を {(isOn ? "オン" : "オフ")} にした。");
        }
    }
}
