using UnityEngine;
using Cysharp.Threading.Tasks;


public class OilSplatter : MonoBehaviour
{
    [Header("油エリア設定")]
    [SerializeField] private float lifetime = 5.0f;
    [SerializeField] private float speedSlowMultiplier = 0.5f;
    [SerializeField] private float slowDuration = 1.5f;
    [SerializeField] private float slowInterval = 0.5f;

    private float _lifeTimer;
    private float _slowTimer;
    private CharacterStatus _playerInArea;

    private void OnEnable()
    {
        _lifeTimer = 0f;
        _slowTimer = 0f;
        _playerInArea = null;
    }

    private void Update()
    {
        _lifeTimer += Time.deltaTime;
        if (_lifeTimer >= lifetime)
        {
            ObjectPoolManager.Instance.Release(gameObject);
            return;
        }

        if (_playerInArea != null)
        {
            _slowTimer += Time.deltaTime;
            if (_slowTimer >= slowInterval)
            {
                _slowTimer = 0f;
                _playerInArea.ApplySpeedModifier(speedSlowMultiplier, slowDuration);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            _playerInArea = other.GetComponent<CharacterStatus>();
            _playerInArea?.ApplySpeedModifier(speedSlowMultiplier, slowDuration);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            _playerInArea = null;
        }
    }
}
