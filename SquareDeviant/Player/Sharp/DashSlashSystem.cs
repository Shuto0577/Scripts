using UnityEngine;
using UnityEngine.UI;

public class DashSlashSystem : MonoBehaviour
{
    [Header("ダッシュ設定")]
    public float dashSpeed = 20f;
    public float dashDuration = 0.2f;
    // ダッシュ連打による無敵抜けや移動の乱用を防ぐため、硬直時間を長めに設定
    public float freezeDuration = 0.5f;
    public float beforeFreezeDuration = 0.25f;

    [Header("クールダウン / スタック")]
    public int maxCharges = 2;
    // ゲームテンポと生存率のバランスを考慮し、3.0秒を基準値とする
    public float chargeTime = 3.0f;

    public int CurrentCharges { get; private set; }

    public bool IsReady => CurrentCharges > 0;

    private float currentChargeTimer;
    [Header("UI連携: チャージ1")]
    public Image charge1Gauge;
    public GameObject charge1Icon;
    public SkillGlowEffect charge1GlowEffect;
    private bool _isCharge1Ready;

    [Header("UI連携: チャージ2")]
    public Image charge2Gauge;
    public GameObject charge2Icon;
    public SkillGlowEffect charge2GlowEffect;
    private bool _isCharge2Ready;

    [Header("サウンド")]
    public AudioClip charge1CompleteSE;
    public AudioClip charge2CompleteSE;

    void Start()
    {
        CurrentCharges = maxCharges;
        currentChargeTimer = 0f;

        _isCharge1Ready = true;
        _isCharge2Ready = true;

        if (charge1Gauge != null) charge1Gauge.fillAmount = 1f;
        if (charge2Gauge != null) charge2Gauge.fillAmount = 1f;

        if (charge1GlowEffect != null) charge1GlowEffect.SetReadyStatus(true);
        if (charge2GlowEffect != null) charge2GlowEffect.SetReadyStatus(true);

        if (charge1Icon != null) charge1Icon.SetActive(false);
        if (charge2Icon != null) charge2Icon.SetActive(true);
    }

    void Update()
    {
        UpdateChargeUI();

        if (CurrentCharges < maxCharges)
        {
            currentChargeTimer += Time.deltaTime;

            if (currentChargeTimer >= chargeTime)
            {
                CurrentCharges++;
                currentChargeTimer = 0f;

                if (CurrentCharges == 1)
                {
                    OnCharge1Completed();
                }
                else if (CurrentCharges == 2)
                {
                    OnCharge2Completed();
                }
            }
        }
    }

    private void UpdateChargeUI()
    {
        float timerRatio = currentChargeTimer / chargeTime;

        if (CurrentCharges == 0)
        {
            if (charge1Gauge != null) charge1Gauge.fillAmount = timerRatio;
            if (charge2Gauge != null) charge2Gauge.fillAmount = 0f;

            if (charge1Icon != null) charge1Icon.SetActive(true);
            if (charge2Icon != null) charge2Icon.SetActive(false);

            if (_isCharge1Ready)
            {
                _isCharge1Ready = false;
                if (charge1GlowEffect != null) charge1GlowEffect.SetReadyStatus(false);
            }
            if (_isCharge2Ready)
            {
                _isCharge2Ready = false;
                if (charge2GlowEffect != null) charge2GlowEffect.SetReadyStatus(false);
            }
        }
        else if (CurrentCharges == 1)
        {
            if (charge1Gauge != null) charge1Gauge.fillAmount = 1f;
            if (charge2Gauge != null) charge2Gauge.fillAmount = timerRatio;

            if (charge1Icon != null) charge1Icon.SetActive(true);
            if (charge2Icon != null) charge2Icon.SetActive(false);

            if (!_isCharge1Ready)
            {
                _isCharge1Ready = true;
            }
            if (_isCharge2Ready)
            {
                _isCharge2Ready = false;
                if (charge2GlowEffect != null) charge2GlowEffect.SetReadyStatus(false);
            }
        }
        else if (CurrentCharges == maxCharges)
        {
            if (charge1Gauge != null) charge1Gauge.fillAmount = 1f;
            if (charge2Gauge != null) charge2Gauge.fillAmount = 1f;

            if (charge1Icon != null) charge1Icon.SetActive(false);
            if (charge2Icon != null) charge2Icon.SetActive(true);

            if (!_isCharge1Ready)
            {
                _isCharge1Ready = true;
            }
            if (!_isCharge2Ready)
            {
                _isCharge2Ready = true;
            }
        }
    }

    private void OnCharge1Completed()
    {
        _isCharge1Ready = true;
        if (charge1GlowEffect != null) charge1GlowEffect.PlayReadyEffect();
        if (charge1CompleteSE != null) AudioManager.Instance.PlaySE(charge1CompleteSE);
    }

    private void OnCharge2Completed()
    {
        _isCharge2Ready = true;
        if (charge2GlowEffect != null) charge2GlowEffect.PlayReadyEffect();
        if (charge2CompleteSE != null) AudioManager.Instance.PlaySE(charge2CompleteSE);
    }

    public bool TryConsumeCharge()
    {
        if (CurrentCharges > 0)
        {
            CurrentCharges--;
            Debug.Log($"[System] ダッシュ使用！ 残りチャージ: {CurrentCharges}");

            if (CurrentCharges == 1 && charge2GlowEffect != null) charge2GlowEffect.SetReadyStatus(false);
            if (CurrentCharges == 0 && charge1GlowEffect != null) charge1GlowEffect.SetReadyStatus(false);

            return true;
        }
        return false;
    }
}
