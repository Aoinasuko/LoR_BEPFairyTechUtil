# B.E.P Fairy Tech Util

Library of Ruina 向けの統合MODです。modid は `bep.fairytechutil`、前提MODは Device Of Hermes です。

RuinaDuel（Workshop ID `3777948888`）を有効にすると、`BEPFTU.RuinaDuelPatch` が自動で読み込まれます。独立パッチの導入や「使用機能設定」での操作は不要です。対戦する双方で同じ版のUtilと有効な機能を揃えてください。

各機能の遊び方、XML設定、C# APIを日本語と英語で紹介しています。

[日本語のドキュメント](https://aoinasuko.github.io/LoR_BEPFairyTechUtil/?lang=ja) · [English documentation](https://aoinasuko.github.io/LoR_BEPFairyTechUtil/?lang=en)

- [機能説明・ゲーム内の操作](https://aoinasuko.github.io/LoR_BEPFairyTechUtil/?lang=ja#play-start)
- [ページ探索バトルの遊び方](https://aoinasuko.github.io/LoR_BEPFairyTechUtil/?lang=ja#play-exploration)
- [戦闘表象の位置調整ツール](https://aoinasuko.github.io/LoR_BEPFairyTechUtil/symbol-editor/index.html?lang=ja) · [Battle Symbol editor](https://aoinasuko.github.io/LoR_BEPFairyTechUtil/symbol-editor/index.html?lang=en)
- [導入・旧セーブの移行・使用機能設定](Package/README.ja.md)
- [戦闘録画とスクリーンショットの保存](Package/README.ja.md#戦闘録画)（既定はオフ）。接待のリザルトで録画を保存し、拡張メニューの「録画一覧」で再生できます。
- [近距離・遠距離・広域攻撃のアニメーション編集とC#出力](Package/README.ja.md#ダイス攻撃アニメーション編集)（既定はオフ）。飛び道具やノックバック、画像の追従・色・角度・[消え方](Package/README.ja.md#画像の消え方)、効果音のピッチを編集し、自分のMODに組み込めます。再生にUtilやDevice Of Hermesは不要です。
- [ページ探索バトルの生成設定](Modules/PageExplorationBattle/Assets/BEPFTU.PageExplorationBattle/README.ja.md)
- [カスタム接待ストーリーラインのXMLガイド](Modules/CustomReceptionLine/Assets/Examples/CustomReceptionLine/README.ja.md)
- [B.E.P Fairy Techの7接待を定義した例](Modules/CustomReceptionLine/Assets/Examples/CustomReceptionLine/StoryLines.xml)

## ビルド

Windows、.NET SDK、.NET Framework 4.8 の参照アセンブリ、ゲーム本体、Device Of Hermes のインストールが必要です。

```powershell
.\Build.ps1
# インストール先を指定する場合
.\Build.ps1 -GamePath 'D:\Game\SteamLibrary\steamapps\common\Library Of Ruina' -HermesPath 'D:\Game\SteamLibrary\steamapps\workshop\content\1256670\3689874580'
```

配布用フォルダとZIPを `dist` に生成します。配布物と設定の回帰テストを実行するには、ビルド後に次を実行します。

```powershell
dotnet run --project Build/Tests/PackageChecks.csproj -c Release
```

RuinaDuel を導入した環境では、配布版のビルド後に対戦連携のテストも実行できます。別の場所に導入した場合は `-p:DuelPath=...` で RuinaDuel のMODフォルダーを指定します。

```powershell
dotnet build Build/RuinaDuelTests -c Release -t:Check
```

<details>
<summary>「使用機能設定」アイコンの生成プロンプト</summary>

[FeatureSettings.png](Modules/ExtraMenu/Assets/ArtWork/FeatureSettings.png) は内蔵の画像生成ツールで生成し、ゲーム用に透過PNGの256×256ピクセルに縮小しました。

> Square game UI icon for a Library of Ruina mod's feature settings menu. A single crisp antique-gold gear enclosing a bold checkmark, accented by two small angular fairy wings. Limited ivory and brass palette with dark ink edges, symmetric Art Deco silhouette legible at 48px. Centered on genuine transparent background, no words, letters, border or watermark.

</details>
