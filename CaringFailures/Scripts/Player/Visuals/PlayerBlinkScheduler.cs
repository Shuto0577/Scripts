using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// ランダムな間隔で瞬きトリガーをAnimatorへ送信する。
    /// 瞬き自体はAnimator側の別レイヤー（AvatarMaskで瞼ボーンのみ適用）で
    /// 再生されるため、このクラスはトリガー送信のスケジューリングのみを担う。
    /// StillHumanBehaviourのUniTaskVoidループと同じ書き方に揃えている。
    /// </summary>
    [RequireComponent(typeof(PlayerVisuals))]
    public class PlayerBlinkScheduler : MonoBehaviour
    {
        [Header("瞬き間隔（秒）")]
        [SerializeField] private float _minInterval = 2f;
        [SerializeField] private float _maxInterval = 6f;

        [SerializeField] private PlayerStunReceiver _stunReceiver;

        private PlayerVisuals _visuals;

        private void Awake()
        {
            _visuals = GetComponent<PlayerVisuals>();
            if (_stunReceiver == null) _stunReceiver = GetComponent<PlayerStunReceiver>();
        }

        private void Start()
        {
            RunBlinkLoopAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid RunBlinkLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                float wait = Random.Range(_minInterval, _maxInterval);
                await UniTask.Delay(System.TimeSpan.FromSeconds(wait), cancellationToken: ct);
                if (ct.IsCancellationRequested) return;

                // IsStun中（ラグドール中）は瞬きしない
                if (_stunReceiver != null && _stunReceiver.IsStunned) continue;

                _visuals.SetTrigger(PlayerAnimHashes.Blink);
            }
        }
    }
}
