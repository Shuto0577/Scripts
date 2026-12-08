using UnityEngine;

// 名前検索（transform.Find）のトラブルを避けるために各パーツへの参照を保持するコンポーネント
public class CommandoTank : MonoBehaviour
{
    [Tooltip("砲台部分（プレイヤーの方向へ回転する）")]
    public Transform cannonBarrel;

    [Tooltip("弾の発射位置")]
    public Transform firePoint;
}
