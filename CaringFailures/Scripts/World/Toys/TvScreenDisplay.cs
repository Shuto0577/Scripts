using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CaringFailures
{
    /// <summary>
    /// テレビの画面に番組（TvProgramData）の絵を映すところ。
    /// 画面のマテリアル枠を専用のマテリアル（TvScreen シェーダー）に差し替え、番組の設定と電源の値だけを入れる。
    ///
    /// コマ送りはシェーダーが経過時間から行う。持ち主（TVBehaviour）は、持っている間は
    /// HeldItemMount に無効にされて Update が止まるため、スクリプト側でコマを進めると持っている間だけ止まってしまう。
    ///
    /// LoopingSound と同じく、持ち主のスクリプトが new して使う（プレハブへ別のコンポーネントを足さないため）。
    /// 差し替えは実行時に行うので、QuickDestruction でベイクし直してメッシュのマテリアルが元に戻っても影響を受けない。
    /// 電源が切れている間は画面を暗いガラスにする。
    /// </summary>
    public sealed class TvScreenDisplay : IDisposable
    {
        private static readonly int SheetTexId = Shader.PropertyToID("_SheetTex");
        private static readonly int ColumnsId = Shader.PropertyToID("_Columns");
        private static readonly int RowsId = Shader.PropertyToID("_Rows");
        private static readonly int FrameCountId = Shader.PropertyToID("_FrameCount");
        private static readonly int FramesPerSecondId = Shader.PropertyToID("_FramesPerSecond");
        private static readonly int StartTimeId = Shader.PropertyToID("_StartTime");
        private static readonly int ContentAspectId = Shader.PropertyToID("_ContentAspect");
        private static readonly int PowerId = Shader.PropertyToID("_Power");

        private readonly Material _material;

        /// <param name="screenRenderer">画面の四角形を持つ Renderer（壊れる前の見た目）</param>
        /// <param name="materialIndex">その Renderer の中で、画面のマテリアルが何番目か</param>
        /// <param name="template">差し替える画面用マテリアル。実行時に複製して使う</param>
        /// <param name="owner">エラー表示用</param>
        public TvScreenDisplay(Renderer screenRenderer, int materialIndex, Material template, Object owner)
        {
            if (screenRenderer == null || template == null)
            {
                Debug.LogError($"[{owner.name}] テレビの画面（Renderer か画面用マテリアル）が未設定のため、映像を映さない。", owner);
                return;
            }

            Material[] materials = screenRenderer.sharedMaterials;
            if (materialIndex < 0 || materialIndex >= materials.Length)
            {
                Debug.LogError($"[{owner.name}] 画面のマテリアル番号 {materialIndex} が、{screenRenderer.name} のマテリアル数 {materials.Length} の範囲外。", owner);
                return;
            }

            _material = new Material(template);
            materials[materialIndex] = _material;
            screenRenderer.sharedMaterials = materials;
            Hide();
        }

        /// <summary>番組を最初のコマから映し始める。</summary>
        public void Show(TvProgramData program)
        {
            if (_material == null) return;

            _material.SetTexture(SheetTexId, program.Sheet);
            _material.SetFloat(ColumnsId, program.Columns);
            _material.SetFloat(RowsId, program.Rows);
            _material.SetFloat(FrameCountId, program.FrameCount);
            _material.SetFloat(FramesPerSecondId, program.FramesPerSecond);
            _material.SetFloat(ContentAspectId, program.FrameAspect);

            // シェーダーの _Time.y は「シーンを読み込んでからの時間」なので、同じ時計で始まりの時刻を渡す
            _material.SetFloat(StartTimeId, Time.timeSinceLevelLoad);
            _material.SetFloat(PowerId, 1f);
        }

        /// <summary>画面を消す（暗いガラスに戻す）。</summary>
        public void Hide()
        {
            if (_material == null) return;

            _material.SetFloat(PowerId, 0f);
        }

        public void Dispose()
        {
            if (_material != null) Object.Destroy(_material);
        }
    }
}
