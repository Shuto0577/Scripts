# CLOSED SPACE, CLOSED MIND のソースコード（自分の担当分）

大学のプロジェクト学習で作っている3Dアクションです。15人のチーム開発のうち、自分が書いたスクリプトだけを載せています。システム班リーダーとして、戦闘システム全般と焦り度検知システムを担当しています。

- 作品紹介：[GitHub](https://github.com/Shuto0577/TeamDev_3DAction_Game)
- プレイ動画：[YouTube](https://youtu.be/rMBgxXeTPgk)
- 3作品をまとめたソースコードの入口：[README](../README.md)

他のメンバーが書いたクラスを参照しているため、このフォルダだけでは動きません。読みやすいよう、元のプロジェクトの `Features/〇〇/Scripts/` のような階層は省いています。

---

## まず見てほしいコード：焦り度の検知と、ボスの追い込み

プレイヤーの行動から焦りを検知し、ボスの攻め方を変える仕組みです。

1. [PanicDetector.cs](Player/Panic/PanicDetector.cs)：毎フレームの観測値をまとめ、各指標に渡して、焦り度（0〜100）を公開する
2. [PanicSignal.cs](Player/Panic/PanicSignal.cs) と8つの指標（`FlightSignal`、`GuardSpamSignal`、`AimJitterSignal`、`TrapSignal`、`AimCancelSignal`、`HitChainSignal`、`WeaponThrashSignal`、`HealMashSignal`）：1指標1クラスで判定する
3. [PanicScoreCalculator.cs](Player/Panic/PanicScoreCalculator.cs)：各指標を合算する
4. [TutorialBossPanicPressure.cs](Enemy/TutorialBoss/TutorialBossPanicPressure.cs)：焦りの段階と系統から追い込み方を決め、攻撃間隔・攻撃の選ばれやすさ・間合いに補正をかける。追い込みには最大時間と命中数の上限を設け、必ず息継ぎを挟む
5. テスト：[TutorialBossPanicPressureTests.cs](Tests/Enemy/TutorialBoss/TutorialBossPanicPressureTests.cs)、[PanicSignalTests.cs](Tests/Player/Panic/PanicSignalTests.cs)

---

## フォルダ構成

- [Player](Player)：プレイヤー、武器（[Weapons](Player/Weapons)）、焦り度の検知（[Panic](Player/Panic)）
- [Enemy](Enemy)：ボス（[TutorialBoss](Enemy/TutorialBoss)、[KurageBoss](Enemy/KurageBoss)、[HakanageBoss](Enemy/HakanageBoss)）
- [Combat](Combat)：攻撃判定、ゲームオーバー、制限時間
- [PanicVerification](PanicVerification)：焦り度の検証用ステージ
- [Camera](Camera)、[Sound](Sound)、[UI](UI)
- [Editor](Editor)：焦り度ログの集計ツール、攻撃判定などの範囲をシーン上で調整するギズモ、音量調整ツール
- [Tests](Tests)：EditModeテスト

## 他のメンバーの手が入っているファイル

次のファイルには、他のメンバーによる修正が一部含まれています。

<details>
<summary>他メンバーの修正を一部含むファイル（33件）</summary>

- Combat/EnemyMeleeHitbox.cs
- Combat/PlayerMeleeHitbox.cs
- Enemy/EnemyBaseController.cs
- Enemy/EnemyStatus.cs
- Enemy/HakanageBoss/HakanageBossController.cs
- Enemy/HakanageBoss/HakanageBossLiquidProjectile.cs
- Enemy/HakanageBoss/HakanageBossPoisonArea.cs
- Enemy/HakanageBoss/States/HakanageBossDeathState.cs
- Enemy/HakanageBoss/States/HakanageBossNormalAttack1State.cs
- Enemy/HakanageBoss/States/HakanageBossNormalAttack2State.cs
- Enemy/HakanageBoss/States/HakanageBossSpecialAttackState.cs
- Enemy/KurageBoss/KurageBossController.cs
- Enemy/KurageBoss/KurageBossStabThrustEffect.cs
- Enemy/TutorialBoss/TutorialBossController.cs
- Enemy/TutorialBoss/States/TutorialBossCapturedState.cs
- Enemy/TutorialBoss/States/TutorialBossChaseState.cs
- Enemy/TutorialBoss/States/TutorialBossFlinchState.cs
- Enemy/TutorialBoss/States/TutorialBossGuardAdvanceState.cs
- Enemy/TutorialBoss/States/TutorialBossNormalAttack2State.cs
- Enemy/TutorialBoss/States/TutorialBossNormalAttackState.cs
- Enemy/TutorialBoss/States/TutorialBossPatrolState.cs
- Enemy/TutorialBoss/States/TutorialBossSearchState.cs
- Enemy/TutorialBoss/States/TutorialBossSoundInvestigateState.cs
- Enemy/TutorialBoss/States/TutorialBossSpecialAttackState.cs
- Player/PlayerController.cs
- Player/PlayerDeathHandler.cs
- Player/PlayerEscapeHandler.cs
- Player/PlayerQuickFoodUser.cs
- Player/PlayerTargetManager.cs
- Player/Weapons/HammerStates.cs
- Player/Weapons/IResettableWeapon.cs
- Tests/Player/PlayerQuickFoodUserTests.cs
- UI/Common/UIInputActionMap.cs

</details>

次の設定ファイル（9件）は、もとは自分がボスのクラス内に書いた設定値を、他のメンバーが共通化のために別ファイルへ切り出したものです。

<details>
<summary>他メンバーが切り出した設定ファイル（9件）</summary>

- Enemy/KurageBoss/KurageBossOrbitSettings.cs
- Enemy/KurageBoss/KurageBossStabSettings.cs
- Enemy/TutorialBoss/TutorialBossEngagementSettings.cs
- Enemy/TutorialBoss/TutorialBossGrabSettings.cs
- Enemy/TutorialBoss/TutorialBossMovementSettings.cs
- Enemy/TutorialBoss/TutorialBossNormalAttack2Settings.cs
- Enemy/TutorialBoss/TutorialBossNormalAttackSettings.cs
- Enemy/TutorialBoss/TutorialBossSightSettings.cs
- Enemy/TutorialBoss/TutorialBossSpecialAttackSettings.cs

</details>
