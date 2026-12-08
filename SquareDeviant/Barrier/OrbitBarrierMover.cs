using UnityEngine;

public class OrbitBarrierMover : MonoBehaviour
{
    public Transform centerTransform;
    public Vector3 centerOffset;
    public float speed;
    public bool useTransformCenter = true;

    void Update()
    {
        Vector3 pivot = useTransformCenter && centerTransform != null
                        ? centerTransform.position
                        : centerOffset;

        transform.RotateAround(pivot, Vector3.forward, speed * Time.deltaTime);
    }
}