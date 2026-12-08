using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 配下の SkinnedMeshRenderer に、描画範囲（bounds）を毎フレーム計算し直させる。
    ///
    /// SkinnedMeshRenderer の描画範囲はバインドポーズから焼かれた固定の箱で、
    /// Animation Rigging（手のIK・首伸ばし・掴み）でボーンをどれだけ大きく動かしても広がらない。
    /// そのため「変形後のメッシュは画面に入っているのに、描画範囲は画面の外」という食い違いが起き、
    /// カメラの角度によっては範囲外と判定されて手や伸びた頭が丸ごと消える。
    /// このモデルは部位ごとに Renderer が分かれていて一つ一つの箱が小さいため、なおさら起こりやすい。
    ///
    /// updateWhenOffscreen を有効にすると、実際のスキニング結果から毎フレーム描画範囲を求め直すため、
    /// ボーンがどこまで動いても消えなくなる。
    ///
    /// 代償として、画面外でも毎フレーム描画範囲の計算が走る。
    /// Rig でボーンが大きく動き、かつ常に画面に映るもの（プレイヤー・世話対象）にだけ付けること。
    /// </summary>
    public class SkinnedMeshBoundsUpdater : MonoBehaviour
    {
        [Tooltip("対象の SkinnedMeshRenderer。未設定の場合、起動時に自分と子からすべて集める")]
        [SerializeField] private SkinnedMeshRenderer[] _renderers;

        private void Awake()
        {
            if (_renderers == null || _renderers.Length == 0)
                _renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);

            if (_renderers.Length == 0)
            {
                Debug.LogError($"[{name}] SkinnedMeshRenderer が1つも見つからないため、描画範囲を更新できない。" +
                               "メッシュを持つオブジェクトか、その親に付けること。", this);
                return;
            }

            foreach (SkinnedMeshRenderer meshRenderer in _renderers)
            {
                if (meshRenderer != null) meshRenderer.updateWhenOffscreen = true;
            }
        }
    }
}
