using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象のアニメーション制御の抽象基底クラス。
    ///
    /// ステータスに対応する Animator のフラグ（表情レイヤー等）は CommonAnimHashes として
    /// 全種類共通のパラメータ名に定めているため、その反映はここで行う。
    /// 世話対象の種類ごとに異なる固有アニメーション（攻撃・演出等）は、各ステートから個別に再生する。
    ///
    /// ジャンプスケア演出中は、演出が指定した絵以外に書き換えられては困るため、
    /// Animator への書き込み口をこのクラスに一本化し、演出中はロックできるようにしている。
    /// 実際の書き込み（Apply～）は種類ごとの派生クラスが行い、
    /// 外から呼ぶ口（Set～）はロックを見てから通すかどうかを決める。
    /// </summary>
    [RequireComponent(typeof(CaringTargetStatus))]
    public abstract class CaringTargetVisuals : MonoBehaviour
    {
        /// <summary>
        /// トリガーを出してから指定ステートに入るまで待つ上限（秒）。
        /// Animator に遷移が無いと永久に入らず、行動が固まってしまうため、これを過ぎたら待つのをやめる
        /// </summary>
        private const float StateEnterTimeout = 1f;

        private CaringTargetStatus _statusController;

        /// <summary>この世話対象のステータス。種類ごとの見た目（居眠り中に顔のレイヤーを止める等）が参照する</summary>
        protected CaringTargetStatus StatusController => _statusController;

        /// <summary>
        /// 演出用のロック中かどうか。
        /// true の間、演出側（SetPerformance～）以外からの書き込みはすべて捨てる。
        /// </summary>
        public bool IsPerformanceLocked { get; private set; }

        protected virtual void Awake()
        {
            _statusController = GetComponent<CaringTargetStatus>();
        }

        protected virtual void OnEnable()
        {
            _statusController.OnStatusChanged += HandleStatusChanged;
        }

        protected virtual void OnDisable()
        {
            _statusController.OnStatusChanged -= HandleStatusChanged;
        }

        // ここから下が Animator への実際の書き込み。種類ごとに実装する。
        protected abstract void ApplyFloat(int hash, float value);
        protected abstract void ApplyBool(int hash, bool value);
        protected abstract void ApplyTrigger(int hash);

        /// <summary>
        /// まだ消費されていない Trigger をすべて取り消す。
        /// Trigger は遷移で使われるまで残るため、演出前に予約された単発の動き（目玉・顎など）が演出中に再生されてしまう。
        /// </summary>
        protected abstract void ApplyResetTriggers();

        /// <summary>体を通常の待機ステートへ戻す。ステート名は種類ごとに違うため派生側で実装する。</summary>
        protected abstract void ApplyBaseIdle();

        /// <summary>
        /// 体のレイヤー（Base Layer）が指定ステートを再生中か。そのステートへ遷移している途中も再生中とみなす。
        /// </summary>
        /// <param name="normalizedTime">指定ステートの再生位置（1で1回分再生し終えた）。遷移の途中でまだ入りきっていなければ 0</param>
        public abstract bool IsBaseLayerPlaying(int stateHash, out float normalizedTime);

        /// <summary>
        /// 体のレイヤーの指定ステートに入るのを待ち、抜けるか1回分再生し終えるまで待つ。
        /// 行動の長さはクリップ（と Animator のステートの Speed）だけで決め、コードに秒数を持たないためのもの。
        /// 抜ける遷移が無いステートでも最後のコマで止まらないよう、1回分で打ち切る。
        ///
        /// 前の回の再生が抜ける遷移の途中（再生位置が1以上）で残っていても、新しく入ったとはみなさない。
        /// </summary>
        /// <param name="stateName">入れなかったときのエラーに出すステート名</param>
        /// <param name="onPlaying">再生中に毎フレーム、再生位置（0〜1）を渡して呼ぶ。注視の延長や区間ごとの処理に使う</param>
        /// <returns>ステートに入れず（Animator に遷移が無い）待たずに終えたとき false</returns>
        public async UniTask<bool> WaitBaseLayerStateAsync(int stateHash, string stateName, CancellationToken ct,
            Action<float> onPlaying = null)
        {
            float waited = 0f;
            while (!IsBaseLayerPlaying(stateHash, out float enteredTime) || enteredTime >= 1f)
            {
                if (waited >= StateEnterTimeout)
                {
                    Debug.LogError($"[{name}] {stateName} ステートへ遷移しないため、再生し終えるのを待たずに次へ進む。" +
                                   "Animator の Base Layer に遷移と Motion があるか確認すること。", this);
                    return false;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                waited += Time.deltaTime;
            }

            while (IsBaseLayerPlaying(stateHash, out float normalizedTime) && normalizedTime < 1f)
            {
                onPlaying?.Invoke(normalizedTime);
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            return true;
        }

        // ここから下が通常の呼び出し口。演出中は無視される。
        public void SetFloat(int hash, float value)
        {
            if (IsPerformanceLocked) return;
            ApplyFloat(hash, value);
        }

        public void SetBool(int hash, bool value)
        {
            if (IsPerformanceLocked) return;
            ApplyBool(hash, value);
        }

        public void SetTrigger(int hash)
        {
            if (IsPerformanceLocked) return;
            ApplyTrigger(hash);
        }

        /// <summary>
        /// ジャンプスケア演出のためにアニメーションをロックします。
        ///
        /// ロック中は通常の書き込み口をすべて無視するため、撫でる・洗うといったインタラクトや
        /// 歩行速度の反映が、演出中の絵を書き換えることがなくなる。
        /// ロックする前に、演出の邪魔になる状態（ステータス由来のフラグ・予約済みの Trigger・歩行速度）を消しておく。
        /// すでにロック中でも消し直す（ジャンプスケアのロック中にゲームオーバーへ切り替わる場合など）。
        /// </summary>
        public void LockForPerformance()
        {
            ClearStatusFlags();
            ApplyResetTriggers();

            // 歩いている途中で演出へ入ると、止まっているのに足だけ動いたままになる
            ApplyFloat(CommonAnimHashes.Speed, 0f);

            IsPerformanceLocked = true;
        }

        /// <summary>
        /// 演出のロックを解除し、現在のステータスからアニメーションを復元します。
        /// 演出中に付与・解除されたステータスもここでまとめて反映されます。
        /// </summary>
        public void UnlockFromPerformance()
        {
            if (!IsPerformanceLocked) return;
            IsPerformanceLocked = false;

            foreach (StatusType status in _statusController.ActiveStatuses)
            {
                ApplyStatusFlag(status, true);
            }
        }

        // ここから下が演出側の呼び出し口。ロック中でも通る。
        /// <summary>演出用のフラグを立て下げします。</summary>
        public void SetPerformanceBool(int hash, bool value) => ApplyBool(hash, value);

        /// <summary>演出用の単発アニメーション（ゲームオーバーの突き刺し等）を再生します。</summary>
        public void SetPerformanceTrigger(int hash) => ApplyTrigger(hash);

        /// <summary>演出中に動かしてよい値（ゲームオーバーの追跡中の歩く速さ等）を書きます。</summary>
        public void SetPerformanceFloat(int hash, float value) => ApplyFloat(hash, value);

        /// <summary>
        /// 体を通常の待機へ戻します。
        /// 演出に入った時点で攻撃などの単発アニメーションが再生中だと、体だけ動いたままになるため、
        /// 体を止めたい演出はこれを呼んで待機へ引き戻します。
        /// </summary>
        public void PlayPerformanceBaseIdle() => ApplyBaseIdle();

        /// <summary>
        /// ステータス由来の Animator フラグをすべて下ろします。
        /// 種類ごとに独自のフラグを増やした場合は、ここを上書きしてそれも下ろすこと。
        ///
        /// Animator の AnyState 遷移はフラグが立っている限り何度でも成立する。
        /// 演出用のステートは AnyState 遷移の最後に並んでいるため、下ろしておかないと
        /// 噴火や居眠りの表情にすぐ奪われてしまう。
        /// </summary>
        protected virtual void ClearStatusFlags()
        {
            ApplyBool(CommonAnimHashes.IsAngry, false);
            ApplyBool(CommonAnimHashes.IsMelancholy, false);
            ApplyBool(CommonAnimHashes.IsHighEnergy, false);
            ApplyBool(CommonAnimHashes.IsFun, false);
            ApplyBool(CommonAnimHashes.IsSleep, false);

            // 撫でられている最中に演出へ入ると、気持ちよさの表情が演出より優先されてしまう
            ApplyFloat(CommonAnimHashes.Interact_FeelGood_Blend, 0f);
        }

        /// <summary>
        /// ステータスの付与/解除を Animator のフラグへ反映します。
        /// 演出中は演出側のアニメーションを優先するため、何も反映しません。
        /// </summary>
        private void HandleStatusChanged(StatusType status, bool isAdded)
        {
            if (IsPerformanceLocked) return;

            ApplyStatusFlag(status, isAdded);
        }

        /// <summary>
        /// ステータス1つぶんの Animator フラグを反映します。
        /// 暴走危機（RampageCrisis）は表情を持たない。噴火の首ガクガクを流用すると噴火と見分けがつかないため、
        /// 体の地団太（行動側が割り込ませる）だけで見せる。
        /// </summary>
        private void ApplyStatusFlag(StatusType status, bool isAdded)
        {
            switch (status)
            {
                case StatusType.Eruption:
                    ApplyBool(CommonAnimHashes.IsAngry, isAdded);
                    break;
                case StatusType.Melancholy:
                    ApplyBool(CommonAnimHashes.IsMelancholy, isAdded);
                    break;
                case StatusType.HighTension:
                    ApplyBool(CommonAnimHashes.IsHighEnergy, isAdded);
                    break;
                case StatusType.Cheerful:
                    ApplyBool(CommonAnimHashes.IsFun, isAdded);
                    break;
                case StatusType.Napping:
                    ApplyBool(CommonAnimHashes.IsSleep, isAdded);
                    break;
            }
        }
    }
}
