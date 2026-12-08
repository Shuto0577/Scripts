using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 煙の中で体を少しずつ透けさせて消す・透けた状態から現す（焦り度検証用の演出で使う）。
    /// 体の描画を一瞬で切ると、消える瞬間が丸見えになって不具合に見えるため、煙が体を覆っている間にフェードさせる。
    ///
    /// 体のマテリアルは不透明なので、フェード中だけ「同じ見た目の透明版」（<see cref="FadeMaterialPair"/>）に差し替え、
    /// 色の透明度を MaterialPropertyBlock で下げる。透明版をアセットとして持つのは、ビルドで透明の描き方が省かれないようにするため。
    /// 消えている間は、当たり判定・光・影も切る（見えない体に殴られたり、影や光だけ残ったりしないように）。
    ///
    /// 幻影を殴った時は、同じ見た目の穴あき版（IllusionBodyHole シェーダー）に差し替え、当たった所の周りに
    /// 霧のようにふちが崩れた穴を開けて閉じる（<see cref="OpenHole"/>）。穴の中心は体に付いて動く。
    /// </summary>
    public sealed class TBossSmokeFade : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int HoleId = Shader.PropertyToID("_IllusionHole");

        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Material[]> _originalMaterials = new List<Material[]>();
        private readonly List<Material[]> _fadeMaterials = new List<Material[]>();
        private readonly List<Material[]> _holeMaterials = new List<Material[]>();
        private readonly List<ShadowCastingMode> _originalShadows = new List<ShadowCastingMode>();
        private readonly List<Light> _lights = new List<Light>();
        private readonly List<float> _lightIntensities = new List<float>();
        private readonly List<Collider> _disabledColliders = new List<Collider>();
        private MaterialPropertyBlock _propertyBlock;

        private float _visibility = 1f;
        private float _target = 1f;
        private float _speed;
        private Action _onFadedOut;

        // 殴られた時の穴（幻影）。穴の大きさの変化は呼ぶ側（Inspector の設定）から受け取る
        private bool _isHoleOpen;
        private Vector3 _holeLocalCenter;
        private AnimationCurve _holeRadiusCurve;
        private float _holeSeconds;
        private float _holeElapsed;

        /// <summary>完全に消えているか。</summary>
        public bool IsHidden => _visibility <= 0f && _target <= 0f;

        /// <summary>
        /// 体の描画と光を集め、透明版・穴あき版のマテリアルを対応づける。演出が始まる前に1回呼ぶ。
        /// 透明版が無いマテリアルはそのまま使う（その部分だけ消えきった時に一瞬で消える）。
        /// 穴あき版が無いマテリアルもそのまま使う（その部分には穴が開かない）。
        /// </summary>
        public void Initialize(IReadOnlyList<FadeMaterialPair> pairs)
        {
            _propertyBlock = new MaterialPropertyBlock();
            var fadeByOriginal = new Dictionary<Material, Material>();
            var holeByOriginal = new Dictionary<Material, Material>();
            foreach (FadeMaterialPair pair in pairs)
            {
                if (pair.Original == null)
                    continue;
                if (pair.Fade != null)
                    fadeByOriginal[pair.Original] = pair.Fade;
                if (pair.Hole != null)
                    holeByOriginal[pair.Original] = pair.Hole;
            }

            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                // 軌跡・粒など、体ではない描画はフェードの対象にしない
                if (renderer is not (SkinnedMeshRenderer or MeshRenderer))
                    continue;

                Material[] originals = renderer.sharedMaterials;
                _renderers.Add(renderer);
                _originalMaterials.Add(originals);
                _fadeMaterials.Add(MapMaterials(originals, fadeByOriginal));
                _holeMaterials.Add(MapMaterials(originals, holeByOriginal));
                _originalShadows.Add(renderer.shadowCastingMode);
            }

            foreach (Light light in GetComponentsInChildren<Light>(true))
            {
                _lights.Add(light);
                _lightIntensities.Add(light.intensity);
            }
        }

        /// <summary>見た目はそのままで、当たり判定だけを切る（煙が上がり始めた時など）。戻すのは <see cref="FadeIn"/>。</summary>
        public void DisableHits() => DisableColliders();

        /// <summary>今の見た目から seconds 秒かけて消す。消えきったら onFadedOut を呼ぶ。</summary>
        public void FadeOut(float seconds, Action onFadedOut = null)
        {
            DisableColliders();
            _onFadedOut = onFadedOut;
            BeginFade(0f, seconds);
        }

        /// <summary>今の見た目から seconds 秒かけて現す。当たり判定はすぐ戻す（現れながら斬りかかるため）。</summary>
        public void FadeIn(float seconds)
        {
            RestoreColliders();
            _onFadedOut = null;
            SetRenderersEnabled(true);
            BeginFade(1f, seconds);
        }

        /// <summary>
        /// 殴られた幻影の、当たった所の周りに穴を開けて閉じる（霧でできた偽物を殴ったと、離れたカメラからでも分かるように）。
        /// radiusCurve は経過の割合（0〜1）ごとの穴の半径（m）。seconds 秒で閉じきる。続けて殴られたら、新しい位置で開け直す。
        /// 消えている・消えかけ・現れかけの最中は何もしない（その動きを崩さないように）。当たり判定は変えない。
        /// </summary>
        public void OpenHole(Vector3 worldPoint, AnimationCurve radiusCurve, float seconds)
        {
            if (_target < 1f || _visibility < 1f)
                return;

            // 体は動き続けるので、中心は体の基準からの位置で覚え、描くたびに今の位置へ直す
            _holeLocalCenter = transform.InverseTransformPoint(worldPoint);
            _holeRadiusCurve = radiusCurve;
            _holeSeconds = Mathf.Max(0.01f, seconds);
            _holeElapsed = 0f;
            _isHoleOpen = true;
            UseMaterials(_holeMaterials, useOriginalShadows: true);
            ApplyHole();
        }

        /// <summary>フェードせずに、すぐ消えた状態にする（出てくる前の分身を隠しておく時など）。</summary>
        public void HideImmediately()
        {
            DisableColliders();
            _onFadedOut = null;
            _visibility = 0f;
            BeginFade(0f, 0f);
        }

        private void BeginFade(float target, float seconds)
        {
            // 消える・現れる時は、殴られた時の穴を打ち切る（透明版には穴を開けられないため）
            _isHoleOpen = false;
            _target = target;
            _speed = seconds > 0f ? 1f / seconds : float.PositiveInfinity;
            UseMaterials(_fadeMaterials, useOriginalShadows: false);
            ApplyVisibility();
            if (Mathf.Approximately(_visibility, _target))
            {
                _visibility = _target;
                FinishFade();
            }
        }

        private void Update()
        {
            if (_isHoleOpen)
            {
                UpdateHole();
                return;
            }

            if (_visibility == _target)
                return;

            _visibility = Mathf.MoveTowards(_visibility, _target, _speed * Time.deltaTime);
            ApplyVisibility();
            if (_visibility == _target)
                FinishFade();
        }

        private void UpdateHole()
        {
            _holeElapsed += Time.deltaTime;
            if (_holeElapsed < _holeSeconds)
            {
                ApplyHole();
                return;
            }

            _isHoleOpen = false;
            UseOriginalMaterials();
        }

        private void ApplyHole()
        {
            float radius = Mathf.Max(0f, _holeRadiusCurve.Evaluate(_holeElapsed / _holeSeconds));
            Vector3 center = transform.TransformPoint(_holeLocalCenter);
            var hole = new Vector4(center.x, center.y, center.z, radius);
            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null)
                    continue;

                Material[] materials = _holeMaterials[i];
                for (int m = 0; m < materials.Length; m++)
                {
                    if (materials[m] == null || !materials[m].HasProperty(HoleId))
                        continue;
                    _propertyBlock.Clear();
                    _propertyBlock.SetVector(HoleId, hole);
                    renderer.SetPropertyBlock(_propertyBlock, m);
                }
            }
        }

        private void FinishFade()
        {
            if (_target > 0f)
            {
                // 見えきったら普段の不透明なマテリアルへ戻す（透明のままだと、体の重なった所が透けて見えるため）
                UseOriginalMaterials();
                return;
            }

            SetRenderersEnabled(false);
            Action callback = _onFadedOut;
            _onFadedOut = null;
            callback?.Invoke();
        }

        private static Material[] MapMaterials(
            Material[] originals,
            Dictionary<Material, Material> replacementByOriginal
        )
        {
            var mapped = new Material[originals.Length];
            for (int i = 0; i < originals.Length; i++)
            {
                mapped[i] =
                    originals[i] != null
                    && replacementByOriginal.TryGetValue(originals[i], out Material replacement)
                        ? replacement
                        : originals[i];
            }
            return mapped;
        }

        // 透明の体は影の濃さが透明度に合わないため、フェード中は影を落とさない。穴あき版は不透明なので影はそのまま
        private void UseMaterials(List<Material[]> materialsPerRenderer, bool useOriginalShadows)
        {
            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null)
                    continue;

                // 前の見た目で渡した値（透明度・穴）を残さない
                _propertyBlock.Clear();
                for (int m = 0; m < materialsPerRenderer[i].Length; m++)
                    renderer.SetPropertyBlock(_propertyBlock, m);
                renderer.sharedMaterials = materialsPerRenderer[i];
                renderer.shadowCastingMode = useOriginalShadows
                    ? _originalShadows[i]
                    : ShadowCastingMode.Off;
            }
        }

        private void UseOriginalMaterials()
        {
            UseMaterials(_originalMaterials, useOriginalShadows: true);
            SetLightScale(1f);
        }

        private void ApplyVisibility()
        {
            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer renderer = _renderers[i];
                if (renderer == null)
                    continue;

                Material[] materials = _fadeMaterials[i];
                for (int m = 0; m < materials.Length; m++)
                {
                    if (materials[m] == null || !materials[m].HasProperty(BaseColorId))
                        continue;
                    Color color = materials[m].GetColor(BaseColorId);
                    color.a *= _visibility;
                    _propertyBlock.Clear();
                    _propertyBlock.SetColor(BaseColorId, color);
                    renderer.SetPropertyBlock(_propertyBlock, m);
                }
            }
            SetLightScale(_visibility);
        }

        private void SetLightScale(float scale)
        {
            for (int i = 0; i < _lights.Count; i++)
            {
                if (_lights[i] != null)
                    _lights[i].intensity = _lightIntensities[i] * scale;
            }
        }

        private void SetRenderersEnabled(bool isEnabled)
        {
            foreach (Renderer renderer in _renderers)
            {
                if (renderer != null)
                    renderer.enabled = isEnabled;
            }
        }

        // 元から切れていた当たり判定を戻した時に入れてしまわないよう、切ったものだけを覚えておく
        private void DisableColliders()
        {
            foreach (Collider collider in GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled)
                    continue;
                collider.enabled = false;
                _disabledColliders.Add(collider);
            }
        }

        private void RestoreColliders()
        {
            foreach (Collider collider in _disabledColliders)
            {
                if (collider != null)
                    collider.enabled = true;
            }
            _disabledColliders.Clear();
        }
    }
}
