# CaringFailures のソースコード

化け物をお世話する3Dのサバイバルホラーのスクリプトです。個人開発で、約2か月半でβ版（一周プレイ可能）まで作りました。

- 作品紹介：[GitHub](https://github.com/Shuto0577/CaringFailures)
- プレイ動画：[YouTube](https://youtu.be/rKZcAX_y5iw)
- 3作品をまとめたソースコードの入口：[README](../README.md)

載せているのはスクリプトと一部の仕様書だけです。モデル・サウンド・外部アセットは含まないため、このフォルダだけではUnityで開いて動かすことはできません。

---

## まず見てほしいコード

### 1. 一人称の手の動き

本作は一人称で、飼育員のような生々しさを出したかったため、手が実際に物を掴んで追従し、ボタンにも実際に触れて押すように処理しています。テストプレイで動きへの不満は出ず、スムーズさとリアルさを両立できました。

設計は「司令塔が1つあり、左右の手がそれぞれ自分の状態を持つ」形です。

1. [PlayerHands.cs](Scripts/Player/Hands/PlayerHands.cs)：司令塔。拾う・置く・使う・触れる・読むといった要求を受け、一連の動作（Sequence）を1つずつ起動し、左右の手へ状態を渡す。毎フレーム、先にアイテムの姿勢を決めてから左右の手を更新する
2. [HandController.cs](Scripts/Hands/HandController.cs) と [IHandState.cs](Scripts/Hands/IHandState.cs)：片手ごとのステートマシン。今の状態が決めた追従先とweightをRigへ書き込む。左右は別々の状態を持てる（片手で持ったまま、もう片方で触れる等）
3. 手の状態：[Hands](Scripts/Hands)（`IdleHandState`、`ReachHandState`、`HoldGripHandState`）、[Player/Hands](Scripts/Player/Hands)（`TouchHandState`、`PageHandState`、`BareHandSurfaceState`）。持っている間は `HoldGripHandState` がアイテムの掴む位置（GripPoint）を掴み続け、アイテムが動けば手も付いていく
4. 一連の動作：`PickUpSequence`、`DropSequence`、`TouchSequence`（スイッチ等へ手を伸ばし、触れた時点で効果を出す）、`ThrustSequence`、`ReadingSequence`（[Player/Hands](Scripts/Player/Hands)）
5. 触れる位置の指定：[InteractTouchPoint.cs](Scripts/World/Interactable/InteractTouchPoint.cs)、掴む位置：[ItemGripPoints.cs](Scripts/World/Items/ItemGripPoints.cs)

### 2. お世話対象（化け物）のステートマシン

1. [CaringTargetStateMachine.cs](Scripts/CaringTarget/StateMachine/CaringTargetStateMachine.cs)
2. [States/StillHuman](Scripts/CaringTarget/States/StillHuman)：行動を1ステート1クラスに分けている

---

## フォルダ構成

- `Scripts/`：ゲームのスクリプト全部
- `Docs/`：仕様書（CaringFailures仕様書、StillHuman仕様書、ドンナキーモチ仕様書）
- 使用技術：Unity 6000.4.5f1、C#、UniTask、DOTween
