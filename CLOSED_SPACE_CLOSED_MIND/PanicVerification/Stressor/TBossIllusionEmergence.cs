using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用の幻影・本物の、煙からの出入りを受け持つ（突っ込んでくる幻影と、ダメージを与える偽物の両方で使う）。
    ///   - 出てくる地点: マップ内（NavMesh の上）のどこかから、プレイヤーから離れていて、歩いてプレイヤーまで来られ、
    ///     地点どうしが近すぎない所を選ぶ（すぐ近くに出すと、出た瞬間に襲われて避けようがないため）
    ///   - 出てくる時: 地点で煙の柱を上げ、少し待ってから、透けた状態から現す
    ///   - 本物が消える時: 足元から煙を上げ、煙が体を覆ってから透けて消す
    /// </summary>
    public sealed class TBossIllusionEmergence : MonoBehaviour
    {
        // プレイヤーの位置を NavMesh に合わせる時に探す距離（m）。歩いて来られるかを調べる始点にする
        private const float NavMeshSampleDistance = 2f;

        // 出てくる地点を探す回数。条件に合う点を探す
        private const int PointSearchAttempts = 40;

        [SerializeField]
        private TutorialBossController _boss;

        [Tooltip("消える・出てくる時の煙")]
        [SerializeField]
        private GameObject _smokeEffect;

        [Tooltip("体を透けさせるための、ボスの体のマテリアルと透明版の組")]
        [SerializeField]
        private FadeMaterialPair[] _fadeMaterials = new FadeMaterialPair[0];

        [Header("出てくる地点")]
        [Tooltip("煙の柱が上がる地点の、プレイヤーからの最小の距離（m）")]
        [SerializeField]
        [Min(1f)]
        private float _minDistanceFromPlayer = 12f;

        [Tooltip("煙の柱が上がる地点どうしの最小の間隔（m）")]
        [SerializeField]
        [Min(0f)]
        private float _minSpacing = 5f;

        [Header("煙に消える・煙から出る")]
        [Tooltip("煙が上がり始めてから、本物の体が透け始めるまで（秒）。煙が体を覆うまで待つ")]
        [SerializeField]
        [Min(0f)]
        private float _vanishFadeDelay = 0.55f;

        [Tooltip("透け始めてから消えきるまで（秒）")]
        [SerializeField]
        [Min(0.05f)]
        private float _vanishFadeSeconds = 0.5f;

        [Tooltip(
            "煙の柱が上がってから、そこから走り出てくるまで（秒）。どこから来るか分かる間を取る"
        )]
        [SerializeField]
        [Min(0f)]
        private float _smokeLeadSeconds = 0.6f;

        [Tooltip("走り出しながら、透けた状態から元の見た目に戻るまで（秒）")]
        [SerializeField]
        [Min(0.05f)]
        private float _appearFadeSeconds = 0.4f;

        [Header("音")]
        [Tooltip("煙に消える時の音")]
        [SerializeField]
        private SoundCue _vanishSound;

        [Tooltip("煙の柱が上がる時の音")]
        [SerializeField]
        private SoundCue _emergeSound;

        private readonly System.Random _random = new System.Random();
        private TBossSmokeFade _bossFade;

        /// <summary>体のマテリアルと透明版の組（幻影の体を透けさせる時にも使う）。</summary>
        public IReadOnlyList<FadeMaterialPair> FadeMaterials => _fadeMaterials;

        /// <summary>透けた状態から元の見た目に戻るまで（秒）。</summary>
        public float AppearFadeSeconds => _appearFadeSeconds;

        /// <summary>透けて消えきるまで（秒）。</summary>
        public float VanishFadeSeconds => _vanishFadeSeconds;

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: ボス（_boss）が未設定です");
            Assert.IsNotNull(_smokeEffect, $"{name}: 煙のエフェクトが未設定です");
        }

        // 本物も幻影と同じく、煙の中で透けて消える・現れる。
        // ボスは戦闘エリアに入るまで非アクティブだが、同じ GameObject の部品の追加と描画の集め直しはそれまでにできる
        private void Start()
        {
            _bossFade = _boss.gameObject.AddComponent<TBossSmokeFade>();
            _bossFade.Initialize(_fadeMaterials);
        }

        /// <summary>
        /// 出てくる地点を count 個選ぶ（マップ内の、プレイヤーから離れていて、歩いて来られる場所）。
        /// 見つからなかった分は減る（プレイヤーのすぐ近くに出して、出た瞬間に襲う形にはしない）。
        /// </summary>
        public List<Vector3> PickPoints(int count)
        {
            NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
            var sampler = new PanicStressorTriangleSampler(
                triangulation.vertices,
                triangulation.indices
            );
            var points = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                if (TryPickPoint(sampler, points, out Vector3 point))
                    points.Add(point);
            }
            if (points.Count < count)
            {
                Debug.LogWarning(
                    $"{name}: 出てくる地点が {count} か所中 {points.Count} か所しか見つかりません（プレイヤーから {_minDistanceFromPlayer}m 以上・地点どうし {_minSpacing}m 以上）"
                );
            }
            return points;
        }

        /// <summary>地点で煙の柱を上げ、少し待ってから onAppear を呼ぶ（呼ばれた側が透けた状態から現す）。</summary>
        public IEnumerator EmergeAt(Vector3 point, System.Action onAppear)
        {
            PlaySmoke(point, _emergeSound);
            yield return new WaitForSeconds(_smokeLeadSeconds);
            onAppear();
        }

        /// <summary>
        /// 本物を煙に消す。攻撃・掴み・怯みの途中では消さず、区切りがつくのを待つ。消えきるまで見届け、
        /// 途中でボスが煙のステートから外れたら（プレイヤーが倒れて巡回へ戻った等）、区切りがつき次第やり直す。
        /// </summary>
        /// <param name="maxHiddenSeconds">
        /// 呼び戻されないまま消えていられる上限（秒）。呼んだ側の演出の長さより長くする（短いと、演出の途中で本物がひとりでに現れる）。
        /// </param>
        public IEnumerator VanishReal(System.Func<bool> canContinue, float maxHiddenSeconds)
        {
            while (!_boss.IsHiddenInSmoke)
            {
                if (!canContinue())
                    yield break;

                if (
                    !_boss.IsInSmokeAmbush
                    && _boss.TryStartSmokeAmbush(
                        _bossFade,
                        _vanishFadeDelay,
                        _vanishFadeSeconds,
                        maxHiddenSeconds
                    )
                )
                {
                    PlaySmoke(_boss.transform.position, _vanishSound);
                    PanicStressorLog.Mark("本物が煙に消える");
                }
                yield return null;
            }
        }

        /// <summary>煙に消えている本物を、地点で煙の柱を上げてから現す（現れた本物は走り込んで踏み込み斬りを出す）。</summary>
        public IEnumerator EmergeReal(Vector3 point) =>
            EmergeAt(point, () => _boss.EmergeFromSmoke(point, _appearFadeSeconds));

        /// <summary>煙を上げて音を鳴らす。</summary>
        public void PlaySmoke(Vector3 position, SoundCue sound)
        {
            EffectPool.Play(_smokeEffect, position, Quaternion.identity);
            GameAudio.PlaySe(sound, position, this);
        }

        /// <summary>消える時の煙と音を出す（幻影が消える時など）。</summary>
        public void PlayVanishSmoke(Vector3 position) => PlaySmoke(position, _vanishSound);

        private bool TryPickPoint(
            PanicStressorTriangleSampler sampler,
            List<Vector3> others,
            out Vector3 point
        )
        {
            point = default;
            if (!sampler.HasArea)
                return false;
            if (
                !NavMesh.SamplePosition(
                    _boss.Player.transform.position,
                    out NavMeshHit playerHit,
                    NavMeshSampleDistance,
                    NavMesh.AllAreas
                )
            )
            {
                return false;
            }

            var path = new NavMeshPath();
            for (int i = 0; i < PointSearchAttempts; i++)
            {
                Vector3 candidate = sampler.Pick(_random);
                if (HorizontalDistance(candidate, playerHit.position) < _minDistanceFromPlayer)
                    continue;
                if (IsTooCloseToAny(candidate, others))
                    continue;
                // 柵の外など、歩いてプレイヤーまで来られない場所は除く
                if (
                    !NavMesh.CalculatePath(candidate, playerHit.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete
                )
                {
                    continue;
                }

                point = candidate;
                return true;
            }
            return false;
        }

        private bool IsTooCloseToAny(Vector3 candidate, List<Vector3> others)
        {
            foreach (Vector3 other in others)
            {
                if (HorizontalDistance(candidate, other) < _minSpacing)
                    return true;
            }
            return false;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b) =>
            Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
