using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(BoxCollider2D))]
public class WeaponHitbox : MonoBehaviour
{
    [SerializeField] private EffectDataSO _hitEff;
    private int _currentDamage;
    private S_EnemyBaseController _sController;
    private EnemyBaseController _baseController;

    public void SetDamage(int damage)
    {
        _currentDamage = damage;
    }

    public void Initialize(S_EnemyBaseController ctrl, int damage)
    {
        _sController = ctrl;
        _baseController = null;
        _currentDamage = damage;
    }

    public void Initialize(EnemyBaseController ctrl, int damage)
    {
        _baseController = ctrl;
        _sController = null;
        _currentDamage = damage;
    }

    private BoxCollider2D _collider;
    private HashSet<int> _hitTargets = new HashSet<int>();
    [SerializeField] private LayerMask playerLayer;

    private int _playerLayer;

    void Awake()
    {
        _collider = GetComponent<BoxCollider2D>();

        _playerLayer = LayerMask.NameToLayer("Player");
    }

    void OnEnable()
    {
        _hitTargets.Clear();
    }

    public void ResetHit()
    {
        _hitTargets.Clear();
    }

    void Update()
    {
        if (_collider == null) return;

        Vector2 center = transform.TransformPoint(_collider.offset);
        Vector2 size = _collider.size;
        float angle = transform.eulerAngles.z;

        Collider2D[] results = Physics2D.OverlapBoxAll(center, size, angle, playerLayer);

        foreach (var col in results)
        {
            if (col.gameObject == gameObject) continue;

            int id = col.gameObject.GetInstanceID();

            // パーツごとの多段ヒットを防ぐため、本体のIDに統一する
            SharpController sharp = col.GetComponentInParent<SharpController>();
            if (sharp != null)
            {
                id = sharp.gameObject.GetInstanceID();
            }

            if (_hitTargets.Contains(id)) continue;

            bool isHit = false;

            CharacterStatus status = col.GetComponentInParent<CharacterStatus>();

            if (sharp != null && sharp.IsParryWindowActive)
            {
                GameObject attackerObj = _sController != null ? _sController.gameObject : (_baseController != null ? _baseController.gameObject : this.gameObject);

                bool parried = sharp.TryParry(attackerObj.transform.position, attackerObj, false, center);
                if (parried)
                {
                    _hitTargets.Add(id);
                    continue;
                }
            }

            if (status != null && status.IsInvincible)
            {
                continue;
            }

            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null)
            {
                target.TakeDamage(_currentDamage);
                if (_hitEff != null) EffectManager.Instance.PlayEffect(_hitEff, col.transform.position, 1f);

                if (_sController != null) _sController.OnDamageDealt();
                else if (_baseController != null) _baseController.OnDamageDealt();

                Debug.Log($"Hit Player! Given {_currentDamage} damage.");
                isHit = true;
            }

            if (isHit)
            {
                _hitTargets.Add(id);
            }
        }
    }
}
