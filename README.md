# ソースコード（ポートフォリオ用）
 
ゲームプログラマ志望の大学生（28卒）のソースコードです。3作品のスクリプトを、作品ごとにフォルダで分けて載せています。
 
- 載せているのはスクリプト（と一部の仕様書）だけです。モデル・サウンド・外部アセットは含まないため、このリポジトリだけではUnityで開いて動かすことはできません。
- 開発用のリポジトリは別にあり、そちらは非公開です。
 
| 作品 | 内容 | ソースコード（このリポジトリ内のフォルダ） | 作品紹介（README） | プレイ動画 |
|---|---|---|---|---|
| CaringFailures | 化け物をお世話する3Dのサバイバルホラー。個人開発（約2か月半でβ版） | [CaringFailures/](.CaringFailures) | [GitHub](https://github.com/Shuto0577/CaringFailures) | [YouTube](https://youtu.be/rKZcAX_y5iw) |
| SquareDeviant | パリィアクションと弾幕シューティングの2Dゲーム。個人開発（約1年） | [SquareDeviant/](SquareDeviant) | [GitHub](https://github.com/Shuto0577/SquareDeviant) | [YouTube](https://youtu.be/XPA6sUci-JA) |
| CLOSED SPACE, CLOSED MIND | 大学のプロジェクト学習で作っている3Dアクション。15人のチーム開発のうち、自分が書いたスクリプトだけ | [CLOSED_SPACE_CLOSED_MIND/](CLOSED_SPACE_CLOSED_MIND) | [GitHub](https://github.com/Shuto0577/TeamDev_3DAction_Game) | [YouTube](https://youtu.be/rMBgxXeTPgk) |
 
---
 
## まず見てほしいコード
 
### 1. 一人称の手の動き（CaringFailures）
 
多くのゲームでは、物を拾ったりボタンを押したりするときの手の動きは、スムーズさを優先して簡略化されています。本作は一人称で、飼育員のような生々しさを出したかったため、手が実際に物を掴んで追従し、ボタンにも実際に触れて押すように処理しています。テストプレイで動きへの不満は出ず、スムーズさとリアルさを両立できました。
 
設計は「司令塔が1つあり、左右の手がそれぞれ自分の状態を持つ」形です。
 
1. [PlayerHands.cs](CaringFailures/Scripts/Player/Hands/PlayerHands.cs)：司令塔。拾う・置く・使う・触れる・読むといった要求を受け、一連の動作（Sequence）を1つずつ起動し、左右の手へ状態を渡す。動かす起点はアイテムで、手はアイテムの掴む位置（GripPoint）へ毎フレーム追従する
2. [HandController.cs](CaringFailures/Scripts/Hands/HandController.cs) と [IHandState.cs](CaringFailures/Scripts/Hands/IHandState.cs)：片手ごとのステートマシン。今の状態が決めた追従先とweightをRigへ書き込む。左右は別々の状態を持てる（片手で持ったまま、もう片方で触れる等）
3. 手の状態：[Hands](CaringFailures/Scripts/Hands)（`IdleHandState`、`ReachHandState`、`HoldGripHandState`）、[Player/Hands](CaringFailures/Scripts/Player/Hands)（`TouchHandState`、`PageHandState`、`BareHandSurfaceState`）
4. 一連の動作：`PickUpSequence`、`DropSequence`、`TouchSequence`（スイッチ等へ手を伸ばし、触れた時点で効果を出す）、`ThrustSequence`、`ReadingSequence`（[Player/Hands](CaringFailures/Scripts/Player/Hands)）
5. 触れる位置の指定：[InteractTouchPoint.cs](CaringFailures/Scripts/World/Interactable/InteractTouchPoint.cs)、掴む位置：[ItemGripPoints.cs](CaringFailures/Scripts/World/Items/ItemGripPoints.cs)
 
### 2. 焦り度の検知と、ボスの追い込み（CLOSED SPACE, CLOSED MIND）
 
プレイヤーの行動から焦りを検知し、ボスの攻め方を変える仕組みです。
 
1. [PanicDetector.cs](CLOSED_SPACE_CLOSED_MIND/Features/Player/Scripts/Panic/PanicDetector.cs)：毎フレームの観測値をまとめ、各指標に渡して、焦り度（0〜100）を公開する
2. [PanicSignal.cs](CLOSED_SPACE_CLOSED_MIND/Features/Player/Scripts/Panic/PanicSignal.cs) と8つの指標（`FlightSignal`、`GuardSpamSignal`、`AimJitterSignal`、`TrapSignal`、`AimCancelSignal`、`HitChainSignal`、`WeaponThrashSignal`、`HealMashSignal`）：1指標1クラスで判定する
3. [PanicScoreCalculator.cs](CLOSED_SPACE_CLOSED_MIND/Features/Player/Scripts/Panic/PanicScoreCalculator.cs)：各指標を合算する
4. [TutorialBossPanicPressure.cs](CLOSED_SPACE_CLOSED_MIND/Features/Enemy/Scripts/TutorialBoss/TutorialBossPanicPressure.cs)：焦りの段階と系統から追い込み方を決め、攻撃間隔・攻撃の選ばれやすさ・間合いに補正をかける。追い込みには最大時間と命中数の上限を設け、必ず息継ぎを挟む
5. テスト：[TutorialBossPanicPressureTests.cs](CLOSED_SPACE_CLOSED_MIND/Tests/EditMode/Features/Enemy/TutorialBoss/TutorialBossPanicPressureTests.cs)、[PanicSignalTests.cs](CLOSED_SPACE_CLOSED_MIND/Tests/EditMode/Features/Player/Panic/PanicSignalTests.cs)
 
### 3. お世話対象（化け物）のステートマシン（CaringFailures）
 
1. [CaringTargetStateMachine.cs](CaringFailures/Scripts/CaringTarget/StateMachine/CaringTargetStateMachine.cs)
2. [States/StillHuman](CaringFailures/Scripts/CaringTarget/States/StillHuman)：行動を1ステート1クラスに分けている
 
---
 
## 各フォルダについて
 
### CaringFailures
- `Scripts/`：ゲームのスクリプト全部
- `Docs/`：仕様書（CaringFailures仕様書、StillHuman仕様書、ドンナキーモチ仕様書）
- 使用技術：Unity 6000.4.5f1、C#、UniTask、DOTween
 
### SquareDeviant
- `Scripts/`：ゲームのスクリプト全部
- 使用技術：Unity 6000.3.10f1（URP）、C#、UniTask、DOTween、Input System
- 最初に作った作品です。入力と行動が同じクラスにあるなど、責務分離が不十分な箇所があります。この反省をCaringFailuresの設計に生かしました。
 
### CLOSED_SPACE_CLOSED_MIND
- チーム開発のうち、自分が書いたスクリプトだけを、元のフォルダ構成のまま載せています（パスはプロジェクトの `Assets/_Project/` からの相対パス）。
- 他のメンバーが書いたクラスを参照しているため、単体では動きません。
- 次のファイルには、他のメンバーによる修正が一部含まれています。
 
<details>
<summary>他メンバーの修正を一部含むファイル（35件）</summary>
 
- Features/Combat/Scripts/EnemyMeleeHitbox.cs
- Features/Combat/Scripts/PlayerMeleeHitbox.cs
- Features/Enemy/Scripts/EnemyBaseController.cs
- Features/Enemy/Scripts/EnemyStatus.cs
- Features/Enemy/Scripts/HakanageBoss/HakanageBossController.cs
- Features/Enemy/Scripts/HakanageBoss/HakanageBossLiquidProjectile.cs
- Features/Enemy/Scripts/HakanageBoss/HakanageBossPoisonArea.cs
- Features/Enemy/Scripts/HakanageBoss/States/HakanageBossDeathState.cs
- Features/Enemy/Scripts/HakanageBoss/States/HakanageBossNormalAttack1State.cs
- Features/Enemy/Scripts/HakanageBoss/States/HakanageBossNormalAttack2State.cs
- Features/Enemy/Scripts/HakanageBoss/States/HakanageBossSpecialAttackState.cs
- Features/Enemy/Scripts/KurageBoss/KurageBossController.cs
- Features/Enemy/Scripts/KurageBoss/KurageBossStabThrustEffect.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossController.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossCapturedState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossChaseState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossFlinchState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossGuardAdvanceState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossNormalAttack2State.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossNormalAttackState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossPatrolState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossSearchState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossSoundInvestigateState.cs
- Features/Enemy/Scripts/TutorialBoss/States/TutorialBossSpecialAttackState.cs
- Features/Player/Scripts/PlayerController.cs
- Features/Player/Scripts/PlayerDeathHandler.cs
- Features/Player/Scripts/PlayerEscapeHandler.cs
- Features/Player/Scripts/PlayerQuickFoodUser.cs
- Features/Player/Scripts/PlayerTargetManager.cs
- Features/Player/Scripts/Weapons/HammerStates.cs
- Features/Player/Scripts/Weapons/IResettableWeapon.cs
- Features/Playtest/Scripts/PlaytestLoadout.cs
- Features/Playtest/Scripts/PlaytestPrepGuide.cs
- Tests/EditMode/Features/Player/PlayerQuickFoodUserTests.cs
- UI/Common/Scripts/UIInputActionMap.cs
 
</details>
 
- 次の設定ファイル（9件）は、もとは自分がボスのクラス内に書いた設定値を、他のメンバーが共通化のために別ファイルへ切り出したものです。
 
<details>
<summary>他メンバーが切り出した設定ファイル（9件）</summary>
 
- Features/Enemy/Scripts/KurageBoss/KurageBossOrbitSettings.cs
- Features/Enemy/Scripts/KurageBoss/KurageBossStabSettings.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossEngagementSettings.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossGrabSettings.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossMovementSettings.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossNormalAttack2Settings.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossNormalAttackSettings.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossSightSettings.cs
- Features/Enemy/Scripts/TutorialBoss/TutorialBossSpecialAttackSettings.cs
 
</details>
