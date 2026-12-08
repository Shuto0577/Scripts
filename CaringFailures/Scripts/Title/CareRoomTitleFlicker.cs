using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace CaringFailures
{
    /// <summary>
    /// タイトル画面で、暗いままの世話部屋の照明をときどき点滅させる。
    /// 点滅している間だけ、一定の確率で化け物のシルエットが浮かぶ（化け物が複数いればランダムに1体）。
    ///
    /// 照明は Light.enabled だけで入り切りする。明るさ（intensity）は FlickeringLight などの担当なので触らない。
    /// シルエットは世話開始前と同じく、URP の Render Objects で化け物のレイヤーを単色で描いて作る。
    /// Renderer Feature の有効・無効はアセットに保存されるため、タイトルを離れるときに必ず戻す。
    /// </summary>
    public class CareRoomTitleFlicker : MonoBehaviour
    {
        [Header("対象")]
        [Tooltip("世話部屋の照明をまとめている親（例: medbay/lights）。この下にある Light をすべて点滅させる。" +
                 "普段は消しておき、点滅の間だけ点く")]
        [SerializeField] private GameObject _careRoomLightRoot;
        [Tooltip("シルエット用の化け物を置く親。直下の子1つが化け物1体分になり、点滅のたびに確率で1体が浮かぶ。" +
                 "子は世話部屋の中の、タイトルのカメラから見える位置に置く")]
        [SerializeField] private GameObject _silhouetteRoot;
        [Tooltip("PC_Renderer に追加したシルエット用の Render Objects（Failure Silhouette）")]
        [SerializeField] private ScriptableRendererFeature _silhouetteFeature;
        [Tooltip("Render Objects の対象にしているレイヤー名。シルエット用オブジェクトの見た目をこのレイヤーへ揃える")]
        [SerializeField] private string _silhouetteLayerName = SilhouetteLayer.DefaultLayerName;

        [Header("点滅が起きる間隔（秒）")]
        [SerializeField] private float _intervalMin = 4f;
        [SerializeField] private float _intervalMax = 12f;

        [Header("1回の点滅が続く長さ（秒）")]
        [SerializeField] private float _burstDurationMin = 0.6f;
        [SerializeField] private float _burstDurationMax = 1.8f;

        [Header("明滅の細かさ（秒）")]
        [SerializeField] private float _blinkIntervalMin = 0.03f;
        [SerializeField] private float _blinkIntervalMax = 0.15f;

        [Header("シルエット")]
        [Tooltip("1回の点滅でシルエットが浮かぶ確率")]
        [SerializeField, Range(0f, 1f)] private float _silhouetteChance = 0.35f;

        private Light[] _careRoomLights = new Light[0];
        private GameObject[] _silhouettes = new GameObject[0];
        private CancellationTokenSource _cts;

        private void Awake()
        {
            if (_silhouetteFeature == null)
                Debug.LogError("[CareRoomTitleFlicker] シルエット用の Render Objects が未設定のため、化け物がそのまま見えてしまう。", this);

            // 照明は数が多く名前も同じなので、1つずつ登録させず親からまとめて取る
            if (_careRoomLightRoot == null)
                Debug.LogError("[CareRoomTitleFlicker] 世話部屋の照明の親（Care Room Light Root）が未設定のため、点滅が起きない。", this);
            else
                _careRoomLights = _careRoomLightRoot.GetComponentsInChildren<Light>(true);

            CollectSilhouettes();
            SetLights(false);
        }

        /// <summary>
        /// 親の直下の子を化け物1体分として集め、シルエットで描かれるレイヤーへ揃えてから隠す。
        /// 化け物が増えたら子を足すだけで、抽選の対象に入る。
        /// </summary>
        private void CollectSilhouettes()
        {
            if (_silhouetteRoot == null)
            {
                Debug.LogError("[CareRoomTitleFlicker] シルエット用の親（Silhouette Root）が未設定のため、化け物が浮かばない。", this);
                return;
            }

            _silhouettes = new GameObject[_silhouetteRoot.transform.childCount];
            for (int i = 0; i < _silhouettes.Length; i++)
            {
                var silhouette = _silhouetteRoot.transform.GetChild(i).gameObject;
                SilhouetteLayer.MoveRenderersToLayer(silhouette, _silhouetteLayerName);
                silhouette.SetActive(false);
                _silhouettes[i] = silhouette;
            }
        }

        private void OnEnable() => SetSilhouetteFeature(true);

        private void OnDisable()
        {
            Stop();
            SetSilhouetteFeature(false);
        }

        /// <summary>点滅を始める。起動時の演出が終わってから呼ぶ。</summary>
        public void Begin()
        {
            Stop();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
            RunAsync(_cts.Token).Forget();
        }

        private void Stop()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        private async UniTaskVoid RunAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                float wait = Random.Range(_intervalMin, _intervalMax);
                await UniTask.Delay(TimeSpan.FromSeconds(wait), cancellationToken: token);
                await FlickerBurstAsync(token);
            }
        }

        private async UniTask FlickerBurstAsync(CancellationToken token)
        {
            GameObject silhouette = PickSilhouette();
            if (silhouette != null) silhouette.SetActive(true);

            try
            {
                float endTime = Time.time + Random.Range(_burstDurationMin, _burstDurationMax);
                bool isOn = true;

                while (Time.time < endTime)
                {
                    SetLights(isOn);
                    isOn = !isOn;

                    float blink = Random.Range(_blinkIntervalMin, _blinkIntervalMax);
                    await UniTask.Delay(TimeSpan.FromSeconds(blink), cancellationToken: token);
                }
            }
            finally
            {
                // 途中で止められても、部屋は暗いまま・シルエットは消えた状態へ必ず戻す
                SetLights(false);
                if (silhouette != null) silhouette.SetActive(false);
            }
        }

        /// <summary>確率に当たれば、シルエットを1体ランダムに選ぶ。外れたら null。</summary>
        private GameObject PickSilhouette()
        {
            if (_silhouettes.Length == 0 || Random.value >= _silhouetteChance) return null;
            return _silhouettes[Random.Range(0, _silhouettes.Length)];
        }

        private void SetLights(bool isOn)
        {
            foreach (var light in _careRoomLights)
            {
                if (light != null) light.enabled = isOn;
            }
        }

        private void SetSilhouetteFeature(bool isActive)
        {
            if (_silhouetteFeature != null) _silhouetteFeature.SetActive(isActive);
        }
    }
}
