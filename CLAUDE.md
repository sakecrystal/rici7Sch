# CLAUDE.md

RoboHelp 形式のプリンタードライバーヘルプ (140 トピック) を ASP.NET Core Razor Pages (.NET 10) に移植した Web アプリ。
画面・トピック本文・目次・索引は日本語化済み。利用者向けの詳しい説明は [README.md](README.md) にある。

## コマンド

```bash
dotnet build rici7Sch.slnx                 # ビルド
cd rici7Sch && dotnet run                  # 起動 → http://localhost:5276
dotnet test rici7Sch.slnx                  # テスト (tests/rici7Sch.Tests, xUnit)
dotnet test rici7Sch.slnx --filter "FullyQualifiedName~SearchTests"   # 一部だけ
python3 -m unittest discover -s rici7Sch/tools/tests -v              # 変換ツールのテスト
python3 rici7Sch/tools/convert_help.py     # HelpSource/ から Pages/Topics・Data を再生成 (要 beautifulsoup4)
scripts/claude-sessions.sh stop-app        # ポート 5276 を掴んだまま残ったアプリを停止
```

- dll を直接起動するときは `ASPNETCORE_ENVIRONMENT=Development` が必要 (付けないと CSS / JS が空で返る)。
- 静的ファイルは指紋付き URL (`/js/ehlpdhtm.0x4tm3vzck.js`) で出力される。テストで URL を確かめるときはファイル名を完全一致で探さない。

## 構成

| 場所 | 役割 |
| --- | --- |
| `rici7Sch/Program.cs` | サービス登録、エラーページ、旧 URL `/HTMLFILE/*.htm` → `/Topics/*` のリダイレクト |
| `rici7Sch/Services/HelpCatalog.cs` | `Data/*.json` を読み込み、目次順・パンくず・前後トピック・被リンク・索引キーワードを提供 (シングルトン) |
| `rici7Sch/Services/HelpModels.cs` | `Data/*.json` のモデル (`TocNode`・`TopicInfo`・`KeywordEntry` など) |
| `rici7Sch/Services/HelpSearch.cs` | 全文検索 (全語一致、`"..."` でフレーズ、タイトル一致を優先) とスニペット。索引は HelpCatalog が起動時に 1 回作る |
| `rici7Sch/Services/SearchText.cs` | 検索用の正規化 (NFKC・小文字・カタカナ→ひらがな)。`Map` で元の文字位置に戻せる (強調表示は元の文字で行う) |
| `rici7Sch/Services/HelpSourceService.cs` | 元資産 `HelpSource/` の読み込み (Classic 表示の元 HTML、Resources ページの一覧) |
| `rici7Sch/Services/HelpSourceParsers.cs` | `.lng`・`.glo`・`.brs`・`eHelp.xml` のパーサー (失敗しても例外を投げず空を返す) |
| `rici7Sch/Pages/Topics/` | **自動生成**のトピック。`{ID}.cshtml` (本文) + `{ID}.cshtml.cs` (`TopicPageModel` を継承) |
| `rici7Sch/Pages/Topics/TopicPageModel.cs` | トピックの基底クラス (手書き)。パンくず・関連トピック・`?handler=Fragment` |
| `rici7Sch/Pages/Classic/` | 旧 WebHelp 形式のビューアー。元の HTML・CSS・`ehlpdhtm.js` をそのまま表示 |
| `rici7Sch/Data/` | **自動生成**の目次・索引・検索データ |
| `rici7Sch/HelpSource/` | 移植元の RoboHelp 資産と対訳辞書 `ja/*.json` |
| `rici7Sch/tools/` | 変換ツール (Python)。ビルド対象外 |
| `tests/rici7Sch.Tests/` | テスト。`Samples/Data/*.json` は `Data/` と同じ形式の小さなサンプル |
| `rici7Sch/tools/tests/` | 変換ツールのテスト (unittest。import 時に `HelpSource/` を読む) |
| `.github/workflows/test.yml` | CI: 変換ツールのテスト → 再生成して差分なしを確認 → ビルド → テスト |

データの流れ: `HelpSource/` → `tools/convert_help.py` → `Pages/Topics/` + `Data/*.json` → `HelpCatalog` → 各ページ。

## 守ること

- **生成ファイルを手で編集しない。** `Pages/Topics/` (`TopicPageModel.cs`・`_ViewStart.cshtml` を除く)・`Data/`・`wwwroot/images/help/`・`wwwroot/css/t3.gif` は変換ツールが上書きする。直すときは `tools/convert_help.py` か `HelpSource/ja/*.json` を変更して再生成する。
- 訳語の統一は `HelpSource/ja/00-terms.json`。再生成後に `tools/untranslated.json` が 0 件のままか確認する。
- トピック ID はパス付き (`RPCS/IDH_HOW_CREEP`) で、大文字小文字を区別しない (`StringComparer.OrdinalIgnoreCase`)。元データには大文字小文字だけ違う参照がある。
- CSS はカスケードレイヤーで重ねている (bootstrap → `mshtmlExp*.css` → `site.css`)。元の class 名 (`T2`・`Note`・`Term-*`) は消さない。
- `ehlpdhtm.js` は元のスクリプトなので改変しない。ドロップダウンのあるトピックだけで `site.js` より前に読み込む。
- コメント・ドキュメント・UI 文言は日本語で書く。
- C# の namespace はすべてブロック形式 (`namespace X { ... }`、中身は 4 スペース字下げ)。ファイルスコープ形式 (`namespace X;`) は使わない。生成されるトピックも同じ形式で出力する (`convert_help.py` の `write_page`)。`CodeStyleTests` が検査する。
- 変更したら README.md (日本語) も更新し、末尾の「更新履歴」に日付付きで 1 行足す。
- 変換ツールの出力は決定的。再実行して `git diff` が出たら、生成ファイルが手で編集されたか再生成忘れ (CI でも失敗する)。
- セキュリティヘッダーは `Program.cs` のミドルウェアで全応答に付ける。CSP は `ehlpdhtm.js`・インラインスクリプトが動かなくなるので付けていない。
- コード分析・コードスタイルの警告は 0 件を保つ (CI は `-warnaserror`)。`.editorconfig` で CA は既定のルールをカテゴリ単位で警告に上げ (Naming は除外)、IDE は既定が「提案」のルールだけを個別に警告にしている (`category-Style` は既定で非表示のルールまで有効になるので使わない)。`Directory.Build.props` の `EnforceCodeStyleInBuild` でビルドでも検査する。正規表現は `[GeneratedRegex]`、`.ToList()` はコレクション式 `[.. x]`、単純なコンストラクターはプライマリ コンストラクターで書く。
- 生成されるトピックのクラス名は大文字 (`IDH_DCOVERModel`)。ファイル名・トピック ID は元のまま (小文字のものもある)。
- 変更後は `dotnet test rici7Sch.slnx` を通す。`GeneratedTopicsTests` は生成された 140 件の PageModel と `Data/topics.json`・本文の食い違いを検出する。
