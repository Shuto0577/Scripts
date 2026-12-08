using UnityEngine;
using System.Collections.Generic;
public class DragonCurveBullet : BulletBase
{
    private List<bool> _turns;
    private int _currentIndex;
    private float _segmentLength;
    private float _distanceTraveledInSegment;
    private Vector3 _startPosOfSegment;
    
    // 計算コスト削減のため、生成ごとの再計算を避けキャッシュする
    private static Dictionary<int, List<bool>> _dragonCurveCache = new Dictionary<int, List<bool>>();

    public void InitializeDragon(Vector2 direction, float speed, int damage, int order, float segmentLength)
    {
        base.Initialize(direction, speed, damage);
        _segmentLength = segmentLength;
        _currentIndex = 0;
        _distanceTraveledInSegment = 0f;
        _startPosOfSegment = transform.position;
        
        _startPosOfSegment = transform.position;
        
        if (!_dragonCurveCache.ContainsKey(order))
        {
            _dragonCurveCache[order] = GenerateDragonCurve(order);
        }
        _turns = _dragonCurveCache[order];

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = direction.normalized * speed;
        }
    }

    protected void FixedUpdate()
    {
        if (rb == null || _turns == null || _currentIndex >= _turns.Count) return;

        
        float dist = rb.linearVelocity.magnitude * Time.fixedDeltaTime;
        _distanceTraveledInSegment += dist;

        if (_distanceTraveledInSegment >= _segmentLength)
        {
            if (_currentIndex < _turns.Count)
            {
                bool turnRight = _turns[_currentIndex];
                float angle = turnRight ? -90f : 90f;
                
                Vector2 currentVel = rb.linearVelocity;
                Vector2 newVel = Quaternion.Euler(0, 0, angle) * currentVel;
                rb.linearVelocity = newVel;
                
                // ドリフト防止のための位置補正？
                _distanceTraveledInSegment -= _segmentLength;
                _currentIndex++;
            }
        }
        
        if (rb.linearVelocity != Vector2.zero)
        {
             float angle = Mathf.Atan2(rb.linearVelocity.y, rb.linearVelocity.x) * Mathf.Rad2Deg;
             transform.rotation = Quaternion.Euler(0, 0, angle - 90f);
        }
    }

    private static List<bool> GenerateDragonCurve(int order)
    {
        List<bool> sequence = new List<bool>();
        
        for (int i = 0; i < order; i++)
        {
            List<bool> next = new List<bool>(sequence);
            next.Add(true);
            
            for (int j = sequence.Count - 1; j >= 0; j--)
            {
                next.Add(!sequence[j]);
            }
            sequence = next;
        }
        return sequence;
    }
}
