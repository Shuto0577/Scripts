using UnityEngine;

public class WrappingMover : MonoBehaviour
{
    private Vector2 moveVelocity;
    private float loopWidth, loopHeight;
    private float leftLimit, rightLimit, topLimit, bottomLimit;
    private bool use2D = false;

    public void InitializeWithGrid(Vector2 velocity, float loopW, float margin)
    {
        this.moveVelocity = velocity;
        this.loopWidth = loopW;
        this.use2D = false;

        float dist = transform.position.z - Camera.main.transform.position.z;
        float screenLeft = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, dist)).x;
        float screenRight = Camera.main.ViewportToWorldPoint(new Vector3(1, 0, dist)).x;

        this.leftLimit = screenLeft - (margin * 0.5f);
        this.rightLimit = screenRight + (margin * 0.5f);
    }

    public void Initialize2DWrapping(Vector2 velocity, float loopW, float loopH, float marginX, float marginY)
    {
        this.moveVelocity = velocity;
        this.loopWidth = loopW;
        this.loopHeight = loopH;
        this.use2D = true;

        float dist = transform.position.z - Camera.main.transform.position.z;
        Vector3 lt = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, dist));
        Vector3 rb = Camera.main.ViewportToWorldPoint(new Vector3(1, 0, dist));

        this.leftLimit = lt.x - (marginX * 0.5f);
        this.rightLimit = rb.x + (marginX * 0.5f);
        this.topLimit = lt.y + (marginY * 0.5f);
        this.bottomLimit = rb.y - (marginY * 0.5f);
    }

    void Update()
    {
        transform.Translate(moveVelocity * Time.deltaTime, Space.World);

        if (moveVelocity.x < 0 && transform.position.x < leftLimit)
            transform.position += new Vector3(loopWidth, 0, 0);
        else if (moveVelocity.x > 0 && transform.position.x > rightLimit)
            transform.position -= new Vector3(loopWidth, 0, 0);

        if (use2D)
        {
            if (moveVelocity.y < 0 && transform.position.y < bottomLimit)
                transform.position += new Vector3(0, loopHeight, 0);
            else if (moveVelocity.y > 0 && transform.position.y > topLimit)
                transform.position -= new Vector3(0, loopHeight, 0);
        }
    }
}