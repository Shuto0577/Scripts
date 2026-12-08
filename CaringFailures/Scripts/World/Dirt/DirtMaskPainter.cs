using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 汚れマスク（RenderTexture）の生成と書き込みを担う。
    ///
    /// 描画まわりの知識はこのクラスの中だけに閉じ込める。
    /// 他のクラスが RenderTexture や Graphics.Blit を直接触ると、
    /// 色空間・ブレンド・解放漏れの扱いが分散して破綻するため。
    /// </summary>
    public sealed class DirtMaskPainter
    {
        private const int StampPass = 0;
        private const int ErasePass = 1;
        private const int AddSplatPass = 2;

        /// <summary>ブラシの縁のぼかし具合。0に近いほど中心から縁までなだらかに薄くなる</summary>
        public const float SoftBrushHardness = 0.35f;

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int BrushCenterId = Shader.PropertyToID("_BrushCenter");
        private static readonly int BrushRadiusId = Shader.PropertyToID("_BrushRadius");
        private static readonly int BrushStrengthId = Shader.PropertyToID("_BrushStrength");
        private static readonly int BrushHardnessId = Shader.PropertyToID("_BrushHardness");
        private static readonly int SplatRectId = Shader.PropertyToID("_SplatRect");
        private static readonly int SplatRotationId = Shader.PropertyToID("_SplatRotation");
        private static readonly int SplatStrengthId = Shader.PropertyToID("_SplatStrength");

        private readonly Material _material;

        public DirtMaskPainter(Shader paintShader)
        {
            _material = new Material(paintShader) { hideFlags = HideFlags.HideAndDontSave };
        }

        /// <summary>
        /// 汚れマスクを1枚作る。
        /// アルベドとして読まれるため sRGB で確保する（リニアで作ると汚れの色がくすむ）。
        /// </summary>
        public RenderTexture CreateMask(int resolution)
        {
            var mask = new RenderTexture(resolution, resolution, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = $"DirtMask_{resolution}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            mask.Create();
            return mask;
        }

        /// <summary>形状画像でマスクを塗りつぶす（汚れの発生）。</summary>
        public void Stamp(RenderTexture mask, Texture splat, Color tint)
        {
            _material.SetColor(TintId, tint);
            Graphics.Blit(splat, mask, _material, StampPass);
        }

        /// <summary>
        /// マスク全体を空にする。
        /// 確保直後の RenderTexture の中身は不定なので、使い始める前に必ず通すこと。
        /// </summary>
        public void Clear(RenderTexture mask)
        {
            Stamp(mask, Texture2D.blackTexture, Color.clear);
        }

        /// <summary>
        /// マスクの一部分へ形状画像を足す（世話対象の体に汚れを生やす）。
        /// フェードインは strength を毎フレーム少しずつ足し込むことで表現する。
        /// </summary>
        /// <param name="centerUv">マスクUV上の中心</param>
        /// <param name="radiusUv">マスクUV上の半径</param>
        /// <param name="rotationDegrees">形状画像の回転。同じ画像でも向きを散らすために使う</param>
        /// <param name="strength">今回足し込む濃さ</param>
        public void AddSplat(RenderTexture mask, Texture splat, Vector2 centerUv, Vector2 radiusUv,
            float rotationDegrees, float strength)
        {
            float radians = rotationDegrees * Mathf.Deg2Rad;

            _material.SetVector(SplatRectId, new Vector4(centerUv.x, centerUv.y, radiusUv.x, radiusUv.y));
            _material.SetVector(SplatRotationId, new Vector4(Mathf.Cos(radians), Mathf.Sin(radians), 0f, 0f));
            _material.SetFloat(SplatStrengthId, strength);

            Graphics.Blit(splat, mask, _material, AddSplatPass);
        }

        /// <summary>
        /// ブラシの被覆率をマスクのアルファから引く（掃除）。
        /// </summary>
        /// <param name="centerUv">マスクUV上のブラシ中心。範囲外でも半径が届いていれば効く</param>
        /// <param name="radiusUv">マスクUV上のブラシ半径。デカールの縦横比で変わるため縦横別</param>
        /// <param name="strength">1回の呼び出しで中心から引くアルファ量</param>
        /// <param name="hardness">縁のぼかし具合。1に近いほど縁が立つ。消し残しを一掃したいときに上げる</param>
        public void Erase(RenderTexture mask, Vector2 centerUv, Vector2 radiusUv, float strength,
            float hardness = SoftBrushHardness)
        {
            _material.SetVector(BrushCenterId, centerUv);
            _material.SetVector(BrushRadiusId, radiusUv);
            _material.SetFloat(BrushStrengthId, strength);
            _material.SetFloat(BrushHardnessId, hardness);

            // 消去パスは _MainTex を読まない（ブレンドで引くだけ）ため、転送元は何でもよい
            Graphics.Blit(Texture2D.whiteTexture, mask, _material, ErasePass);
        }

        public void Dispose()
        {
            if (_material != null) Object.Destroy(_material);
        }
    }
}
