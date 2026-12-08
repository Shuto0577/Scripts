using UnityEngine;
using System;

public class ParryCircle : MonoBehaviour
{
    [SerializeField] private Transform outerRing;
    [SerializeField] private Transform innerRing;
    
    private float perfectThreshold = 0.1f;
    private float goodThreshold = 0.3f;
    
    private float _duration;
    private float _timer;
    private float _initialScale = 3.0f;
    private float _targetScale = 0.5f;
    private Action<int> _onResult;
    private bool _judged = false;

    public void Initialize(float duration, float startScale, Action<int> onResult)
    {
        _duration = duration;
        _initialScale = startScale;
        _onResult = onResult;
        _timer = 0f;
        _judged = false;

        if (outerRing != null) outerRing.localScale = Vector3.one * _targetScale;
        if (innerRing != null) innerRing.localScale = Vector3.one * _initialScale;
    }

    void Update()
    {
        if (_judged) return;

        _timer += Time.deltaTime;
        float progress = _timer / _duration;
        
        if (innerRing != null)
        {
            float currentScale = Mathf.Lerp(_initialScale, _targetScale, progress);
            innerRing.localScale = Vector3.one * currentScale;
        }

        if (_timer >= _duration + goodThreshold)
        {
            Judge(0);
        }
    }

    public void OnPlayerAttack()
    {
        if (_judged) return;
        
        float diff = Mathf.Abs(_timer - _duration);
        
        if (diff <= perfectThreshold)
        {
            Judge(2);
        }
        else if (diff <= goodThreshold)
        {
            Judge(1);
        }
        else
        {
            Judge(0);
        }
    }

    private void Judge(int result)
    {
        _judged = true;
        _onResult?.Invoke(result);
        
        if (result == 2) 
        {
            Debug.Log("Parry Perfect!");
        }
        else if (result == 1)
        {
            Debug.Log("Parry Good!");
        }
        else
        {
            Debug.Log("Parry Miss!");
        }
        
        Destroy(gameObject, 0.2f);
    }
}
