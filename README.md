# RunCat-Codex for Windows

RunCatの猫が、Windowsのタスクバーで走りながらCodexの利用量を教えてくれるModです。

## まずこれだけ読めばOK

### できること

- Codexのモデル名を表示
- 今開いている会話のContext使用率を表示
- 5時間・7日間の利用枠を表示
- Caps Lockキーで、ふたを閉じたときの動作（スリープ／何もしない）を切り替え
- CPU、メモリ、温度など、普通のRunCatの情報も表示
- ダッシュボードの拡大率変更に対応し、長い内容は折り返し・スクロールで確認可能
- 猫をクリックすると、情報カードを表示
- 見えなくなったときは、デスクトップの「RunCat-Codex 再起動」をクリック

利用量はパソコンの中だけで読み取ります。外部のサーバーへ利用量を送る機能はありません。

ふた閉じ動作は「設定」→「Caps Lockでふた閉じ動作を切り替え」からも変更できます。アプリが起動している間、Caps Lockキー本来の大文字入力は無効になります。この機能は常時ポーリングせず、キー入力時または設定メニュー表示時だけWindowsの電源設定を読み書きします。

三本線の表示設定では、Caps Lockで切り替える対象を「電源接続時」と「バッテリー使用時」に分けてオン／オフできます。両方をオフにすると、Caps Lockは通常の大文字入力に戻ります。

## ノートPC版（Notebook Edition）

このModは、ノートPCで使うことを想定した版としても配布できます。ノートPC版では、Caps Lockで「ふたを閉じたとき」のWindows設定を切り替えられます。電源接続時とバッテリー使用時を別々に対象にでき、現在の設定は3本線メニューで確認できます。

GitHubのReleasesでは、ノートPC版は `RunCat-Codex-Notebook-windows-x64.zip` として配布します。通常版の `RunCat-Codex-windows-x64.zip` とは別のプレリリースです。ノートPC版を使う場合は、名前に `Notebook` が入っているZIPを選んでください。

Windowsが「ふたを閉じたとき」の設定を提供していない機種では、Caps Lockを押しても設定は変わりません。その場合でも、通常のRunCat機能は利用できます。

## 小学生でもできるインストール

1. GitHubの [Releases](https://github.com/TK-tqkoyakik/RunCat365-Codex/releases) を開きます。
2. いちばん新しいものを開き、`RunCat-Codex-windows-x64.zip` をダウンロードします。
3. ダウンロードしたZIPを右クリックして、「すべて展開」を押します。
4. 展開したフォルダーの中にある `RunCat-Codex-Setup.exe` をダブルクリックします。
5. 画面に出てきた「インストールする」を押します。
6. タスクバーに猫が出たら成功です。猫をクリックしてみてください。
7. Codexで1回会話を終えると、利用量が表示されます。

Windowsが「このアプリを実行しますか？」と聞いたら、ダウンロードした場所とファイル名を確認してから「実行」を押します。

## 以前のバージョンからアップデートする場合

アンインストールは必要ありません。新しいセットアップを実行すると、既存のRunCat-Codexを止めて、本体・再起動用ファイル・ショートカットを新しいものに上書きします。

1. RunCat-Codexを終了できる場合は、先に終了します。
2. [Releases](https://github.com/TK-tqkoyakik/RunCat365-Codex/releases)から最新のZIPをダウンロードします。
3. ZIPを展開し、中の`RunCat-Codex-Setup.exe`を実行します。
4. 「インストールする」を押します。以前と同じ場所（`%LOCALAPPDATA%\RunCat-Codex`）に更新されます。
5. タスクバーに猫が表示されたら、猫をクリックして動作を確認します。
6. 表示設定はバージョン更新で初期化される場合があります。3本線メニューの設定から、拡大率・表示項目・AIプロバイダーを確認してください。
7. 猫が見えない場合は、デスクトップの`RunCat-Codex 再起動`を押してください。

Codexの`hooks.json`は上書き前にバックアップされ、既に登録済みのRunCat-Codex用フックは重複登録されません。更新後もCodexの利用量が表示されない場合は、Codexを再起動してからもう一度会話を終了してください。

## 使い方

1. Codexを使います。
2. 猫を左クリックします。
3. `Model`、`Context`、`5h`、`7d` を見ます。
4. 表示が古いときは、情報カードの更新ボタンを押します。
5. 猫が見えないときは、デスクトップの `RunCat-Codex 再起動` を押します。

## 表示の意味

| 表示 | 意味 |
| --- | --- |
| Model | 今使っているCodexのモデル |
| Context | 今の会話が、モデルの会話メモリをどれくらい使っているか |
| 5h | 5時間の利用枠の使用量 |
| 7d | 7日間の利用枠の使用量 |

## 元になったRunCat・Mac版・作者

このModは、次のプロジェクトを参考にしています。名前とURLを分けて記載します。

- 元のWindows版：**RunCat 365** — [runcat-dev/RunCat365](https://github.com/runcat-dev/RunCat365)
- Mac版（このModと同じくカスタムメトリクスを表示できる版）：**RunCat Neo** — [runcat-dev/RunCatNeo](https://github.com/runcat-dev/RunCatNeo)
- 元になった初期のMac版：**Menubar RunCat** — [Kyome22/menubar_runcat](https://github.com/Kyome22/menubar_runcat)
- 作者：**Takuto NAKAMURA (Kyome / Kyome22)** — [Kyome22](https://github.com/Kyome22)
- このMod：**RunCat-Codex for Windows** — [TK-tqkoyakik/RunCat365-Codex](https://github.com/TK-tqkoyakik/RunCat365-Codex)

元プロジェクトのライセンスはApache License 2.0です。詳しくは [LICENSE](./LICENSE) を読んでください。

## Codexとのつなぎ方

インストーラーは、CodexのStopフックに `runcat-codex-hook.ps1` を追加します。Codexのターンが終わると、次のファイルが更新されます。

`%USERPROFILE%\.codex\runcat-usage.json`

既に `hooks.json` がある場合は、変更前にバックアップを作ります。Codexがまだ入っていないパソコンでは、RunCat本体だけ先に使えます。

## 開発者向け

```powershell
dotnet build RunCat365/RunCat365.csproj
dotnet publish RunCat365/RunCat365.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
dotnet publish Installer/RunCatCodexInstaller.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

デスクトップの「RunCat-Codex 再起動」は、ソースが更新されていればReleaseビルドを行い、`dotnet`経由でRunCat365を起動します。Windowsの開発用アプリ制御ポリシーで未署名の発行EXEがブロックされる環境にも対応しています。手動で起動する場合は次です。

```powershell
.\dev-restart-runcat.ps1
```

GitHub Actionsは、`v1.0.0` のようなタグを付けてプッシュすると通常版のWindows x64用ZIPを作り、Releaseに添付します。`notebook-v3.6.1` のように `notebook-` から始まるタグを付けると、`RunCat-Codex-Notebook-windows-x64.zip` をプレリリースとして作ります。

## 注意

- Windows 10 19041以降、64bit版を対象にしています。
- これは公式のOpenAIアプリではありません。
- Codexの利用枠の表示は、Codexが出しているローカルログの内容に依存します。
