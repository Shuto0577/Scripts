using UnityEngine;
using Cysharp.Threading.Tasks;

[RequireComponent(typeof(Rigidbody2D))]
public class AssassinClone : MonoBehaviour
{
    private AssassinController _owner;
    private Rigidbody2D _rb;
    private SpriteRenderer _sr;
    private Animator _anim;
    private WeaponHitbox _hitbox;

    public void Initialize(AssassinController owner)
    {
        _owner = owner;
        _rb = GetComponent<Rigidbody2D>();
        _sr = GetComponent<SpriteRenderer>();
        _anim = GetComponent<Animator>();
        _hitbox = GetComponentInChildren<WeaponHitbox>();

        if (_owner != null)
        {
            if (_sr != null && _owner.GetComponent<SpriteRenderer>() != null)
            {
                _sr.sprite = _owner.GetComponent<SpriteRenderer>().sprite;
                _sr.color = new Color(1f, 1f, 1f, 0.8f);
            }
        }
        
        SetHitboxActive(false, 0);
    }

    public void SetHitboxActive(bool isActive, int damage)
    {
        if (_hitbox != null)
        {
            _hitbox.SetDamage(damage);
            _hitbox.gameObject.SetActive(isActive);
        }
    }

    public void Move(Vector2 velocity)
    {
        if (_rb != null) _rb.linearVelocity = velocity;
        FaceDirection(velocity);
    }

    public void Stop()
    {
        if (_rb != null) _rb.linearVelocity = Vector2.zero;
        if (_anim != null) _anim.SetBool("rush", false);
    }

    public void Dash(Vector2 velocity, bool withHitbox, int damage)
    {
        Move(velocity);
        SetHitboxActive(withHitbox, damage);
        if (_anim != null) 
        {
            _anim.SetTrigger("Attack");
            _anim.SetBool("rush", true);
        }
    }

    private void FaceDirection(Vector2 dir)
    {
        if (dir.sqrMagnitude > 0.01f)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, angle + 90f);
        }
    }

    public void Vanish()
    {
        Destroy(gameObject);
    }
}
