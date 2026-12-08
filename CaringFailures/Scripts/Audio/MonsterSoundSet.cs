using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// 化け物の体の音（アニメーションに合わせて鳴らす音と、ステータス中に時々鳴る音）のまとめ。化け物の種類ごとに1つ作る。
    /// アニメーションイベントは「どの音か」を選ぶだけにし、鳴らす音と鳴らし方の設定はすべてここに置く
    /// （他の音と同じく、データの欄に SoundCue を入れる形に揃えるため）。
    ///
    /// 同じ化け物を映すもの（ジャンプスケア用の複製など）も同じデータを参照するので、ここを変えれば全部に効く。
    /// 1つの音で素材を複数使いたいときは、その SoundCue の Clips に複数入れる（毎回ランダムに1つ鳴る）。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Audio/MonsterSoundSet", fileName = "NewMonsterSoundSet")]
    public class MonsterSoundSet : ScriptableObject
    {
        [Header("音（アニメーションイベントの Function で選ぶ）")]
        [Tooltip("PlayFootstep：足音")]
        [SerializeField] private SoundCue _footstep;

        [Tooltip("PlayNeckCrack：首を鳴らす音")]
        [SerializeField] private SoundCue _neckCrack;

        [Tooltip("PlayEat：食べる音")]
        [SerializeField] private SoundCue _eat;

        [Tooltip("ExcrementDrop：排せつ音（排泄物を出すイベントと共通）")]
        [SerializeField] private SoundCue _excrete;

        [Tooltip("PlayVoice：うなり声などの発声")]
        [SerializeField] private SoundCue _voice;

        [Tooltip("GameOver前の叫び演出ボイス")]
        [SerializeField] private SoundCue _scream;

        [Tooltip("StompImpact：地団太で床を叩く音（破片を飛ばすイベントと同じコマで鳴る）")]
        [SerializeField] private SoundCue _stomp;

        [Tooltip("攻撃時の声")]
        [SerializeField] private SoundCue _attackVoice;

        [Header("ステータス中に時々鳴る音（CaringTargetStatusSounds が鳴らす）")]
        [Tooltip("ステータスが付いている間、ランダムな間隔で体から鳴らす音（ルンルンの鼻歌・空腹の腹の音など）。" +
                 "同じ時に鳴るのは1つだけで、鳴っている間に別の音の番が来たらその回は鳴らさない")]
        [SerializeField] private StatusSoundEntry[] _statusSounds = Array.Empty<StatusSoundEntry>();

        [Tooltip("この重み以上で再生中のクリップのイベントだけ鳴らす。" +
                 "Blend Tree で歩きなどを混ぜている間は混ぜた全クリップのイベントが届くため、弱い方を鳴らさず足音の重なりを防ぐ")]
        [SerializeField, Range(0f, 1f)] private float _minClipWeight = 0.5f;

        public SoundCue Footstep => _footstep;
        public SoundCue NeckCrack => _neckCrack;
        public SoundCue Eat => _eat;
        public SoundCue Excrete => _excrete;
        public SoundCue Voice => _voice;        
        public SoundCue Scream => _scream;
        public SoundCue Stomp => _stomp;
        public SoundCue AttackVoice => _attackVoice;
        public IReadOnlyList<StatusSoundEntry> StatusSounds => _statusSounds;

        public float MinClipWeight => _minClipWeight;
    }

    /// <summary>ステータス1つぶんの「時々鳴る音」の設定。</summary>
    [System.Serializable]
    public class StatusSoundEntry
    {
        [Tooltip("このステータスが付いている間だけ鳴らす")]
        [SerializeField] private StatusType _status;

        [Tooltip("鳴らす音")]
        [SerializeField] private SoundCue _cue;

        [Tooltip("次に鳴らすまでの間隔の最短（秒）。世話時間で数える。ステータスが付いた直後もこの間隔を空けてから鳴る")]
        [SerializeField, Min(0f)] private float _minInterval = 15f;

        [Tooltip("次に鳴らすまでの間隔の最長（秒）。最短との間でランダムに決める")]
        [SerializeField, Min(0f)] private float _maxInterval = 30f;

        public StatusType Status => _status;
        public SoundCue Cue => _cue;

        public float PickInterval() => Random.Range(_minInterval, Mathf.Max(_minInterval, _maxInterval));
    }
}
