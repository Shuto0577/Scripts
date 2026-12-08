using UnityEngine;
using System;

public class BarrierObject : MonoBehaviour, IDamageable
{
    [SerializeField] protected int maxHp = 3;
    // ステージギミックとしての破壊不可オブジェクトを実現するためのフラグ
    [SerializeField] protected bool isInvincible = false;
    [Header("ビジュアル設定")]
    [SerializeField] protected SpriteRenderer spriteRenderer;
    [SerializeField] protected Gradient hpColorGradient;

    [Header("システム設定")]
    [SerializeField] protected float invincibilityDuration = 0.1f;
    [SerializeField] protected EffectDataSO breakedEffect;

    protected int currentHp;
    protected int currentMaxHp;
    protected float lastDamageTime = -1f;

    // 敵が個別のトラップ効果やギミックを後付けでバインドするためのコールバック
    public Action OnBreakAction;

    protected virtual void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    public virtual void Initialize(int customHp = -1)
    {
        currentHp = (customHp > 0) ? customHp : maxHp;
        currentMaxHp = currentHp;
        lastDamageTime = -1f;
        // プールからの再利用時、前回の生成者が登録したコールバックが誤爆するのを防ぐため初期化
        OnBreakAction = null;

        UpdateColor();
    }

    public virtual void TakeDamage(int damage)
    {
        if (isInvincible) return;
        // ジッターによる連続ヒットや、フレームレート低下時の多重判定を防ぐための猶予期間
        if (Time.time < lastDamageTime + invincibilityDuration) return;

        lastDamageTime = Time.time;
        currentHp -= damage;

        Debug.Log($"[BarrierObject] {gameObject.name} took {damage} damage. HP: {currentHp}/{currentMaxHp}");

        UpdateColor();

        if (currentHp <= 0)
        {
            OnBreak();
        }
    }

    protected virtual void UpdateColor()
    {
        if (spriteRenderer == null) return;
        if (hpColorGradient == null)
        {
            return;
        }

        // 最大HPが1の即死オブジェクトにおいて、不要な計算負荷と色の再評価を防ぐため
        if (currentMaxHp < 2) return;

        float hpRatio = Mathf.Clamp01((float)currentHp / currentMaxHp);
        spriteRenderer.color = hpColorGradient.Evaluate(hpRatio);
    }

    protected virtual void OnBreak()
    {
        OnBreakAction?.Invoke();

        EffectManager.Instance.PlayEffect(breakedEffect, transform.position);

        ObjectPoolManager.Instance.Release(gameObject);
    }
}