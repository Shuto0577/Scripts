namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 攻撃クリップの AnimationEvent から武器へ伝える合図の種類。
    /// クリップ上の関数名との対応は <see cref="PlayerAnimationEventRelay"/> を参照。
    /// </summary>
    public enum WeaponAnimationEventType
    {
        /// <summary>攻撃判定を有効にする(関数名: TriggerEnableHitbox)。</summary>
        HitboxOn,

        /// <summary>攻撃判定を無効にする(関数名: TriggerDisableHitbox)。</summary>
        HitboxOff,

        /// <summary>このフレーム以降、先行入力済みなら次段へ繋ぐ(関数名: ComboWindowOpen)。</summary>
        ComboWindowOpen,

        /// <summary>このフレーム以降、移動入力で硬直をキャンセルできる(関数名: RecoveryStart)。</summary>
        RecoveryStart,

        /// <summary>投擲物を手から離す(関数名: ThrowRelease)。</summary>
        ThrowRelease,

        /// <summary>
        /// 投げモーションをこのフレームで止め、投げた鎌を受け取ったら続き(受け取りモーション)を再生する(関数名: ThrowHold)。
        /// ThrowRelease より後に置く。
        /// </summary>
        ThrowHold,

        /// <summary>行動の終わり。ここで操作を返し、移動モーションへ戻す(関数名: ActionEnd)。</summary>
        ActionEnd,

        /// <summary>矢を生成する(関数名: GenerateArrow)。</summary>
        GenerateArrow,

        /// <summary>弓を引き切った。矢をつがえて発射可能にする(関数名: DrawComplete)。</summary>
        DrawComplete,

        /// <summary>弓の発射後の戻りが終わった。次の矢を引ける(関数名: ReleaseEnd)。</summary>
        ReleaseEnd,

        /// <summary>ハンマーの噴射エフェクトを出し始める(関数名: ThrustStart)。</summary>
        ThrustStart,

        /// <summary>ハンマーの叩きつけで、敵の近くへ跳んで移動し始める(関数名: LeapStart)。</summary>
        LeapStart,

        /// <summary>ハンマーを地面に叩きつけた瞬間。衝撃エフェクトと範囲攻撃判定を出す(関数名: SlamImpact)。</summary>
        SlamImpact,
    }
}
