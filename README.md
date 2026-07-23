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

## 小学生でもできるインストール

1. GitHubの [Releases](https://github.com/TK-tqkoyakik/RunCat365-Codex/releases) を開きます。
2. いちばん新しいものを開き、`RunCat-Codex-windows-x64.zip` をダウンロードします。
3. ダウンロードしたZIPを右クリックして、「すべて展開」を押します。
4. 展開したフォルダーの中にある `RunCat-Codex-Setup.exe` をダブルクリックします。
5. 画面に出てきた「インストールする」を押します。
6. タスクバーに猫が出たら成功です。猫をクリックしてみてください。
7. Codexで1回会話を終えると、利用量が表示されます。

Windowsが「このアプリを実行しますか？」と聞いたら、ダウンロードした場所とファイル名を確認してから「実行」を押します。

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

デスクトップの「RunCat-Codex 再起動」は、ソースの更新を検知すると自動でRunCat365を発行してから起動します。手動で起動する場合は次です。

```powershell
.\dev-restart-runcat.ps1
```

GitHub Actionsは、`v1.0.0` のようなタグを付けてプッシュすると、Windows x64用ZIPを作り、Releaseに添付します。

## 注意

- Windows 10 19041以降、64bit版を対象にしています。
- これは公式のOpenAIアプリではありません。
- Codexの利用枠の表示は、Codexが出しているローカルログの内容に依存します。
