# SquareDeviant のソースコード

パリィアクション（Sharp編）と、ブロック崩しを組み込んだ弾幕シューティング（Rifleist編）の2Dゲームのスクリプトです。個人開発で、企画・設計・イラスト・実装まで約1年かけて作りました。

- 作品紹介：[GitHub](https://github.com/Shuto0577/SquareDeviant)
- プレイ動画：[YouTube](https://youtu.be/XPA6sUci-JA)
- 3作品をまとめたソースコードの入口：[README](../README.md)

載せているのはスクリプトだけです。モデル・サウンド・外部アセットは含まないため、このフォルダだけではUnityで開いて動かすことはできません。

最初に作った作品です。入力と行動が同じクラスにあるなど、責務分離が不十分な箇所があります。この反省をCaringFailuresの設計に生かしました。

---

## フォルダ構成

- [Player/Sharp](Player/Sharp)：Sharp編のプレイヤー（パリィ・追撃）
- [Player/Rifleist](Player/Rifleist)：Rifleist編のプレイヤー
- [Enemies/S](Enemies/S)：Sharp編の敵。共通処理は [S_EnemyBaseController.cs](Enemies/S/S_EnemyBaseController.cs) に持たせ、各敵はこれを継承し、行動は [S_EnemyState.cs](Enemies/S/S_EnemyState.cs) を基にしたステートで管理
- [Enemies/R](Enemies/R)：Rifleist編（弾幕）の敵
- [Manager](Manager)：ゲーム全体の管理。弾やエフェクトを使い回す [ObjectPoolManager.cs](Manager/ObjectPoolManager.cs) など
- [IDamageable.cs](IDamageable.cs)：プレイヤーと敵に同じ方法でダメージを与えるためのインターフェース
- 使用技術：Unity 6000.3.10f1（URP）、C#、UniTask、DOTween、Input System
