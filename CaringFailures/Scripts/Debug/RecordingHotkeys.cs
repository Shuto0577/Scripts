#if UNITY_EDITOR || CF_RECORDING
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 動画撮影用：デバッグパネルを開かずに、一瞬で起きる出来事をキーで発動する。
    ///
    /// パネルのボタンはクリックで押すため、発動の瞬間にパネルとカーソルが録画に映ってしまう。
    /// そのため、撮影したい出来事だけをキーに割り当てる。
    ///
    /// エディタの再生中は常に有効（ビルド前に動作を確認できるようにするため）。
    /// ビルドでは Scripting Define Symbols に CF_RECORDING がある時だけ含まれる。
    /// シーンに置かなくても起動時に自動で生成される（シーンは変更しない）。
    /// 公開用のビルドでは CF_RECORDING を必ず外すこと。
    /// </summary>
    public class RecordingHotkeys : MonoBehaviour
    {
        // 移動・Tab・Q/E などのゲーム操作、デバッグ画面の F2〜F4 と重ならないキーを使う
        private const Key DanceKey = Key.F5;        // 喜びの舞
        private const Key PunchKey = Key.F6;        // 正面攻撃
        private const Key StompKey = Key.F7;        // 地団太
        private const Key SmashKey = Key.F8;        // 物を壊す
        private const Key GrabKey = Key.F9;         // 掴み
        private const Key GameOverKey = Key.F10;    // ゲームオーバー（不満度Maxの追跡から）

        // ジャンプスケアはテンキーの1〜9で、JumpscareDirector.Performances の並び順に対応する
        private static readonly Key[] JumpscareKeys =
        {
            Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5,
            Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9,
        };

        private BaseCaringTargetBehaviour _target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject(nameof(RecordingHotkeys));
            DontDestroyOnLoad(go);
            go.AddComponent<RecordingHotkeys>();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            // シーン遷移で世話対象が入れ替わるため、見失ったら探し直す
            if (_target == null) _target = FindAnyObjectByType<BaseCaringTargetBehaviour>();
            if (_target == null) return;

            if (_target is StillHumanBehaviour stillHuman)
            {
                if (keyboard[DanceKey].wasPressedThisFrame) _target.StateMachine.ChangeState(stillHuman.DanceState);
                // 攻撃中に押し直すと、別の攻撃なら途中で切り替わり、同じ攻撃なら Trigger が残って終わった後にもう一度振るため、攻撃中は受け付けない
                if (keyboard[PunchKey].wasPressedThisFrame && _target.StateMachine.CurrentState != stillHuman.PunchState)
                    _target.StateMachine.ChangeState(stillHuman.PunchState);
                if (keyboard[SmashKey].wasPressedThisFrame) _target.StateMachine.ChangeState(stillHuman.SmashState);
                if (keyboard[GrabKey].wasPressedThisFrame) _target.StateMachine.ChangeState(stillHuman.GrabState);
                if (keyboard[StompKey].wasPressedThisFrame) stillHuman.PlayGestureInPlace(StillHumanAnimHashes.Action_Stomp);
            }

            if (keyboard[GameOverKey].wasPressedThisFrame) _target.BeginGameOver();

            HandleJumpscareKeys(keyboard);
        }

        private static void HandleJumpscareKeys(Keyboard keyboard)
        {
            var director = JumpscareDirector.Instance;
            if (director == null) return;

            for (int i = 0; i < JumpscareKeys.Length; i++)
            {
                if (!keyboard[JumpscareKeys[i]].wasPressedThisFrame) continue;

                var performance = director.Performances.Where(p => p != null).ElementAtOrDefault(i);
                if (performance == null) return;

                // 世話フェーズ中でない、またはすでに演出中なら再生されない（パネルと同じ挙動）
                director.TryPlay(performance);
                return;
            }
        }
    }
}
#endif
