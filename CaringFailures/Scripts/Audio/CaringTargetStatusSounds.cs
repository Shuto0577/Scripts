using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ステータスが付いている間、ランダムな間隔で化け物の体から音を鳴らす（ルンルンの鼻歌・空腹の腹の音など）。
    /// どのステータスで何をどの間隔で鳴らすかは MonsterSoundSet の「ステータス中に時々鳴る音」に並べる。
    ///
    /// 鼻歌のように数秒続く音は、鳴っている間も化け物が歩くので、置いた位置で鳴る WorldSoundPlayer ではなく
    /// 自前の AudioSource（化け物と一緒に動く）で鳴らす。
    ///
    /// 眠っている間・ジャンプスケア・ゲームオーバー中は鳴らさず、鳴っている途中ならフェードして止める。
    /// 間隔は世話時間で数える（照明をつける前やジャンプスケア中は進めない）。
    /// </summary>
    public class CaringTargetStatusSounds : MonoBehaviour
    {
        /// <summary>止めるときのフェード時間（秒）。ブツッと切れる音を避ける</summary>
        private const float FadeOutDuration = 0.4f;

        [Tooltip("この化け物の音のデータ（アニメーションの音と同じもの）")]
        [SerializeField] private MonsterSoundSet _soundSet;

        private BaseCaringTargetBehaviour _behaviour;
        private AudioSource _source;

        /// <summary>音ごとの、次に鳴らすまでの残り秒数。負ならまだ数え始めていない（ステータスが付いていない）</summary>
        private float[] _remaining = System.Array.Empty<float>();

        /// <summary>いま鳴っている音の番号。鳴っていなければ -1</summary>
        private int _playingIndex = -1;

        private void Awake()
        {
            _behaviour = GetComponent<BaseCaringTargetBehaviour>();
            if (_behaviour == null)
                Debug.LogError($"[音] {name} の CaringTargetStatusSounds は世話対象と同じ GameObject に付けること。ステータスの音が鳴らない。", this);
            if (_soundSet == null)
                Debug.LogError($"[音] {name} の CaringTargetStatusSounds に MonsterSoundSet が未設定のため、ステータスの音が鳴らない。", this);

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
        }

        private void OnDisable()
        {
            _source.DOKill();
            _source.Stop();
            _playingIndex = -1;
        }

        private void Update()
        {
            if (_behaviour == null || _soundSet == null) return; // Awake でエラーを出している

            var entries = _soundSet.StatusSounds;
            if (_remaining.Length != entries.Count) ResetTimers(entries.Count);

            StopIfNoLongerAllowed(entries);

            if (!GameStateMachine.IsCaringPhaseActive) return;

            for (int i = 0; i < entries.Count; i++)
            {
                if (!_behaviour.StatusController.HasStatus(entries[i].Status))
                {
                    _remaining[i] = -1f;
                    continue;
                }

                // 付いた直後に鳴ると「付いた瞬間の効果音」に聞こえるため、最初も間隔を空ける
                if (_remaining[i] < 0f) _remaining[i] = entries[i].PickInterval();

                _remaining[i] -= Time.deltaTime;
                if (_remaining[i] > 0f) continue;

                _remaining[i] = entries[i].PickInterval();
                if (_playingIndex < 0 && IsAllowed(entries[i])) Play(i, entries[i]);
            }
        }

        private void ResetTimers(int count)
        {
            _remaining = new float[count];
            for (int i = 0; i < count; i++) _remaining[i] = -1f;
            _playingIndex = -1;
        }

        /// <summary>鳴っている音が、ステータスが外れた・眠った・演出に入ったなどで鳴らせなくなったらフェードして止める。</summary>
        private void StopIfNoLongerAllowed(IReadOnlyList<StatusSoundEntry> entries)
        {
            if (_playingIndex < 0) return;

            if (!_source.isPlaying)
            {
                _playingIndex = -1;
                return;
            }

            if (IsAllowed(entries[_playingIndex])) return;

            _playingIndex = -1;
            _source.DOKill();
            _source.DOFade(0f, FadeOutDuration).SetLink(gameObject).OnComplete(_source.Stop);
        }

        private bool IsAllowed(StatusSoundEntry entry)
        {
            if (!_behaviour.StatusController.HasStatus(entry.Status)) return false;

            // 眠っているのに鼻歌が聞こえるのは不自然なので、眠っている間はどの音も鳴らさない
            if (_behaviour.StatusController.HasStatus(StatusType.Napping)) return false;

            return !_behaviour.IsInJumpscare && !_behaviour.IsGameOverInProgress;
        }

        private void Play(int index, StatusSoundEntry entry)
        {
            if (entry.Cue == null || !entry.Cue.HasClip)
            {
                UnassignedSoundWarning.WarnOnce(this, entry.Cue == null
                    ? $"ステータス「{entry.Status}」の音"
                    : $"音「{entry.Cue.name}」の素材");
                return;
            }

            _source.DOKill();
            entry.Cue.ApplyTo(_source);
            _source.clip = entry.Cue.PickClip();
            _source.Play();
            _playingIndex = index;
        }
    }
}
