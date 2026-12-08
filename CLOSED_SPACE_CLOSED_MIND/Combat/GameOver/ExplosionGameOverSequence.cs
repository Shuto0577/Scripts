using System;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 爆発によるゲームオーバーの演出（時間切れなど）を始める。
    /// 演出の中身（縦揺れ・地鳴り・白フェード・爆発音・黒フェード・ゲームオーバーの表示とその時間）は、
    /// すべて Timeline のアセットと各部品の Inspector で決める。このクラスは、始めた時にプレイヤーの操作を止めて Timeline を再生するだけ。
    /// 演出の途中で鳴らす音・揺れ・プレイヤーを倒れた扱いにする処理は、Timeline のシグナルから各部品を呼ぶ（挙動ごとに部品を分ける）。
    /// </summary>
    public sealed class ExplosionGameOverSequence : MonoBehaviour
    {
        [Tooltip("演出の Timeline を再生する PlayableDirector")]
        [SerializeField]
        private PlayableDirector _director;

        private bool _hasStarted;

        /// <summary>演出を始めた（敵を止めるなど、呼んだ側の事情で行うことはここで受ける）。</summary>
        public event Action Started;

        /// <summary>演出を始めたか。</summary>
        public bool HasStarted => _hasStarted;

        private void Awake()
        {
            Assert.IsNotNull(_director, $"{name}: PlayableDirector が未設定です");
            _director.playOnAwake = false;
        }

        /// <summary>演出を始める。2回目以降は何もしない。</summary>
        public void Play()
        {
            if (_hasStarted)
                return;

            _hasStarted = true;
            LockPlayer();
            Started?.Invoke();
            _director.Play();
        }

        // 演出の間に動いたり攻撃したりできないよう、入力を止めて残っている入力を消す（倒れた時と同じ止め方）
        private static void LockPlayer()
        {
            PlayerController player = PlayerRegistry.Current;
            if (player == null)
            {
                Debug.LogError(
                    "[ゲームオーバー] プレイヤーが見つからないため、操作を止められません"
                );
                return;
            }

            player.Conditions.Set(player, PlayerLock.All);
            if (player.TryGetComponent(out PlayerInput playerInput))
                playerInput.DeactivateInput();
            if (player.TryGetComponent(out PlayerInputHandler input))
                input.ClearAllInput();
        }
    }
}
