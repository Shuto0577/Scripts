using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// シルエット表示（Render Objects）は、描画するメッシュのレイヤーで対象を絞る。
    /// 化け物の本体（ルート）だけを化け物のレイヤーにしても、モデルから来た子のメッシュは Default のままなので、
    /// シルエットが1枚も描かれない。見た目のメッシュを化け物のレイヤーへ揃える。
    ///
    /// 当たり判定を持つオブジェクトはレイヤーを変えない。物理の衝突設定や判定の Raycast が変わってしまうため。
    /// </summary>
    public static class SilhouetteLayer
    {
        public const string DefaultLayerName = "Failures";

        /// <summary>root 以下の、当たり判定を持たない描画用オブジェクトを指定のレイヤーへ移す。</summary>
        public static void MoveRenderersToLayer(GameObject root, string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                Debug.LogError($"[シルエット] レイヤー「{layerName}」が存在しないため、シルエットを描けない。" +
                               "Tags and Layers に追加するか、レイヤー名の設定を直すこと。", root);
                return;
            }

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponent<Collider>() != null) continue;
                renderer.gameObject.layer = layer;
            }
        }
    }
}
