using UnityEngine;
using Cysharp.Threading.Tasks;
using System;

[RequireComponent(typeof(Collider2D))]
public class GiantHammerS3 : MonoBehaviour
{
    [SerializeField] private Transform firePoint;
    [SerializeField] private EffectDataSO hitEffect;
    public Transform FirePoint => firePoint;

    private int damage;
    private EnemyStatus enemyStatus;
    private static int layerPlayer = -1;

    private void Awake()
    {
        if (layerPlayer == -1)
            layerPlayer = LayerMask.NameToLayer("Player");

        var col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        // 物理演算による予期せぬ落下を防ぐため、Kinematicに設定して重力を無効化する
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
        }
    }

    private void OnEnable()
    {
        damage = 0;
        enemyStatus = null;
    }

    public void Initialize(int damage, EnemyStatus enemyStatus)
    {
        this.damage = damage;
        this.enemyStatus = enemyStatus;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject.layer == layerPlayer)
        {
            var target = other.GetComponent<IDamageable>();
            if (target != null)
            {
                EffectManager.Instance.PlayEffect(hitEffect, other.transform.position);
                target.TakeDamage(damage);
            }
            if (enemyStatus != null) enemyStatus.AddSpecialGauge(5);
        }
    }
}
