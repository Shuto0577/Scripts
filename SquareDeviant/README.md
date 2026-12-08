# SquareDeviant のソースコード
 
2Dアクション＋弾幕シューティング「SquareDeviant」のスクリプトです。設計の考え方や反省点は、紹介用のREADMEにまとめています。
 
- 作品紹介（設計・反省点）：[GitHub](https://github.com/Shuto0577/SquareDeviant)
- プレイ動画：[YouTube](https://youtu.be/XPA6sUci-JA)
- 3作品をまとめたソースコードの入口：[README](../README.md)
 
スクリプトだけを載せているため、このフォルダだけではUnityで開いて動かすことはできません。
 
---
 
## 読む順番
 
### 1. ボス「Commando」のAI（ステートマシン）
 
1. [CommandoController.cs](Enemies/S/Commando/CommandoController.cs)：Commando本体。敵の共通処理は [S_EnemyBaseController.cs](Enemies/S/S_EnemyBaseController.cs) に持たせ、それを継承している
2. [CommandoStates.cs](Enemies/S/Commando/CommandoStates.cs)：Commandoの全ステート（本作の敵はすべて、ステートを1ファイルにまとめる形です）
   - [CommandoObserveState](Enemies/S/Commando/CommandoStates.cs#L44-L162)：様子見。ここで次の行動を選ぶ。**まずここを見てください**
   - [CommandoRangedState](Enemies/S/Commando/CommandoStates.cs#L292-L487)：射撃
   - [CommandoArtilleryState](Enemies/S/Commando/CommandoStates.cs#L512-L583)：砲撃（UniTaskで待ち時間を挟む）
   - [CommandoUltimateState](Enemies/S/Commando/CommandoStates.cs#L786-L1067)：必殺技
 
### 2. UniTaskとDOTweenによるUI演出
 
- [StageIntroController.cs](UI/Battle/StageIntroController.cs)：ステージ開始時の演出（`PlayIntroSequenceAsync`）
- [ResultController.cs](UI/Battle/ResultController.cs)：リザルト画面（`ShowResultSequenceAsync`）
 
---
 
## フォルダ構成
 
- [Player/Sharp](Player/Sharp)：Sharp編のプレイヤー
- [Player/Rifleist](Player/Rifleist)：Rifleist編のプレイヤー
- [Enemies/S](Enemies/S)：Sharp編の敵
- [Enemies/R](Enemies/R)：Rifleist編（弾幕）の敵
- [Manager](Manager)：ゲーム全体の管理（ObjectPoolなど）
- [UI](UI)：UI
- [IDamageable.cs](IDamageable.cs)：ダメージを受けるオブジェクトのインターフェース
