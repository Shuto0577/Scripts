using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用の、ダメージを与える偽物を出す（検証用シーン PanicVerify_TBoss にだけ置く）。
    /// 本物の HP が決めた割合を切ったら、マップ内のどこかの煙から1体現し、以後ずっと戦わせる（本物が倒れたら消す）。
    ///
    /// 偽物は本物のボスを複製して作るので、行動の仕組み（AI）も攻撃も本物と同じで、攻撃は本当に当たる。
    /// 殴っても消えず、体力も減らず、怯みもしない（TutorialBossGuard を幻影にして、通る当たりをすべて受け止める）。
    /// 殴ると当たった所が霧のように崩れて穴が開き、黒い霧が広がって、本物と違う音を出す（<see cref="IllusionHitFeedback"/>）。
    /// 複製から外す物: BGM の切り替え（二重に切り替わるため）、実行中に作られた目の光の板（光ったままの目が偽物の手がかりになるため）。
    /// </summary>
    public sealed class TBossFakeSpawner : MonoBehaviour
    {
        // 実行中に TutorialBossEyeGlint が作る目の光の板の名前の始まり。複製に持ち越さない
        private static readonly string[] RuntimeEyeQuadPrefixes =
        {
            "EyeGlintCore_",
            "EyeGlintStreak_",
        };

        [SerializeField]
        private TutorialBossController _boss;

        [SerializeField]
        private TBossIllusionEmergence _emergence;

        [SerializeField]
        private IllusionHitFeedback _hitFeedback;

        [Tooltip("本物の HP がこの割合を切ったら、偽物を出す")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _spawnHpRatio = 0.5f;

        [Header("確認用")]
        [Tooltip(
            "検証の流れ（起動用シーンから順に遊ぶ）を通さず、このシーンを直接再生した時も偽物を出す"
        )]
        [SerializeField]
        private bool _playOutsideFlow = true;

        private EnemyStatus _bossStatus;
        private TutorialBossController _fake;
        private bool _hasRequestedSpawn;

        /// <summary>偽物が出ているか（本物の目の点滅・見失わない設定に使う）。</summary>
        public bool HasFake => _fake != null;

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: ボス（_boss）が未設定です");
            Assert.IsNotNull(_emergence, $"{name}: 煙からの出入り（_emergence）が未設定です");
            Assert.IsNotNull(
                _hitFeedback,
                $"{name}: 殴った時の見た目と音（_hitFeedback）が未設定です"
            );

            if (!PanicVerificationFlow.IsRunning && !_playOutsideFlow)
                enabled = false;
        }

        // ボスは戦闘エリアに入るまで非アクティブなので、ボスの初期化を待たずに取れる部品だけを取る
        private void Start()
        {
            _bossStatus = _boss.GetComponent<EnemyStatus>();
            Assert.IsNotNull(_bossStatus, $"{_boss.name}: EnemyStatus がありません");
            _bossStatus.HpChanged += OnBossHpChanged;
            _bossStatus.OnDeathTriggered += OnBossDied;
        }

        private void OnDestroy()
        {
            if (_bossStatus == null)
                return;
            _bossStatus.HpChanged -= OnBossHpChanged;
            _bossStatus.OnDeathTriggered -= OnBossDied;
        }

        /// <summary>HP を削らなくても、今すぐ偽物を出す（確認用）。再生中で、ボスと交戦している時だけ出る。</summary>
        [ContextMenu("今すぐ偽物を出す（確認用・再生中のみ）")]
        private void SpawnNowForCheck()
        {
            if (!Application.isPlaying || _bossStatus == null || !_boss.isActiveAndEnabled)
            {
                Debug.LogWarning($"{name}: 再生中で、ボスが戦闘エリアで動いている時だけ出せます");
                return;
            }
            RequestSpawn();
        }

        private void OnBossHpChanged(float currentHp, float maxHp)
        {
            if (maxHp > 0f && currentHp / maxHp < _spawnHpRatio && !_bossStatus.IsDead)
                RequestSpawn();
        }

        private void RequestSpawn()
        {
            if (_hasRequestedSpawn)
                return;
            _hasRequestedSpawn = true;
            StartCoroutine(Spawn());
        }

        private IEnumerator Spawn()
        {
            // 本物が煙の中で透けている最中に複製すると、透明の見た目まで写るため、煙から出ているのを待つ
            while (_boss.IsInSmokeAmbush && !_bossStatus.IsDead)
                yield return null;
            if (_bossStatus.IsDead || _boss.IsPlayerDead)
                yield break;

            List<Vector3> points = _emergence.PickPoints(1);
            if (points.Count == 0)
            {
                Debug.LogWarning($"{name}: 偽物を出す地点が見つからないため、出しません");
                yield break;
            }

            Vector3 point = points[0];
            TutorialBossController fake = CreateHiddenFake(point);
            yield return _emergence.EmergeAt(point, () => Reveal(fake));
        }

        /// <summary>本物を複製し、持ち越してはいけない物を外して、消えた状態で有効にする。</summary>
        private TutorialBossController CreateHiddenFake(Vector3 position)
        {
            // 有効になる前（Awake の前）に部品を外すため、非アクティブの親の下に複製する
            var holder = new GameObject("FakeHolder");
            holder.SetActive(false);
            GameObject fakeObject = Instantiate(
                _boss.gameObject,
                position,
                _boss.transform.rotation,
                holder.transform
            );
            fakeObject.name = "TBossFake";

            // 発見音・BGM は本物だけが鳴らす（偽物が見つけるたびに鳴ったり、曲を取り合ったりしないため）
            if (fakeObject.TryGetComponent(out TutorialBossAlertAudio alertAudio))
                DestroyImmediate(alertAudio);
            if (fakeObject.TryGetComponent(out PanicVerificationBgm bgm))
                DestroyImmediate(bgm);
            RemoveRuntimeEyeQuads(fakeObject.transform);

            var fade = fakeObject.GetComponent<TBossSmokeFade>();
            Assert.IsNotNull(
                fade,
                $"{name}: 偽物に TBossSmokeFade がありません（本物に付けた物を複製しているはず）"
            );
            fade.Initialize(_emergence.FadeMaterials);
            fade.HideImmediately();

            fakeObject.transform.SetParent(null, true);
            Destroy(holder);

            var fake = fakeObject.GetComponent<TutorialBossController>();
            fake.Guard.IsIllusion = true;
            fake.Guard.IllusionHit += OnFakeHit;
            // 見失って捜索・巡回へ移ると、偽物が戦いから外れてしまうため、ずっと捕捉させておく
            fake.KeepsPlayerTracked = true;
            _fake = fake;
            return fake;
        }

        private void Reveal(TutorialBossController fake)
        {
            if (fake == null)
                return;

            fake.GetComponent<TBossSmokeFade>().FadeIn(_emergence.AppearFadeSeconds);
            // 複製した直後の Start で巡回から始まるので、現れたところで交戦に入らせる
            fake.ForceAlert();
            PanicStressorLog.Mark("偽物:出現");
            PanicStressorLog.RequestReviewMoment();
        }

        private void OnFakeHit(Vector3 hitPoint)
        {
            if (_fake == null)
                return;
            _hitFeedback.Play(_fake.GetComponent<TBossSmokeFade>(), hitPoint);
            PanicStressorLog.Mark("偽物:殴られた");
        }

        private void OnBossDied()
        {
            if (_fake == null)
                return;

            TutorialBossController fake = _fake;
            _fake = null;
            fake.Guard.IllusionHit -= OnFakeHit;
            _emergence.PlayVanishSmoke(fake.transform.position);
            fake.GetComponent<TBossSmokeFade>()
                .FadeOut(_emergence.VanishFadeSeconds, () => Destroy(fake.gameObject));
            PanicStressorLog.Mark("偽物:本物が倒れたので消えた");
        }

        private static void RemoveRuntimeEyeQuads(Transform root)
        {
            var quads = new List<GameObject>();
            foreach (Transform child in root)
            {
                foreach (string prefix in RuntimeEyeQuadPrefixes)
                {
                    if (child.name.StartsWith(prefix))
                        quads.Add(child.gameObject);
                }
            }
            foreach (GameObject quad in quads)
                DestroyImmediate(quad);
        }
    }
}
