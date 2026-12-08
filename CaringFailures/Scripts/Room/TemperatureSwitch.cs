using DG.Tweening;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 壁のエアコン操作パネルのボタン1つ分（▲・▼・電源のどれか）。
    /// ボタンごとに Collider と一緒に付け、「ボタンの役割」で何をするボタンかを選ぶ。
    /// 押したときの見た目の反応として、ボタン自身を青い矢印（ローカルZ+）の逆向きへ一瞬押し込む。
    /// </summary>
    public class TemperatureSwitch : MonoBehaviour, IInteractable
    {
        public enum ButtonAction
        {
            /// <summary>設定温度を上げる。</summary>
            Up,

            /// <summary>設定温度を下げる。</summary>
            Down,

            /// <summary>エアコンの ON/OFF を切り替える。</summary>
            Power,
        }

        [Header("Settings")]
        [Tooltip("このボタンの役割")]
        [SerializeField] private ButtonAction _action = ButtonAction.Up;

        [Tooltip("▲▼を1回押したときに変わる温度（℃）")]
        [SerializeField] private float _temperatureStep = 1f;

        [Tooltip("温度を切り替えたときのリモコンの音")]
        [SerializeField] private SoundCue _buttonSound;

        [Header("押し込みの見た目")]
        [Tooltip("押したときにボタンが沈む深さ（m）。0 なら動かさない")]
        [SerializeField] private float _pressDepth = 0.004f;
        [Tooltip("沈んで戻るまでの時間（秒）")]
        [SerializeField] private float _pressDuration = 0.15f;

        private Vector3 _restLocalPosition;

        private void Awake()
        {
            _restLocalPosition = transform.localPosition;
        }

        public bool CanInteract(ItemData selectedItem) => true;

        public void OnInteract(PlayerInteraction interactor)
        {
            WorldSoundPlayer.Play(_buttonSound, transform.position, this);
            PlayPressAnimation();

            var environment = RoomEnvironment.Instance;
            if (environment == null)
            {
                Debug.LogError("[TemperatureSwitch] RoomEnvironment がシーンに無いため、エアコンを操作できない。", this);
                return;
            }

            switch (_action)
            {
                case ButtonAction.Power:
                    environment.SetACPower(!environment.IsACOn);
                    break;
                case ButtonAction.Up:
                    ChangeTargetTemperature(environment, _temperatureStep);
                    break;
                case ButtonAction.Down:
                    ChangeTargetTemperature(environment, -_temperatureStep);
                    break;
            }
        }

        /// <summary>
        /// 設定温度を上下させる。変えられないときは、押したこの時だけ理由を通知する
        /// （OFF のまま▲▼を押しても、モニターは「OFF」のままで何も変わって見えないため）。
        /// </summary>
        private static void ChangeTargetTemperature(RoomEnvironment environment, float delta)
        {
            if (!environment.IsACOn)
            {
                ScreenToast.Show("エアコンが OFF です。電源ボタンで入れてください", ScreenToast.Kind.Warning);
                return;
            }

            float before = environment.TargetTemperature;
            environment.SetTargetTemperature(before + delta);
            if (Mathf.Approximately(before, environment.TargetTemperature))
            {
                ScreenToast.Show(
                    $"設定温度は {environment.MinTargetTemperature:0}〜{environment.MaxTargetTemperature:0}℃ までです",
                    ScreenToast.Kind.Warning);
            }
        }

        private void PlayPressAnimation()
        {
            if (_pressDepth <= 0f) return;

            transform.DOKill();
            transform.localPosition = _restLocalPosition;

            // 押し込む量（青い矢印の逆向き・ワールドでの長さ）を、親の拡大率も含めて親の座標に直す
            Vector3 pressOffset = -transform.forward * _pressDepth;
            if (transform.parent != null) pressOffset = transform.parent.InverseTransformVector(pressOffset);
            Vector3 pressedPosition = _restLocalPosition + pressOffset;

            DOTween.Sequence()
                .Append(transform.DOLocalMove(pressedPosition, _pressDuration * 0.4f).SetEase(Ease.OutQuad))
                .Append(transform.DOLocalMove(_restLocalPosition, _pressDuration * 0.6f).SetEase(Ease.OutBack))
                .SetTarget(transform)
                .SetLink(gameObject);
        }

        public void OnInteractHold(PlayerInteraction interactor) { }

        public string GetInteractPrompt() => _action switch
        {
            ButtonAction.Up => "設定温度を上げる",
            ButtonAction.Down => "設定温度を下げる",
            _ => "エアコンの電源を切り替える",
        };
    }
}
