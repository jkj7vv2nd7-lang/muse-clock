# MUSE Clock

デスクトップに置く、丸いアナログ時計です。

Windows が出始めのころに配られていた、キャラクター付きの丸時計へのオマージュとして作り直しています。今回は「基本時計」の版（v0.1）で、キャラクターの絵と、正時・30分に「ミュー」と鳴く時報の演出は次の版で入る予定です。

## ダウンロード

- **[MUSEClock.exe を直接ダウンロード（v0.1）](https://github.com/jkj7vv2nd7-lang/muse-clock/releases/download/v0.1/MUSEClock.exe)**
- 他の版は[リリースページ](https://github.com/jkj7vv2nd7-lang/muse-clock/releases) からどうぞ。
- Windows 10 / 11（64bit）用です。インストールは不要で、EXE をダブルクリックするだけで起動します（必要な部品は全部 EXE の中に入っています）。

※ 初回だけ、Windows の青い保護画面（「Windows によって PC が保護されました」）が出ることがあります。そのときは「詳細情報」→「実行」で進めてください。個人が作ったソフトのため、発行元の署名がないことで出る画面です。

## できること（v0.1）

- 丸いアナログ時計（時針・分針・秒針）。秒針は1秒ごとにカチッと進むのではなく、滑らかに流れます
- デジタルの時刻と、日付・曜日の併記
- 枠のない透明な丸いウィンドウ。左ドラッグで好きな場所へ移動できます
- 右クリックメニュー
  - 常に最前面の切替
  - 表示モード：アナログ＋デジタル ／ アナログのみ ／ デジタルのみ
  - 大きさ：小（240）／ 中（320）／ 大（420）
  - 終了
- 設定（位置・大きさ・最前面・表示モード）は自動で保存され、次回起動で復元されます

## 設定ファイルについて

設定は次の場所に JSON で保存されます。

```
%APPDATA%\MUSEClock\settings.json
```

エクスプローラーのアドレス欄に `%APPDATA%\MUSEClock` と入力すると、そのフォルダが開きます。設定ファイルが壊れても初期設定で起動するように作ってあります。最初からやり直したいときは `settings.json` を削除してください。時計が画面の外に行ってしまったときも、この方法で中央に戻ります。

## 開発について

- 言語・構成：C# + Avalonia UI + .NET 10
- 時計の計算（針の角度・表示文字列）は描画から切り離した `MUSEClock.Core` にあり、自動テストを用意してあります

```
dotnet run --project tests/MUSEClock.Tests -c Release   # テスト
dotnet publish src/MUSEClock -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

構成：

```
src/MUSEClock.Core/   時計エンジンと設定の読み書き（描画に依存しない部分）
src/MUSEClock/        Avalonia アプリ本体（丸い窓・文字盤の描画・メニュー）
tests/MUSEClock.Tests/ コアの自動テスト
docs/                 設計報告書と使い方メモ
```

## これから入るもの（予定）

- 背景のキャラクターの絵（自分の画像にも差し替え可能に）
- 正時と30分に絵が回って「ミュー」と鳴く時報
- 最背面（壁紙側）表示、クリック透過、自動起動 など

不具合がありましたら、このリポジトリの Issues からお知らせください。
