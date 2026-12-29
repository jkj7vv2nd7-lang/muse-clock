# MUSE Clock

デスクトップに置く、丸いアナログ時計です。**Windows・Mac・Linux** で動きます。

Windows が出始めのころに配られていた、キャラクター付きの丸時計へのオマージュとして作り直しました。文字盤には書き下ろしのキャラクターがいて、時報の時刻に絵柄がくるっと回って「ミュー」と鳴きます。

## ダウンロード（v1.1.0）

[リリースページ](https://github.com/jkj7vv2nd7-lang/muse-clock/releases/latest) から、お使いのOSに合うファイルを選んでください。

- **Windows**（10／11・64bit）：`MUSEClock-1.1.0-windows-x64.zip` を展開して `MUSEClock.exe` をダブルクリック
- **Mac（Appleシリコン M1以降）**：`MUSEClock-1.1.0-mac-arm64.dmg`
- **Mac（Intel）**：`MUSEClock-1.1.0-mac-x64.dmg`
  - dmg を開いて `MUSEClock.app` を「アプリケーション」フォルダへドラッグしてください
- **Linux**（x86_64）：`MUSEClock-1.1.0-linux-x64.tar.gz` を展開して `MUSEClock` を実行、または `MUSEClock-1.1.0-linux-amd64.deb` をインストール

インストール後はオフラインで使えます。設定は自分のPCの中だけに保存され、外部へ送信されません。

※ 初回だけ、警告画面が出ることがあります。個人が作ったソフトのため、発行元の署名がないことで出る画面です。

- Windows：「Windows によって PC が保護されました」→「詳細情報」→「実行」
- Mac：「開発元を確認できないため開けません」などが出たら、アプリを右クリック（control＋クリック）→「開く」→「開く」。それでも開けないときは、システム設定の「プライバシーとセキュリティ」で「このまま開く」を選んでください。ターミナルで `xattr -cr /Applications/MUSEClock.app` とする方法もあります
- Linux：起動しないときは `chmod +x MUSEClock` をお試しください

## できること

- 丸いアナログ時計（時針・分針・秒針）。秒針は滑らかに流れます。デジタルの時刻と日付・曜日も併記できます
- 文字盤にキャラクターのイラスト（書き下ろし）。表示のオン／オフもできます
- 時報：15分ごと／30分ごと／1時間ごとから間隔を選べます。文字盤の絵柄がくるっと1回転して音が鳴ります（針とデジタル表示は回りません）
- 時報の音：同梱の候補7種類、または自分の WAV（正時用・30分用を個別にも登録可能）
- 時刻の読み上げ：Windows は SAPI、Mac は say、Linux は spd-say／espeak 系（入っている場合）。音量調整・テスト再生つき、初期状態はオフ
- 枠のない透明な丸いウィンドウ。ドラッグで移動、マウスホイールで大きさ変更、ダブルクリックで設定画面
- 重なり順：最前面／通常／最下層／壁紙側（デスクトップ層）。最下層・壁紙側は Windows と Mac で使えます（Linux では通常表示になります）
- クリック透過（マウス操作を受け付けない表示）。Windows／Mac／Linux（X11）で使えます。復帰はタスクトレイ（Macはメニューバー）のアイコンから
- 透明度（30〜100％）の調整
- OS 起動時の自動起動（Windows はレジストリ、Mac は LaunchAgent、Linux は ~/.config/autostart）
- マルチモニター対応：モニターが外れて見えなくなったら、主画面の中央へ自動で戻ります
- 日本語の設定画面（別ウィンドウ）：変更はその場で反映され、自動で保存されます
- 背景の差し替え（PNG／JPG／WebP）と同梱パターン5種類
- 設定の書き出し・読み込み：別のPCや別のOSへ引っ越しできます。古い版の設定ファイルもそのまま読めます
- 二重起動の防止

## 設定ファイルについて

設定は次の場所に JSON で保存されます。

- Windows：`%APPDATA%\MUSEClock\settings.json`
- Mac：`~/Library/Application Support/MUSEClock/settings.json`
- Linux：`~/.config/MUSEClock/settings.json`

設定画面の「設定フォルダを開く」からも開けます。設定ファイルが壊れても初期設定で起動するように作ってあります。最初からやり直したいときは、設定画面の「初期設定に戻す」か、`settings.json` を削除してください。

## 開発について

- 言語・構成：C# + Avalonia UI + .NET 10
- 時計の計算（針の角度・表示文字列・時報の発動条件・配置計算）は描画から切り離した `MUSEClock.Core` にあり、自動テストを用意してあります

```
dotnet run --project tests/MUSEClock.Tests -c Release   # テスト
dotnet publish src/MUSEClock -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
dotnet publish src/MUSEClock -c Release -r osx-arm64 --self-contained true
dotnet publish src/MUSEClock -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

構成：

```
src/MUSEClock.Core/   時計エンジン・時報・配置計算と設定の読み書き（描画に依存しない部分）
src/MUSEClock/        Avalonia アプリ本体（丸い窓・文字盤の描画・メニュー・設定画面・OS連携）
tests/MUSEClock.Tests/ コアの自動テスト
docs/                 設計報告書と使い方メモ、リリースノート
```

不具合がありましたら、このリポジトリの Issues からお知らせください。
