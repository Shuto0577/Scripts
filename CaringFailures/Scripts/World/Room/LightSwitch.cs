using UnityEngine;

namespace CaringFailures
{
    [RequireComponent(typeof(RoomLight))]
    public class LightSwitch : MonoBehaviour, IInteractable
    {
        [Tooltip("ステージ内のStageSessionへの参照。照明が初めてONになった時に世話フェーズを開始する。")]
        [SerializeField] private StageSession _stageManager;

        [Tooltip("スイッチを切り替えたときの音（電気の点灯音）")]
        [SerializeField] private SoundCue _switchSound;

        [Tooltip("一日目に電気をつけたときの初対面ホラー音")]
        [SerializeField] private SoundCue _firstDayHorrorSound;

        private RoomLight _lightController;
        private bool _hasStartedPhase = false;

        private void Awake()
        {
            _lightController = GetComponent<RoomLight>();
        }

        public bool CanInteract(ItemData selectedItem) => true;

        public void OnInteract(PlayerInteraction interactor)
        {
            _lightController.ToggleLight();
            WorldSoundPlayer.Play(_switchSound, transform.position, this);

            // 照明が初めてONになったとき世話フェーズを開始する
            if (!_hasStartedPhase && _lightController.IsLightOn)
            {
                _hasStartedPhase = true;
                // 一日目の初めて電気をつけたとき、初対面ホラー音を鳴らす
                if (DayCycle.Instance.CurrentDay == 1)
                {
                    WorldSoundPlayer.Play(_firstDayHorrorSound, transform.position, this);
                }
                _stageManager?.StartCaringPhase();
                Debug.Log("[LightSwitch] 照明ON → 世話フェーズ開始。");
            }
        }

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt() => "照明を切り替える";
    }
}
