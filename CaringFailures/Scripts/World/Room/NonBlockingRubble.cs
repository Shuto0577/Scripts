using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 壊れた壁の破片・吹き飛んだ扉の羽を、キャラクター（プレイヤー・化け物）とぶつからない瓦礫にする。
    ///
    /// 破片は重く大きいため、そのままだとプレイヤーが押し負けて視点ごと流され、
    /// 穴の前に積もった破片でプレイヤーも化け物も通れなくなる。
    /// 床・壁・他の破片とはこれまで通りぶつかるので、崩れて積もる見た目は変わらない。
    /// ・プレイヤー：Rigidbody.excludeLayers で Player レイヤーとの接触を切る（衝突マトリクスでは Player と Debris が接触する設定のため）
    /// ・化け物：体の当たり判定（FailuresBody レイヤー）は衝突マトリクスで Debris とぶつからない設定で、
    /// 　追跡中の直進は CapsuleCast で壁を判定する。
    /// 　その判定から外れるよう、破片を Debris レイヤーへ移す（判定のマスクは Debris を含めていない）
    /// </summary>
    public static class NonBlockingRubble
    {
        private static readonly string[] CharacterLayerNames = { "Player", "Failures" };

        public static void Apply(Rigidbody body)
        {
            int debrisLayer = LayerMask.NameToLayer(DebrisPiece.DebrisLayerName);
            if (debrisLayer < 0)
            {
                Debug.LogError($"[NonBlockingRubble] レイヤー「{DebrisPiece.DebrisLayerName}」が無いため、破片が化け物の進路を塞ぐ。", body);
                return;
            }

            body.excludeLayers = LayerMask.GetMask(CharacterLayerNames);

            // 複合コライダーは子に付くことがあるため、この Rigidbody に属するコライダーをすべて移す
            foreach (Collider bodyCollider in body.GetComponentsInChildren<Collider>(true))
            {
                if (bodyCollider.GetComponentInParent<Rigidbody>(true) == body)
                    bodyCollider.gameObject.layer = debrisLayer;
            }
        }
    }
}
