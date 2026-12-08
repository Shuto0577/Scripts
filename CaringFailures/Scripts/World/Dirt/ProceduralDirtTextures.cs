using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 汚れの形状画像が未用意の間に使う仮テクスチャを手続き生成する。
    ///
    /// 本番用のスプラット画像が揃ったら DirtProfile へ割り当てること。
    /// その時点でこのクラスは呼ばれなくなる（汚れの見た目を最終的にここで作る意図はない）。
    /// </summary>
    public static class ProceduralDirtTextures
    {
        private const int FallbackCount = 4;
        private const int FallbackResolution = 128;

        /// <summary>縁の揺らぎを作るノイズの細かさ。小さいほど大きくうねる</summary>
        private const float EdgeNoiseScale = 3.5f;

        /// <summary>内部の濃淡を作るノイズの細かさ</summary>
        private const float DensityNoiseScale = 9f;

        /// <summary>仮の汚れ模様の細かさ。整数にしないとタイルの継ぎ目が出る</summary>
        private const int GrimeNoiseScale = 5;

        private static Texture2D[] _fallbacks;
        private static Texture2D _fallbackGrime;

        /// <summary>
        /// 仮のスプラット画像を取り出す。初回のみ生成し、以降は使い回す。
        /// </summary>
        public static Texture2D GetFallback(int index)
        {
            if (_fallbacks == null)
            {
                _fallbacks = new Texture2D[FallbackCount];
                for (int i = 0; i < FallbackCount; i++)
                {
                    _fallbacks[i] = CreateSplat(FallbackResolution, i * 977 + 13);
                }
                Debug.LogWarning("[ProceduralDirtTextures] DirtProfile にスプラット画像が設定されていないため、" +
                                 "仮テクスチャで代用している。本番の画像を割り当てること。");
            }

            return _fallbacks[Mathf.Abs(index) % FallbackCount];
        }

        /// <summary>
        /// 仮の汚れ模様（URP Lit の Detail Albedo 用）を取り出す。初回のみ生成する。
        /// Detail Albedo は 0.5 が「変化なし」なので、それより暗い値で汚れを表現する。
        /// </summary>
        public static Texture2D GetFallbackGrime()
        {
            if (_fallbackGrime != null) return _fallbackGrime;

            _fallbackGrime = CreateTileableGrime(FallbackResolution);
            Debug.LogWarning("[ProceduralDirtTextures] BodyDirtProfile に汚れ模様が設定されていないため、" +
                             "仮テクスチャで代用している。本番の画像を割り当てること。");
            return _fallbackGrime;
        }

        /// <summary>
        /// 継ぎ目なく繰り返せる汚れ模様を生成する。
        /// Mathf.PerlinNoise はそのままでは繰り返せないため、
        /// 1周期ずらした4点を線形補間して端を一致させている。
        /// </summary>
        private static Texture2D CreateTileableGrime(int resolution)
        {
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true)
            {
                name = "ProceduralGrime",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[resolution * resolution];

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float u = (x + 0.5f) / resolution;
                    float v = (y + 0.5f) / resolution;

                    float noise = TileablePerlin(u, v, GrimeNoiseScale);
                    // 0.5 が無変化なので、そこから下側だけを使って「汚れて暗くなる」方向に寄せる
                    float shade = Mathf.Lerp(0.5f, 0.14f, noise);

                    pixels[y * resolution + x] = new Color(shade, shade * 0.92f, shade * 0.8f, 1f);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static float TileablePerlin(float u, float v, int scale)
        {
            float a = Mathf.PerlinNoise(u * scale, v * scale);
            float b = Mathf.PerlinNoise((u - 1f) * scale, v * scale);
            float c = Mathf.PerlinNoise(u * scale, (v - 1f) * scale);
            float d = Mathf.PerlinNoise((u - 1f) * scale, (v - 1f) * scale);

            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        /// <summary>
        /// 有機的な輪郭を持つ汚れの塊を生成する。RGB が色、A が形状。
        /// </summary>
        public static Texture2D CreateSplat(int resolution, int seed)
        {
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                name = $"ProceduralDirtSplat_{seed}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var random = new System.Random(seed);
            float edgeOffsetX = (float)random.NextDouble() * 128f;
            float edgeOffsetY = (float)random.NextDouble() * 128f;
            float densityOffsetX = (float)random.NextDouble() * 128f;
            float densityOffsetY = (float)random.NextDouble() * 128f;

            var pixels = new Color32[resolution * resolution];

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float u = (x + 0.5f) / resolution;
                    float v = (y + 0.5f) / resolution;

                    float centeredX = (u - 0.5f) * 2f;
                    float centeredY = (v - 0.5f) * 2f;
                    float distance = Mathf.Sqrt(centeredX * centeredX + centeredY * centeredY);

                    float edgeNoise = Mathf.PerlinNoise(u * EdgeNoiseScale + edgeOffsetX,
                                                        v * EdgeNoiseScale + edgeOffsetY);
                    // 円の半径をノイズで揺らし、真円に見えない輪郭にする
                    float edge = 0.62f + (edgeNoise - 0.5f) * 0.45f;

                    float alpha = Mathf.Clamp01((edge - distance) / 0.2f);
                    alpha = alpha * alpha * (3f - 2f * alpha); // なめらかな縁

                    float densityNoise = Mathf.PerlinNoise(u * DensityNoiseScale + densityOffsetX,
                                                           v * DensityNoiseScale + densityOffsetY);
                    alpha *= 0.7f + densityNoise * 0.3f;

                    float shade = 0.8f + densityNoise * 0.4f;
                    var color = new Color(0.32f * shade, 0.25f * shade, 0.17f * shade, alpha);
                    pixels[y * resolution + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
