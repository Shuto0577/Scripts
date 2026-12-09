# 焦り度検知システム

プレイヤーの操作から「焦り」を検知し（プレイヤー側）、ボスがその焦り方に合わせて攻め方を変える（ボス側）仕組みのスクリプトです。

> プロジェクトからの抜粋のため、`PlayerController` や `EnemyBaseController` など、ここに含めていないクラスを参照しています。単体ではコンパイルできません。

[← CLOSED SPACE, CLOSED MIND のREADMEに戻る](../../README.md)

## 全体の流れ

```
毎フレーム
  PanicDetector が観測値を PanicContext にまとめる
      ↓
  8つの指標（PanicSignal の派生クラス）が、それぞれ焦りの兆候を判定してスコア（0〜1）を出す
      ↓
  PanicScoreCalculator が合算して、総合の焦り度と系統ごとの焦り度（0〜100）を出す
      ↓
  PanicLevelTracker が段階（平常 / 動揺 / 焦り）に変換する
      ↓
  TutorialBossPanicPressure が段階と系統から追い込み方を決め、ボスの各判断に補正値を掛ける
```

## プレイヤー側：焦りを見抜く

### まとめ役と土台

| ファイル | 役割 |
| --- | --- |
| [PanicDetector.cs](PanicDetector.cs) | まとめ役。毎フレームの観測値の収集、入力・被弾などの出来事の各指標への受け渡し、結果（焦り度・段階・系統）の公開だけを行い、判定や合算は他のクラスに任せる |
| [PanicSignal.cs](PanicSignal.cs) | 8つの指標の共通の親クラス。系統・表示名・スコア・重み・毎フレームの計測（`Tick`）を定義する |
| [PanicContext.cs](PanicContext.cs) | 1フレーム分の観測値（交戦中の敵との距離・向き、移動入力、速度、弓を構えているか など）。指標がプレイヤーや敵のコンポーネントを直接読まないよう、判定の根拠をここに集める |
| [PanicEngagementTracker.cs](PanicEngagementTracker.cs) | 計測の対象になる「交戦」を決める。一度交戦したら、交戦半径の中に気付いている敵がいる間は続ける。索敵範囲の外へ逃げた瞬間に交戦が切れると、逃避を測れないため |

### 8つの指標

重みは「その指標1つが満点のとき、焦り度をどこまで押し上げるか」です（値はコード上の初期値）。誤検知しやすい指標ほど低くしています。

| ファイル | 指標 | 系統 | 重み | 判定の内容 |
| --- | --- | --- | --- | --- |
| [FlightSignal.cs](FlightSignal.cs) | 逃避 | 逃げ腰 | 0.7 | 交戦中の敵から遠ざかり続けた時間。背を向けて離れるのを最も重く、敵を向いたまま下がるのは半分に数える。弓を構えたまま下がる「引き撃ち」と、敵の攻撃中・攻撃直後に離れるのは、普通の動きなので数えない |
| [TrapSignal.cs](TrapSignal.cs) | 空間喪失 | 逃げ腰 | 0.7 | 敵の近くで、移動入力をしても入力した方向へ進めない時間。壁や物に追い詰められた状態を拾う。敵の体へ押し当てているだけの状態は除く |
| [GuardSpamSignal.cs](GuardSpamSignal.cs) | スパム | 防御崩れ | 0.3 | 剣の防御ボタンを押し直した時、前の押下で何も防げていなければ「無駄な押下」として数える。攻撃に合わせた防御・パリィは数えない |
| [HitChainSignal.cs](HitChainSignal.cs) | 回避失敗 | 防御崩れ | 0.3 | 直近15秒に被弾で失ったHPの割合。1回分の被弾（約20%）は誰にでも起きるので、それを超えた分から数え、45%で満点。毒や掴まれている間の電撃など、避けようのない継続ダメージは数えない |
| [HealMashSignal.cs](HealMashSignal.cs) | 回復連打 | 防御崩れ | 0.45 | HPが満タンなのに回復のキーを押した回数。減ったHPを戻すための押下は、何回続けても数えない |
| [AimCancelSignal.cs](AimCancelSignal.cs) | 意思崩壊 | 迷い | 0.3 | 弓を構えたのに撃たず、自分で解いた回数 |
| [AimJitterSignal.cs](AimJitterSignal.cs) | ジッター | 迷い | 0.45 | 弓を構えている間の照準の揺れ。直近1秒の照準の向きを直線で近似し、そこからのずれの大きさで測る。動き回るボスを滑らかに追う操作は直線に乗るので、揺れとして数えない |
| [WeaponThrashSignal.cs](WeaponThrashSignal.cs) | 武器の空回し | 迷い | 0.45 | 武器を選び終えるまでの切替回数から、最短の回数を引いた「余分な切替」。遠い武器へ冷静に送る操作は数えない |

回避失敗以外の指標は、交戦中だけ計測します。気付かれていない隠密行動中に背を向けて移動したり、弓を構えて解いたりするのは焦りではないためです。

### 合算と段階

| ファイル | 役割 |
| --- | --- |
| [PanicScoreCalculator.cs](PanicScoreCalculator.cs) | 8つのスコアを合算する。式は「どれか1つでも当たっている確率」（soft-OR）：`焦り度 = 100 × (1 − Π(1 − 重み × スコア))`。複数の指標がそろうほど100に近づくが超えず、指標を増やしても式を直す必要がない。上がる時は速く、下がる時はゆっくり追従させる |
| [PanicLevelTracker.cs](PanicLevelTracker.cs) | 焦り度を段階に変換する。境目の前後で値が揺れても段階が毎フレーム切り替わらないよう、上がる時と下がる時の境目をずらしている（ヒステリシス）。下がる時だけ最低1.5秒は段階を保ち、焦りが一瞬途切れただけでボスが攻めを緩めないようにしている |
| [PanicLevel.cs](PanicLevel.cs) | 段階の定義（平常 / 動揺 / 焦り）。ボスは数値ではなく段階で判断する（数値のまま使うと判断が毎フレーム揺れるため） |
| [PanicCategory.cs](PanicCategory.cs) | 系統の定義（逃げ腰 / 防御崩れ / 迷い）。ボスが「何に焦っているか」に合わせて追い込み方を変えるための単位 |

## ボス側：焦りを突く

| ファイル | 役割 |
| --- | --- |
| [TutorialBossPanicPressure.cs](../../Enemy/TutorialBoss/TutorialBossPanicPressure.cs) | 段階と系統から「今どう追い込むか」を決め、攻撃間隔・攻撃の選ばれやすさ・間合い・追跡のしつこさに掛ける補正値を返す。MonoBehaviourではない通常のクラスで、時間は外から渡すため、テストから時間を進めて確かめられる |
| [TutorialBossPanicPressureSettings.cs](../../Enemy/TutorialBoss/TutorialBossPanicPressureSettings.cs) | 追い込みの設定値。系統ごとの攻め方と、歯止め（追い込みは最大8秒・2発まで、息継ぎ4秒、合図から最初の攻撃まで0.5秒）をInspectorで調整できる |
| [TutorialBossPressureProfile.cs](../../Enemy/TutorialBoss/TutorialBossPressureProfile.cs) | 系統1つ分の追い込み方。攻撃間隔の倍率、様子見を挟まず突っ込む確率、通常攻撃・鎌・触手それぞれの選ばれやすさ、間合いを詰めるか、見失ってから諦めるまでの時間、の7つの補正値を持つ |
| [TutorialBossPressureMode.cs](../../Enemy/TutorialBoss/TutorialBossPressureMode.cs) | 追い込みの状態（なし / 軽い追い込み / 追い込み中 / 息継ぎ） |

## 検証の仕組み

検知が本人の「焦った」と合っているかを確かめるため、メンバーに配る検証用ビルドを作りました。記録・録画・振り返りは、このビルドでだけ動きます。また、このビルドではボスの追い込みを止めています。検知の結果でボスが強くなると、その影響が検証の答えに混ざるためです。

- **記録**：[PanicSessionLogger.cs](PanicSessionLogger.cs) が各指標の値をCSVに記録する。何を測っているかを遊ぶ人に伝えないよう、記録中であることは画面に出さず、ファイル名にも「焦り度」などの言葉を使わない
- **録画**：[PanicFrameRecorder.cs](PanicFrameRecorder.cs) が戦闘中の画面を小さな連番画像で残す。縮小はGPUで行い、画像への変換と書き込みは別スレッドに任せ（[PanicFrameWriter.cs](PanicFrameWriter.cs)）、重い状態が続いたらコマを落とす（[PanicRecordingLoadGuard.cs](PanicRecordingLoadGuard.cs)）。録画でカクつくと、それ自体が遊ぶ人を焦らせて検証を歪めるため
- **振り返り**：1戦ごとに、選んだ場面の前後の録画を見せて「焦っていたか」を答えてもらう（[PanicFightReview.cs](PanicFightReview.cs)、[PanicReviewPanel.cs](PanicReviewPanel.cs)）。見せる場面は、指標が検知した場面と、無作為に選んだ基準の場面を半々にしている（[PanicReviewSelection.cs](PanicReviewSelection.cs)）。検知した場面とそうでない場面で、答えの割合を比べるため
- **ステージ**：遊び慣れて焦らなくなるのを避けるため、家具や柱の配置を毎回乱数で変える。どこからでもどこへでも行けるかを確かめてから置く（[PanicVerification](../../PanicVerification)）
- **集計**：届いたログを、エディターのメニューから場面ごとに区切り、遊んだ人の印と検知の判定を照らし合わせる（[Editor/Panic](../../Editor/Panic)）

## 試行錯誤で変えたところ

- **硬直の指標を消した**：最初は「攻撃が来ても何もしない」を硬直として数え、4つ目の系統にしていました。しかし5人にテストプレイしてもらったところ、一度も検知されませんでした。実況プレイをいくつか見ても、アクションゲームで焦った時は固まるより、がちゃがちゃと動きがちだと感じたため、指標ごと消しました。今は8つ目の指標として「回復連打」を入れています。
- **回避失敗**：以前は直近5秒の被弾回数で数えていましたが、TutorialBossは攻撃の間隔（約5.5秒）がその時間幅とほぼ同じで続けて数えにくく、クラゲの触手は本体と別々に動くので「攻撃1回」と結び付けられませんでした。失ったHPの割合で測る方式に変え、どのボスにも同じ形で使えるようにしました。
- **ジッター**：以前は照準の「行き過ぎては戻す」切り返しの回数で数えていましたが、測りたいのは回数ではなく照準の不安定さそのものなので、直線からのずれの大きさで測る方式に変えました。
- **スパム**：以前は、ボスの攻撃中の連打はパリィを狙った操作と区別できないとして数えず、何も来ていない時の連打だけを数えていました。今は「押し直した時に、前の押下で何も防げていなかったか」で数え、早すぎる押下も拾えるようにしています。
- **合算の式**：以前は各指標の平均を取っていましたが、指標の数を増やすたびに目盛りが変わってしまうため、soft-ORの式に変えました。

## テスト

- [PanicSignalTests.cs](../../Tests/Player/Panic/PanicSignalTests.cs)、[PanicScoreTests.cs](../../Tests/Player/Panic/PanicScoreTests.cs)：各指標の判定と、合算の式
- [PanicReviewTests.cs](../../Tests/Player/Panic/PanicReviewTests.cs)、[PanicRecordingLoadGuardTests.cs](../../Tests/Player/Panic/PanicRecordingLoadGuardTests.cs)：振り返りの場面選びと、録画のコマ落とし
- [TutorialBossPanicPressureTests.cs](../../Tests/Enemy/TutorialBoss/TutorialBossPanicPressureTests.cs)：ボスの追い込みの状態の移り変わり
