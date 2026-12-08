using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Threading;

public class SlashEffect : MonoBehaviour
{
    public enum TargetType
    {
        Player,
        Enemy
    }

    [Header("設定")]
    [SerializeField] private TargetType targetType;
    [SerializeField] private int damage = 20;

    [Header("タイミング")]
    [SerializeField] private float lifeTime = 1.0f;
    [SerializeField] private float impactDelay = 0.2f;
    [SerializeField] private float hitDuration = 0.1f;

    [Header("エフェクト")]
    [SerializeField] private EffectDataSO hitEffect;

    private BoxCollider2D _boxCol;
    private HashSet<GameObject> _hitEntities = new HashSet<GameObject>();
    private CancellationTokenSource _cts;

    void Awake()
    {
        _boxCol = GetComponent<BoxCollider2D>();
        // OverlapBoxAllによる独自判定を行うため、物理エンジン側の不要な演算を省く目的で無効化
        if (_boxCol != null) _boxCol.enabled = false;
    }

    void OnEnable()
    {
        _cts = new CancellationTokenSource();
        EffectSequence(_cts.Token).Forget();
    }

    void OnDisable()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }
    }


    public void SetDamage(int newDamage)
    {
        damage = newDamage;
    }

    private async UniTask EffectSequence(CancellationToken token)
    {
        // 複数回ヒットによる連続ダメージを防ぐため、攻撃判定前にヒット履歴をリセットする
        _hitEntities.Clear();

        try
        {
            await UniTask.Delay(TimeSpan.FromSeconds(impactDelay), cancellationToken: token);

            if (CameraShake.Instance != null)
            {
                CameraShake.Instance.Shake(0.15f, 0.3f);
            }


            float activeTimer = 0f;
            while (activeTimer < hitDuration)
            {
                CheckHitWithOverlapBox();
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, cancellationToken: token);
                activeTimer += Time.fixedDeltaTime;
            }

            CheckHitWithOverlapBox();

            float remainingTime = lifeTime - (impactDelay + hitDuration);
            if (remainingTime > 0)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(remainingTime), cancellationToken: token);
            }

            if (!token.IsCancellationRequested && gameObject.activeInHierarchy)
            {
                ObjectPoolManager.Instance.Release(gameObject);
            }
        }
        catch (OperationCanceledException)
        {

        }
    }

    private void CheckHitWithOverlapBox()
    {
        if (_boxCol == null) return;


        Vector2 center = transform.TransformPoint(_boxCol.offset);
        Vector2 size = new Vector2(_boxCol.size.x * Mathf.Abs(transform.lossyScale.x), _boxCol.size.y * Mathf.Abs(transform.lossyScale.y));
        float angle = transform.eulerAngles.z;

        // 物理エンジンのTickに依存せず、現在のフレームで空間内に存在する全オブジェクトを即座に取得するためOverlapBoxAllを使用
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, angle);

        string targetTag = (targetType == TargetType.Player) ? "Player" : "Enemy";

        foreach (var hit in hits)
        {
            if (hit != null && hit.CompareTag(targetTag))
            {
                var damageable = hit.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    GameObject rootObj = ((MonoBehaviour)damageable).gameObject;

                    if (!_hitEntities.Contains(rootObj))
                    {
                        if (hitEffect != null)
                        {
                            EffectManager.Instance.PlayEffect(hitEffect, rootObj.transform.position);
                        }

                        damageable.TakeDamage(damage);
                        _hitEntities.Add(rootObj);
                    }
                }
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (_boxCol == null) _boxCol = GetComponent<BoxCollider2D>();
        if (_boxCol == null) return;


        Gizmos.color = new Color(1f, 0f, 0f, 0.4f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale);
        Gizmos.DrawCube(_boxCol.offset, _boxCol.size);

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(_boxCol.offset, _boxCol.size);
    }
}