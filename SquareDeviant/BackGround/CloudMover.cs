using UnityEngine;

namespace SquareWar.Background
{
    public class CloudMover : MonoBehaviour
    {
        private float moveSpeed;
        private float fadeSpeed;
        private SpriteRenderer spriteRenderer;

        public void Setup(float speed, float fade)
        {
            moveSpeed = speed;
            fadeSpeed = fade;
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        void Update()
        {
            // Transform階層の回転に依存せず、常に画面下方向への一定のスクロールを保証するためSpace.Worldを指定
            transform.Translate(Vector3.down * moveSpeed * Time.deltaTime, Space.World);

            if (spriteRenderer != null)
            {
                Color color = spriteRenderer.color;
                color.a -= fadeSpeed * Time.deltaTime;
                spriteRenderer.color = color;

                // 描画負荷の増大を防ぐため、完全に不可視になった時点でオブジェクトを破棄する
                if (color.a <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            // フェードアウトが間に合わなかった場合でも、画面外の不要なオブジェクトが残り続けるのを防ぐフェイルセーフ
            if (transform.position.y < -15f)
            {
                Destroy(gameObject);
            }
        }
    }
}
