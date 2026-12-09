# ソースコード（ポートフォリオ用）

ゲームプログラマ志望の大学生（28卒）のソースコードです。3作品のスクリプトを、作品ごとにフォルダで分けて載せています。

- 載せているのはスクリプト（と一部の仕様書）だけです。モデル・サウンド・外部アセットは含まないため、このリポジトリだけではUnityで開いて動かすことはできません。
- 開発用のリポジトリは別にあり、そちらは非公開です。
- 生成AIの利用については、各作品の紹介README（下の表の「作品紹介」）に書いています。

| 作品 | 内容 | ソースコード（このリポジトリ内のフォルダ） | 作品紹介（README） | プレイ動画 |
|---|---|---|---|---|
| CaringFailures | 化け物をお世話する3Dのサバイバルホラー。個人開発（約2か月半でβ版） | [CaringFailures/](./CaringFailures) | [GitHub](https://github.com/Shuto0577/CaringFailures) | [YouTube](https://youtu.be/rKZcAX_y5iw) |
| SquareDeviant | パリィアクションと弾幕シューティングの2Dゲーム。個人開発（約1年） | [SquareDeviant/](./SquareDeviant) | [GitHub](https://github.com/Shuto0577/SquareDeviant) | [YouTube](https://youtu.be/XPA6sUci-JA) |
| CLOSED SPACE, CLOSED MIND | 大学のプロジェクト学習で作っている3Dアクション。15人のチーム開発のうち、自分が書いたスクリプトだけ | [CLOSED_SPACE_CLOSED_MIND/](./CLOSED_SPACE_CLOSED_MIND) | [GitHub](https://github.com/Shuto0577/TeamDev_3DAction_Game) | [YouTube](https://youtu.be/rMBgxXeTPgk) |

---

## まず見てほしいコード

### 1. 一人称の手の動き（CaringFailures）

本作は一人称で、飼育員のような生々しさを出したかったため、手が実際に物を掴んで追従し、ボタンにも実際に触れて押すように処理しています。テストプレイで動きへの不満は出ず、スムーズさとリアルさを両立できました。

設計は「司令塔が1つあり、左右の手がそれぞれ自分の状態を持つ」形です。

1. [PlayerHands.cs](CaringFailures/Scripts/Player/Hands/PlayerHands.cs)：司令塔。拾う・置く・使う・触れる・読むといった要求を受け、一連の動作（Sequence）を1つずつ起動し、左右の手へ状態を渡す。毎フレーム、先にアイテムの姿勢を決めてから左右の手を更新する
2. [HandController.cs](CaringFailures/Scripts/Hands/HandController.cs) と [IHandState.cs](CaringFailures/Scripts/Hands/IHandState.cs)：片手ごとのステートマシン。今の状態が決めた追従先とweightをRigへ書き込む。左右は別々の状態を持てる（片手で持ったまま、もう片方で触れる等）
3. 手の状態：[Hands](CaringFailures/Scripts/Hands)（`IdleHandState`、`ReachHandState`、`HoldGripHandState`）、[Player/Hands](CaringFailures/Scripts/Player/Hands)（`TouchHandState`、`PageHandState`、`BareHandSurfaceState`）。持っている間は `HoldGripHandState` がアイテムの掴む位置（GripPoint）を掴み続け、アイテムが動けば手も付いていく
4. 一連の動作：`PickUpSequence`、`DropSequence`、`TouchSequence`（スイッチ等へ手を伸ばし、触れた時点で効果を出す）、`ThrustSequence`、`ReadingSequence`（[Player/Hands](CaringFailures/Scripts/Player/Hands)）
5. 触れる位置の指定：[InteractTouchPoint.cs](CaringFailures/Scripts/World/Interactable/InteractTouchPoint.cs)、掴む位置：[ItemGripPoints.cs](CaringFailures/Scripts/World/Items/ItemGripPoints.cs)

### 2. 焦り度の検知と、ボスの追い込み（CLOSED SPACE, CLOSED MIND）

プレイヤーの行動から焦りを検知し、ボスの攻め方を変える仕組みです。

1. [PanicDetector.cs](CLOSED_SPACE_CLOSED_MIND/Player/Panic/PanicDetector.cs)：毎フレームの観測値をまとめ、各指標に渡して、焦り度（0〜100）を公開する
2. [PanicSignal.cs](CLOSED_SPACE_CLOSED_MIND/Player/Panic/PanicSignal.cs) と8つの指標（`FlightSignal`、`GuardSpamSignal`、`AimJitterSignal`、`TrapSignal`、`AimCancelSignal`、`HitChainSignal`、`WeaponThrashSignal`、`HealMashSignal`）：1指標1クラスで判定する
3. [PanicScoreCalculator.cs](CLOSED_SPACE_CLOSED_MIND/Player/Panic/PanicScoreCalculator.cs)：各指標を合算する
4. [TutorialBossPanicPressure.cs](CLOSED_SPACE_CLOSED_MIND/Enemy/TutorialBoss/TutorialBossPanicPressure.cs)：焦りの段階と系統から追い込み方を決め、攻撃間隔・攻撃の選ばれやすさ・間合いに補正をかける。追い込みには最大時間と命中数の上限を設け、必ず息継ぎを挟む
5. テスト：[TutorialBossPanicPressureTests.cs](CLOSED_SPACE_CLOSED_MIND/Tests/Enemy/TutorialBoss/TutorialBossPanicPressureTests.cs)、[PanicSignalTests.cs](CLOSED_SPACE_CLOSED_MIND/Tests/Player/Panic/PanicSignalTests.cs)

### 3. お世話対象（化け物）のステートマシン（CaringFailures）

1. [CaringTargetStateMachine.cs](CaringFailures/Scripts/CaringTarget/StateMachine/CaringTargetStateMachine.cs)
2. [States/StillHuman](CaringFailures/Scripts/CaringTarget/States/StillHuman)：行動を1ステート1クラスに分けている

### 4. ボス「Commando」とUniTaskによる非同期処理（SquareDeviant）

近接攻撃・射撃・特殊攻撃・必殺技を持つ、SquareDeviantで最も複雑な敵です。待ち時間を挟む攻撃の流れは、Coroutineの代わりにUniTaskで書いています。

1. [CommandoController.cs](SquareDeviant/Enemies/S/Commando/CommandoController.cs)：敵の共通処理を持つ [S_EnemyBaseController.cs](SquareDeviant/Enemies/S/S_EnemyBaseController.cs) を継承している
2. [CommandoStates.cs](SquareDeviant/Enemies/S/Commando/CommandoStates.cs)：行動を状態ごとのクラスに分け、様子見の状態で距離・フェーズ・特殊技の使用可否から次の行動を選ぶ

---

## 各フォルダについて

### CaringFailures
- `Scripts/`：ゲームのスクリプト全部
- `Docs/`：仕様書（CaringFailures仕様書、StillHuman仕様書、ドンナキーモチ仕様書）
- 使用技術：Unity 6000.4.5f1、C#、UniTask、DOTween

### SquareDeviant
- ゲームのスクリプト全部（フォルダ直下）
- 使用技術：Unity 6000.3.10f1（URP）、C#、UniTask、DOTween、Input System
- Unityで最初に作ったゲームです。入力と行動が同じクラスにあるなど、責務分離が不十分な箇所があります。この反省をCaringFailuresの設計に生かしました。

### CLOSED_SPACE_CLOSED_MIND
- チーム開発のうち、自分が書いたスクリプトだけを載せています。読みやすいよう、元のプロジェクトの `Features/〇〇/Scripts/` のような階層は省いています。
- 他のメンバーが書いたクラスを参照しているため、単体では動きません。
- 次のファイルには、他のメンバーによる修正が一部含まれています。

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

- 次の設定ファイル（9件）は、もとは自分がボスのクラス内に書いた設定値を、他のメンバーが共通化のために別ファイルへ切り出したものです。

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
