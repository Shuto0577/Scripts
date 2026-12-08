using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;

namespace CaringFailures
{
    /// <summary>
    /// ジャンプスケア1種類ぶんの演出。シーンに置いて、その演出だけの立ち位置と見せ方を持つ。
    ///
    /// カメラ演出・テレポート・部屋の封鎖・時間管理といった全演出に共通する部分は
    /// JumpscareDirector 側が持つ。ここが受け持つのは「この演出ならではの部分」だけ、
    /// つまり立ち位置と角度、世話対象の見せ方、専用の小道具や照明である。
    ///
    /// 演出を増やすときは、このクラスを継承したコンポーネントを作ってシーンに置き、
    /// JumpscareDirector の一覧へ登録する。
    /// </summary>
    public abstract class JumpscarePerformance : MonoBehaviour
    {
        /// <summary>毎フレーム延長する注視時間。演出が終われば延長が止まり、自然に視線が外れる。</summary>
        private const float LookRefreshDuration = 0.5f;

        [Header("演出位置")]
        [Tooltip("この演出でプレイヤーを立たせる位置。向きもここに合わせるため、見せたい方向へ向けて置くこと")]
        [SerializeField] private Transform _playerAnchor;

        [Tooltip("この演出で世話対象を置く位置と角度")]
        [SerializeField] private Transform _caringTargetAnchor;

        [Header("抽選")]
        [Tooltip("どの演出を出すかの抽選の重み。0にするとこの演出は選ばれなくなる")]
        [SerializeField] private float _selectionWeight = 1f;

        [Header("音")]
        [Tooltip("この演出の間だけ流す BGM")]
        [SerializeField] private SoundCue _bgm;

        [Tooltip("BGM より先に鳴らす始まりの音（ディスコの開始音など）。空なら BGM をすぐ流す")]
        [SerializeField] private SoundCue _introSound;

        [Tooltip("始まりの音が鳴り終わる何秒前から BGM を重ね始めるか。ぴったり続けると間に無音ができて不自然になるため")]
        [SerializeField, Min(0f)] private float _bgmOverlap = 0.3f;

        private CancellationTokenSource _bgmCts;

        /// <summary>演出の BGM の出入りのフェード（秒）。画面の切り替わりに合わせるため短くする</summary>
        private const float BgmFadeDuration = 0.2f;

        public Transform PlayerAnchor => _playerAnchor;
        public Transform CaringTargetAnchor => _caringTargetAnchor;

        /// <summary>
        /// 世話対象を置く位置と角度。既定では Caring Target Anchor そのもの。
        /// 円状に並べるなど、置き場所を演出側で計算する場合はオーバーライドする。
        /// JumpscareStage が EnterStage で呼ぶ。
        /// </summary>
        public virtual void GetCaringTargetPose(out Vector3 position, out Quaternion rotation)
        {
            position = _caringTargetAnchor.position;
            rotation = _caringTargetAnchor.rotation;
        }
        public float SelectionWeight => Mathf.Max(0f, _selectionWeight);

        /// <summary>
        /// 世話対象を NavMesh の無い場所（天井など）へ置く演出かどうか。
        /// true の場合、JumpscareStage は NavMeshAgent に位置を触らせないようにしてから直接置く。
        /// </summary>
        public virtual bool PlacesTargetOffNavMesh => false;

        /// <summary>
        /// 通常の演出の見せ方（画面を赤く染める＋部屋の照明をちらつかせる）を使うか。
        /// ディスコのように独自の照明演出を持つ演出は false にして自前で行う。
        /// </summary>
        public virtual bool UsesDefaultRoomEffects => true;

        /// <summary>演出中、世話対象にプレイヤーを見つめ続けさせるか。</summary>
        protected virtual bool LooksAtPlayer => true;

        /// <summary>演出中の世話対象。演出していない間は null</summary>
        protected BaseCaringTargetBehaviour Target { get; private set; }

        /// <summary>演出中かどうか</summary>
        public bool IsPerforming => Target != null;

        protected virtual void Awake()
        {
            Assert.IsNotNull(_playerAnchor, $"[{name}] プレイヤーの演出位置が未設定のため、この演出は正しい立ち位置にならない。");
            Assert.IsNotNull(_caringTargetAnchor, $"[{name}] 世話対象の演出位置が未設定のため、この演出は正しい立ち位置にならない。");
        }

        /// <summary>演出を開始します。JumpscareDirector から呼ばれます。</summary>
        public void Begin(BaseCaringTargetBehaviour target)
        {
            Target = target;

            CancelBgmStart();
            _bgmCts = new CancellationTokenSource();
            StartBgmAsync(_bgmCts.Token).Forget();

            // 演出中は首が捻じれようと構わないので、距離・角度の制限を外して見つめ続けさせる。
            // 外さないと、天井に張り付いたときや背後に回り込まれたときに視線が外れてしまう。
            if (LooksAtPlayer) Target.SetIgnoreLookRestrictions(true);

            OnBegin();
        }

        /// <summary>
        /// 演出を終了し、演出のために変えたものをすべて元へ戻します。
        /// 中断時の後始末からも呼ばれるため、演出していないときに呼ばれても問題ないようにしてあります。
        /// </summary>
        public void End()
        {
            if (Target == null) return;

            OnEnd();
            CancelBgmStart();
            BgmPlayer.Stop(BgmLayer.Overlay, BgmFadeDuration);

            Target.SetIgnoreLookRestrictions(false);
            Target = null;
        }

        /// <summary>
        /// 始まりの音を鳴らし、鳴り終わる少し前から BGM を重ねる。
        /// 部屋の環境音は止めず、その上に重ねて鳴らす。切り替わりの瞬間に合わせたいので、フェードは短くする。
        /// </summary>
        private async UniTaskVoid StartBgmAsync(CancellationToken token)
        {
            if (_introSound != null)
            {
                float introLength = WorldSoundPlayer.Play(_introSound, transform.position, this);
                float wait = Mathf.Max(0f, introLength - _bgmOverlap);
                if (wait > 0f)
                {
                    bool cancelled = await UniTask.Delay(TimeSpan.FromSeconds(wait), cancellationToken: token)
                        .SuppressCancellationThrow();
                    if (cancelled) return;
                }
            }

            BgmPlayer.Play(_bgm, BgmLayer.Overlay, BgmFadeDuration);
        }

        /// <summary>演出が始まりの音の途中で終わったとき、後から BGM が鳴り出さないようにする</summary>
        private void CancelBgmStart()
        {
            _bgmCts?.Cancel();
            _bgmCts?.Dispose();
            _bgmCts = null;
        }

        protected virtual void OnDestroy() => CancelBgmStart();

        private void Update()
        {
            if (Target == null) return;

            // 首だけで追うので、演出用の姿勢（天井で逆さ等）を崩さずに見つめ続けられる
            if (LooksAtPlayer) Target.LookAtPlayer(LookRefreshDuration, lockTarget: true);

            OnPerformanceUpdate();
        }

        /// <summary>演出の開始時に一度だけ行う処理。アニメーションのフラグや小道具の表示など。</summary>
        protected abstract void OnBegin();

        /// <summary>演出の終了時に、開始時に変えたものを元へ戻す処理。</summary>
        protected abstract void OnEnd();

        /// <summary>演出中、毎フレーム行う処理。追従など継続的な動きが必要な演出だけ実装します。</summary>
        protected virtual void OnPerformanceUpdate() { }
    }
}
