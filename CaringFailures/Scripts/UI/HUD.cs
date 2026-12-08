using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

namespace CaringFailures
{
    public class HUD : MonoBehaviour
    {
        [Header("Player References")]
        [Tooltip("プレイヤーのステータス管理コンポーネント")]
        [SerializeField] private PlayerStats _playerStats;

        [Header("Target References")]
        [Tooltip("シーン内の世話対象（プレハブではなくインスタンス）")]
        [SerializeField] private CaringTargetParameters _targetParameters;

        [Header("UI Elements")]
        [SerializeField] private Slider _healthSlider;
        [SerializeField] private TMP_Text _healthText;

        [SerializeField] private Slider _staminaSlider;
        [SerializeField] private TMP_Text _staminaText;

        [Header("被弾したときの体力の文字")]
        [Tooltip("食らった瞬間の文字の色。この色から元の色へ戻っていく")]
        [SerializeField] private Color _damageTextColor = new Color(1f, 0.1f, 0.1f, 1f);

        [Tooltip("赤から元の色へ戻りきるまでの時間（秒）")]
        [SerializeField, Min(0.01f)] private float _damageColorDuration = 0.6f;

        [Tooltip("数字が揺れる時間（秒）。揺れ幅はこの間に 0 まで小さくなっていく")]
        [SerializeField, Min(0.01f)] private float _damageShakeDuration = 0.4f;

        [Tooltip("数字1文字ごとの揺れの幅（画面上のピクセル。1920x1080 基準）")]
        [SerializeField, Min(0f)] private float _damageShakeStrength = 12f;

        [Tooltip("1秒あたりに数字の位置を変える回数。多いほど激しく震える")]
        [SerializeField, Min(1f)] private float _damageShakeFrequency = 30f;

        private Color _healthTextBaseColor;
        private Tween _healthColorTween;
        private Tween _healthShakeTween;

        /// <summary>揺れの進み具合（0＝揺れ始め、1＝揺れ終わり）。揺れていない間は 1</summary>
        private float _healthShakeProgress = 1f;

        /// <summary>今の位置を何回目に決めたか。回数が変わったときだけ数字の位置を選び直す</summary>
        private int _healthShakeStep = -1;

        private readonly List<Vector2> _digitOffsets = new List<Vector2>();

        private void Start()
        {
            if (_healthText != null)
            {
                _healthTextBaseColor = _healthText.color;
                // 文字の形を作るたびに数字だけをずらす（色の Tween で作り直されても揺れが消えないように）
                _healthText.OnPreRenderText += OffsetHealthDigits;
            }

            if (_playerStats != null)
            {
                _playerStats.OnHealthChanged += UpdateHealthUI;
                _playerStats.OnStaminaChanged += UpdateStaminaUI;
                _playerStats.OnDamageTaken += PlayHealthDamageReaction;

                // 初期値設定
                UpdateHealthUI(_playerStats.CurrentHealth, _playerStats.MaxHealth);
                UpdateStaminaUI(_playerStats.CurrentStamina, _playerStats.MaxStamina);
            }
        }

        private void OnDestroy()
        {
            if (_playerStats != null)
            {
                _playerStats.OnHealthChanged -= UpdateHealthUI;
                _playerStats.OnStaminaChanged -= UpdateStaminaUI;
                _playerStats.OnDamageTaken -= PlayHealthDamageReaction;
            }
            if (_healthText != null) _healthText.OnPreRenderText -= OffsetHealthDigits;
        }

        /// <summary>
        /// 食らった瞬間、体力の表示全体を赤くし、数字だけを1文字ずつバラバラに震わせる。
        /// 色は元の色へ、震えは 0 へ、それぞれ時間をかけて戻す。連続で食らったときは最初からやり直す。
        /// </summary>
        private void PlayHealthDamageReaction(Vector3? incomingDirection)
        {
            if (_healthText == null) return;

            _healthColorTween?.Kill();
            _healthShakeTween?.Kill();

            _healthText.color = _damageTextColor;
            _healthColorTween = DOTween
                .To(() => _healthText.color, c => _healthText.color = c, _healthTextBaseColor, _damageColorDuration)
                .SetEase(Ease.InQuad)
                .SetLink(_healthText.gameObject);

            _healthShakeStep = -1;
            _healthShakeProgress = 0f;
            _healthShakeTween = DOTween
                .To(() => _healthShakeProgress, p => _healthShakeProgress = p, 1f, _damageShakeDuration)
                .SetEase(Ease.Linear)
                .SetLink(_healthText.gameObject)
                // 進むたびに文字の形を作り直させ、OffsetHealthDigits でずらす。終わったら作り直して元の位置へ戻す
                .OnUpdate(() => _healthText.havePropertiesChanged = true)
                .OnKill(() =>
                {
                    _healthShakeProgress = 1f;
                    if (_healthText != null) _healthText.havePropertiesChanged = true;
                });
        }

        /// <summary>体力の文字の形ができた直後（画面へ送る前）に呼ばれ、揺れている間は数字の頂点だけをずらす。</summary>
        private void OffsetHealthDigits(TMP_TextInfo textInfo)
        {
            if (_healthShakeProgress >= 1f) return;

            int step = Mathf.FloorToInt(_healthShakeProgress * _damageShakeDuration * _damageShakeFrequency);
            if (step != _healthShakeStep || _digitOffsets.Count != textInfo.characterCount)
            {
                _healthShakeStep = step;
                _digitOffsets.Clear();
                for (int i = 0; i < textInfo.characterCount; i++)
                    _digitOffsets.Add(Random.insideUnitCircle);
            }

            // 揺れ幅は終わりに向けて小さくする
            float strength = _damageShakeStrength * (1f - _healthShakeProgress);
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                TMP_CharacterInfo character = textInfo.characterInfo[i];
                if (!character.isVisible || !char.IsDigit(character.character)) continue;

                Vector3 offset = _digitOffsets[i] * strength;
                Vector3[] vertices = textInfo.meshInfo[character.materialReferenceIndex].vertices;
                for (int v = 0; v < 4; v++) vertices[character.vertexIndex + v] += offset;
            }
        }

        /// <summary>
        /// 体力UIの更新を行います。
        /// </summary>
        private void UpdateHealthUI(float current, float max)
        {
            if (_healthSlider != null)
            {
                _healthSlider.maxValue = max;
                _healthSlider.value = current;
            }
            if (_healthText != null)
            {
                _healthText.text = $"HP: {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }

        /// <summary>
        /// スタミナUIの更新を行います。
        /// </summary>
        private void UpdateStaminaUI(float current, float max)
        {
            if (_staminaSlider != null)
            {
                _staminaSlider.maxValue = max;
                _staminaSlider.value = current;
            }
            if (_staminaText != null)
            {
                _staminaText.text = $"SP: {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }
    }
}

