using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CaringFailures
{
    /// <summary>
    /// 世話開始前、世話対象をシルエットだけで見せる表示制御。
    ///
    /// 部屋を暗くするだけでは「シルエットだけ」にはならない。
    /// 環境光やわずかな光源で体の質感や顔が浮かび、ただの暗い化け物が見えてしまう。
    /// そこで URP の Render Objects で、世話対象のレイヤーだけを単色マテリアルで
    /// 上書きして描く。部屋の明るさに関係なく、形だけが出るようになる。
    ///
    /// 背後の逆光は形を読ませるための補助で、無くても成立する。
    /// 逆光だけで済ませようとすると、プレイヤーの立ち位置によって輪郭が消える。
    ///
    /// Renderer Feature の有効・無効はアセットへ保存されるため、再生を止めるときに必ず戻す。
    /// 戻し忘れると、編集中のシーンビューまでシルエットのままになる。
    /// </summary>
    public class StagePrepSilhouette : MonoBehaviour
    {
        [Tooltip("PC_Renderer に追加したシルエット用の Render Objects。" +
                 "PC_Renderer アセットを展開して出てくる子アセットを割り当てる")]
        [SerializeField] private ScriptableRendererFeature _silhouetteFeature;

        [Tooltip("準備中だけ点ける逆光。世話対象の背後を弱く照らして輪郭を浮かせる")]
        [SerializeField] private Light[] _backLights = new Light[0];

        [Tooltip("世話開始を知らせる StageSession。未設定ならシーンから探す")]
        [SerializeField] private StageSession _stageSession;

        [Tooltip("Render Objects の対象にしているレイヤー名。世話対象の見た目のメッシュをこのレイヤーへ揃える")]
        [SerializeField] private string _silhouetteLayerName = SilhouetteLayer.DefaultLayerName;

        private void Start()
        {
            if (_stageSession == null) _stageSession = FindAnyObjectByType<StageSession>();

            foreach (var target in FindObjectsByType<BaseCaringTargetBehaviour>(FindObjectsInactive.Exclude))
                SilhouetteLayer.MoveRenderersToLayer(target.gameObject, _silhouetteLayerName);

            if (_silhouetteFeature == null)
            {
                Debug.LogError("[シルエット] Render Objects が未設定のため、準備中も世話対象がそのまま見える。" +
                               "PC_Renderer に追加したシルエット用の Render Objects を割り当てること。", this);
            }

            if (_stageSession == null)
            {
                Debug.LogError("[シルエット] StageSession が見つからないため、世話開始でシルエットを解除できない。", this);
            }
            else
            {
                _stageSession.OnCaringStarted += HandleCaringStarted;
            }

            SetSilhouetteMode(true);
        }

        private void OnDestroy()
        {
            if (_stageSession != null) _stageSession.OnCaringStarted -= HandleCaringStarted;

            // Renderer Feature の状態はアセットに残るため、再生終了時に必ず戻す
            SetSilhouetteMode(false);
        }

        private void HandleCaringStarted() => SetSilhouetteMode(false);

        /// <summary>シルエット表示の入り切り。デバッグ用に外から呼んでもよい。</summary>
        public void SetSilhouetteMode(bool isEnabled)
        {
            if (_silhouetteFeature != null) _silhouetteFeature.SetActive(isEnabled);

            foreach (var light in _backLights)
            {
                if (light != null) light.enabled = isEnabled;
            }
        }
    }
}
