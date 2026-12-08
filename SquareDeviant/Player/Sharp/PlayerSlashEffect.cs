using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;

public class PlayerSlashEffect : MonoBehaviour
{
    [Header("パラメータ")]
    [SerializeField] private int damage = 20;
    [SerializeField] private float lifeTime = 1.0f;
    // 攻撃判定が出る前にプレイヤーの予兆エフェクトを見せることで、アクションの重量感を演出するための遅延時間
    [SerializeField] private float impactDelay = 0.2f;
    [SerializeField] private float hitDuration = 0.1f;
    [SerializeField] private EffectDataSO hitEffect;
    private Collider2D _col;
    
    // OnTriggerEnterとManualHitCheckの両方で検知した場合に多段ヒットが生じるバグを防ぐため、一度ダメージを与えた対象を記録する
    private HashSet<Collider2D> _hitEnemies = new HashSet<Collider2D>();

    void Awake()
    {
        _col = GetComponent<Collider2D>();
        _col.enabled = false;
        _col.isTrigger = true;

        EffectSequence().Forget();
    }

    private async UniTask EffectSequence()
    {
        var token = this.GetCancellationTokenOnDestroy();
        if (CameraShake.Instance != null)
        {
            // プレイヤーに攻撃の重量感（ヒットストップに似たフィードバック）を与えるため、0.15秒の揺れを発生させる
            CameraShake.Instance.Shake(0.15f, 0.3f);
        }

        await UniTask.Delay(TimeSpan.FromSeconds(impactDelay), cancellationToken: token);

        _col.enabled = true;
        Debug.Log(">> Effect Hitbox ON & Camera Shake");
        await UniTask.Delay(TimeSpan.FromSeconds(hitDuration), cancellationToken: token);
        
        ManualHitCheck();

        _col.enabled = false;

        ManualHitCheck();

        float remainingTime = lifeTime - (impactDelay + hitDuration);
        if (remainingTime > 0)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(remainingTime), cancellationToken: token);
        }

        Destroy(gameObject);
    }

    private void ManualHitCheck()
    {
        if (_col == null || !_col.enabled) return;

        ContactFilter2D filter = ContactFilter2D.noFilter;
        Collider2D[] results = new Collider2D[20];
        int count = _col.Overlap(filter, results);

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = results[i];
            if (hit != null && hit.CompareTag("Enemy") && !_hitEnemies.Contains(hit))
            {
                var enemy = hit.GetComponent<EnemyStatus>();
                if (enemy != null)
                {
                    EffectManager.Instance.PlayEffect(hitEffect, transform.position);
                    enemy.TakeDamage(damage);
                    _hitEnemies.Add(hit);
                }
            }
        }
    }

    // 物理エンジンの更新タイミングとフレームレートのズレにより、高速移動する敵がManualHitCheckをすり抜ける現象を防ぐための補完判定
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Enemy") && !_hitEnemies.Contains(other))
        {
            var enemy = other.GetComponent<EnemyStatus>();
            if (enemy != null)
            {
                EffectManager.Instance.PlayEffect(hitEffect, transform.position);
                enemy.TakeDamage(damage);
                _hitEnemies.Add(other);
            }
        }
    }
}
