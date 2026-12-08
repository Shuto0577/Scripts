using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 手のアイテムを使ったときの音を鳴らす。プレイヤーのルート（PlayerInteraction と同じ物）に付ける。
    /// 鳴らす音はアイテムのデータ（ItemData の「使ったときの音」）が持つので、アイテムを増やしてもここは変えなくてよい。
    ///
    /// 長押しで使い続ける音は「最後に使われた時刻」で止める。離した通知が届かなくても必ず止まり、
    /// 鳴りっぱなしで固まらない（FoodPourEffect と同じ考え方）。
    ///
    /// 単押しでも少しだけ使う（餌を少量注ぐ等）アイテムは、同じ使い続ける音を短い間だけ鳴らす。
    /// 単発の音で鳴らすと、離しても鳴り残り、連打で重なるため、ループ側の再生口を共用して延長だけにする。
    /// </summary>
    [RequireComponent(typeof(PlayerInteraction))]
    public class ItemUseSounds : MonoBehaviour
    {
        [Tooltip("使い続ける操作が途切れてから音を止めるまでの猶予（秒）。" +
                 "長押し中の1フレームの取りこぼしで音が途切れないよう、わずかに持たせる")]
        [SerializeField, Min(0f)] private float _stopDelay = 0.15f;

        [Tooltip("単押しで使ったとき、使い続ける音を鳴らしておく長さ（秒）。この後フェードして止まる")]
        [SerializeField, Min(0f)] private float _tapLoopDuration = 0.35f;

        private PlayerInteraction _interaction;
        private Transform _loopEmitter;
        private LoopingSound _loop;
        private float _loopHoldUntil = -1f;

        private void Awake()
        {
            _interaction = GetComponent<PlayerInteraction>();

            // 使っている場所（拭いている面など）へ音の位置を寄せるため、動かせる専用の物から鳴らす
            var emitter = new GameObject("ItemUseLoopSound");
            emitter.transform.SetParent(transform, false);
            _loopEmitter = emitter.transform;
            _loop = new LoopingSound(emitter);
        }

        private void OnEnable()
        {
            _interaction.ItemUsed += OnItemUsed;
            _interaction.ItemUsing += OnItemUsing;
        }

        private void OnDisable()
        {
            _interaction.ItemUsed -= OnItemUsed;
            _interaction.ItemUsing -= OnItemUsing;
            _loop.StopImmediately();
            _loopHoldUntil = -1f;
        }

        // 使ったときの音は無いアイテムが多い（餌は注ぐ音だけ等）ので、空なら警告せず鳴らさない

        private void OnItemUsed(ItemData item, Vector3 position)
        {
            if (item.UseSound != null) WorldSoundPlayer.Play(item.UseSound, position, this);
            if (item.UsingLoopSound != null) HoldLoop(item.UsingLoopSound, position, _tapLoopDuration);
        }

        private void OnItemUsing(ItemData item, Vector3 position)
        {
            if (item.UsingLoopSound == null) return;
            HoldLoop(item.UsingLoopSound, position, _stopDelay);
        }

        /// <summary>
        /// 使い続ける音を、少なくとも今から holdDuration 秒は鳴らしておく。
        /// 既に長く鳴らす予定なら縮めない（単押し直後の長押しで音が途切れないように）。
        /// </summary>
        private void HoldLoop(SoundCue cue, Vector3 position, float holdDuration)
        {
            _loopEmitter.position = position;
            _loopHoldUntil = Mathf.Max(_loopHoldUntil, Time.time + holdDuration);
            _loop.Play(cue, this);
        }

        private void Update()
        {
            if (_loopHoldUntil < 0f || Time.time <= _loopHoldUntil) return;

            _loopHoldUntil = -1f;
            _loop.Stop();
        }
    }
}
