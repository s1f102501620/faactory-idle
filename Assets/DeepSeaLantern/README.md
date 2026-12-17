# 深海ランタン（Unity版）

ブラウザ版「深海ランタン」を Unity / C# に移したものです。
生き物12種、強化141個、潜航と真珠、深淵の記憶、試練6つ、依頼、図鑑、還流と星座、実績105個、留守中の進み、セーブまで入っています。

## 動かし方

1. Unity Hub で新しいプロジェクトを作る（Unity 2022.3 LTS か Unity 6、テンプレートは「2D」か「3D」のどちらでも可）
2. この `DeepSeaLantern` フォルダを、プロジェクトの `Assets` フォルダの中へコピーする
3. どのシーンでもよいので開いて、再生ボタンを押す

シーンに何も置く必要はありません。再生すると画面・カメラ・EventSystem・音がすべてコードで作られます。

## 必要なもの

- Unity 2022.3 LTS 以降（2021.2 以降なら動くはず）
- 追加パッケージは不要（uGUI だけを使用。TextMeshPro は使っていません）
- 入力は旧 Input Manager と新 Input System のどちらでも動きます
- 日本語の表示に Windows の「Yu Gothic UI」か「メイリオ」を使います（Mac はヒラギノ）

## 操作

- ランタンをクリック（または Space）で光を集める。金色の魚はクリックでつかまえる
- 数字キー 1〜0、-、= で上から順に生き物を迎える
- B で強化をまとめ買い、Tab / Shift+Tab でタブ切り替え、M で音のオン・オフ
- F1 で遊び方、F11 でフルスクリーン切り替え、Esc でダイアログを閉じる

## セーブ

- `Application.persistentDataPath/deep-sea-lantern-save.json` に15秒ごとと終了時に自動保存（設定タブの「保存先を開く」でフォルダを開ける）
- ひとつ前のセーブを `.bak` に残す。セーブが壊れていたら `.bak` から再開し、壊れたファイルは `*.corrupt-日時` として残す
- 「ほかのウィンドウを見ているときは音を消す」だけは `PlayerPrefs` に保存（書き出し文字列はブラウザ版と同じまま）
- 設定タブの「書き出す」で出る文字列はブラウザ版と同じ形式です。ブラウザ版で書き出した文字列を「読み込み」に貼ると続きから遊べます

## ファイル

- `Scripts/Core/` … ゲームの計算（UnityEngine を使わない純粋な C#）
- `Scripts/Unity/GameController.cs` … 起動・画面・ゲームの流れ
- `Scripts/Unity/SeaScene.cs` … 海の場面（生き物・ランタン・光魚・粒）
- `Scripts/Unity/ProcArt.cs` … 絵をコードで描く
- `Scripts/Unity/Sfx.cs` … 効果音と環境音をコードで作る
- `Scripts/Unity/UIKit.cs` … UI 部品
- `Resources/DeepSeaLanternUIAdditive.shader` … 光を足し算で重ねる UI シェーダー
- `Tests/Editor/` … 計算部分のテスト（Window > General > Test Runner の EditMode で実行）

## 確かめたこと・まだのこと

- 計算部分は .NET で動かし、ブラウザ版と同じ数（強化141・実績105・記憶22）、セーブの往復、数の表記を確認済み
- Unity 6000.5.5f1 でコンパイル（警告なし）、EditMode テスト 14 件、再生しての動作確認（クリック・購入・全タブ・潜航・光魚・保存）まで確認済み
- 光の重ね合わせ（加算合成）は `Resources` のシェーダーで行う。使えない環境では自動でふつうの半透明に戻ります
