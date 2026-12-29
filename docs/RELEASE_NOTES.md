# MUSE Clock v1.1.0

丸いデスクトップ時計「MUSE Clock」が、Windows に加えて **Mac と Linux でも動く**ようになりました。

## ダウンロード

- **Windows**（10／11・64bit）：`MUSEClock-1.1.0-windows-x64.zip` を展開して `MUSEClock.exe` をダブルクリック
- **Mac（Appleシリコン M1以降）**：`MUSEClock-1.1.0-mac-arm64.dmg`
- **Mac（Intel）**：`MUSEClock-1.1.0-mac-x64.dmg`
  - dmg を開いて `MUSEClock.app` を「アプリケーション」フォルダへドラッグしてください
- **Linux**（x86_64）：`MUSEClock-1.1.0-linux-x64.tar.gz` を展開して `MUSEClock` を実行、または `MUSEClock-1.1.0-linux-amd64.deb` をインストール

インストール後はオフラインで使えます。設定は自分のPCの中だけに保存され、外部へ送信されません。

## 初回起動時の警告について（署名なし）

個人が作ったソフトのため、発行元の署名がありません。初回だけ警告が出ることがあります。

- **Windows**：「Windows によって PC が保護されました」→「詳細情報」→「実行」
- **Mac**：「開発元を確認できないため開けません」などが出たら、アプリを右クリック（control＋クリック）→「開く」→「開く」。それでも開けないときは、システム設定の「プライバシーとセキュリティ」で「このまま開く」を選んでください。ターミナルで `xattr -cr /Applications/MUSEClock.app` とする方法もあります
- **Linux**：tar.gz 版は実行権限が付いています。起動しないときは `chmod +x MUSEClock` をお試しください

## v1.1.0 の変更点

- Mac（Appleシリコン／Intel）と Linux に対応。時報の音・時刻の読み上げ・自動起動・設定フォルダを開く、も各OSの仕組みで動きます
  - 読み上げ：Windows は SAPI、Mac は say、Linux は spd-say／espeak-ng／espeak（入っている場合）
  - 時報の音：Windows は PlaySound、Mac は afplay、Linux は paplay／pw-play／aplay／ffplay（入っている場合）
  - 自動起動：Windows はレジストリ、Mac は LaunchAgent、Linux は ~/.config/autostart
  - クリック透過：Windows／Mac／Linux（X11）で使えます。Wayland では使えません
  - 最下層・壁紙側：Windows と Mac で使えます。Linux では通常表示に切り替わります
- おすすめの追加機能
  - 時報の間隔を選べるように（15分ごと／30分ごと／1時間ごと）
  - 設定の書き出し・読み込み（別のPCや別のOSへ引っ越しできます）
  - 二重起動の防止
  - マウスホイールで大きさ変更、ダブルクリックで設定画面
  - 設定画面にバージョンとOSを表示
- コードの点検と修正（設定の互換性はそのままです。古い版の設定ファイルも読めます）

## 設定ファイルの場所

- Windows：`%APPDATA%\MUSEClock\settings.json`
- Mac：`~/Library/Application Support/MUSEClock/settings.json`
- Linux：`~/.config/MUSEClock/settings.json`

設定画面の「設定フォルダを開く」からも開けます。別のPCへ移すときは、設定画面の「設定を書き出す…」で書き出したファイルを、移行先で「設定を読み込む…」から読み込んでください。

不具合がありましたら、コメント欄や Issues からお知らせください。
