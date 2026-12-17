# 深海ランタン（Unity版）

ブラウザ版「深海ランタン」を Unity / C# に移したものです。
生き物12種、強化141個、潜航と真珠、深淵の記憶、試練6つ、依頼、図鑑、還流と星座、実績105個、留守中の進み、セーブまで入っています。

## ドパ要素（コンボ・大発光・レア個体・遺物ドラフト）

- **コンボと会心**：1.2秒以内に続けて触れるとコンボが伸び、クリックの光が最大 ×3（遺物で上限が伸びる）。音もコンボに合わせて五音音階で上がっていく。4%の確率で会心（×10）。25・50・100… の節目でファンファーレ。
- **深海の大発光（フィーバー）**：触れたり待ったりするとゲージがたまり、満タンで20秒間、光/秒もクリックも ×5。曲が始まり（ローパスが開いていく）、画面に光の嵐、ブルームと色収差が強まる。
- **臨時イベント**：4〜9分ごとにランダムで「大潮（臨時の大発光）」「光魚の群れ」「レア個体の大移動」「流れ星」。
- **レア個体**：光輪をまとった生き物がときどき泳いでくる。コモン62%・レア27%・激レア9%・幻2%。光輪の色が珍しさのしるし。幻をつかまえると大発光が始まる。
- **遺物ドラフト（ローグライク）**：この潜航で集めた光が 300・3万・300万… の節目に届くと、遺物を3つから1つ選べる（全31種・コモン〜伝説・重ねがけあり・引き直し1回）。潜航すると手放すので、毎回ちがう組み合わせで潜れる。遺物図鑑と記録は残る。
- 数値は `Scripts/Core/Rogue.cs` の上の方の定数（`FEVER_MS`・`DRAFT_AT`・遺物の一覧など）で調整できる。

## URP・Cinemachine・Timeline・シーン・プレハブ・Animator

メニュー **深海ランタン > URP・Cinemachine・Timeline をセットアップ** を一度実行すると、次のものが本物の Unity の資産として作られ、`Scenes/DeepSea.unity` が開きます（はじめてプロジェクトを開いたときにも一度だけ聞かれます）。中身は `Editor/DeepSeaLanternSetup.cs` が Unity の API で組み立てています。

- **URP**：`Settings/DeepSeaLantern_URP.asset` とレンダラーを作り、Graphics と全部の Quality に設定する
- **Volume**（`Settings/DSL_*.asset`）：ふだん（Bloom・Vignette・Film Grain・Color Adjustments）、大発光（Bloom 強め・彩度・Lens Distortion・Chromatic Aberration）、会心の一瞬（色ずれ・ゆがみ）、フラッシュ。重み（weight）をコードと Timeline から動かす
- **Cinemachine**：カメラ4台（ふだん・大発光・寄り・潜航）と Brain。大発光のあいだは寄って少し傾いたカメラに切りかわり、会心や大発光は **Impulse** でゆれる。場面の Canvas は世界に置いているので（`WorldCanvasFit.cs`）、寄り・傾き・ゆれがそのまま見える
- **Timeline**（`Timeline/*.playable`）
  - 大発光の始まり：一瞬ぐっと寄るカメラ（Cinemachine Track ＋ Animation Track で Lens を動かす）、光の山（自作トラック）、2拍目の「ドン」（Signal）
  - 潜航：カメラが傾きながら沈んで暗くなり、0.9秒で場面が入れかわって、上から光の中へ戻ってくる
  - **自作トラック「深海の演出」**（`DslFxTrack.cs` / `DslFxClip.cs`）：クリップを置くとそのあいだブルーム・フラッシュ・色ずれ・明るさを足す。Ease In / Out がそのまま強さの山になる
- **プレハブと Animator**：遺物カードは `Resources/DeepSeaLanternRelicCard.prefab`（`RelicCardView.cs`）。`Animation/RelicCard.controller` の Appear → Idle（ゆらぐ）、選んだら Picked（光って消える）、ほかは Dismissed（沈む）
- すでにある資産は上書きしません（Inspector で調整した値が残る）。シーンだけは **深海ランタン > シーンを作り直す** で作り直せます
- セットアップしていないシーンで再生したときは、これまでどおりコードだけで組み立て、Built-in の自前ポストプロセス（下）を使います

## Unity の機能で入れた演出（セットアップなしでも動くもの）

- **ポストプロセス**（`PostFx.cs` + `Resources/DeepSeaLanternPostFx.shader`）：Built-in パイプラインの `OnRenderImage` で、ブルーム・画面のゆれ・色収差・彩度・フラッシュ。海の場面を描く Canvas を Screen Space - Camera にして、右のパネルや通知は Overlay の Canvas に分けたので、文字の多いパネルはにじまない。
- **ParticleSystem**（`FxParticles.cs`）：大発光の光の嵐（Noise・Velocity over Lifetime）、会心やレア個体の火花（Trails・Limit Velocity）、泡、流れ星。加算合成のシェーダーは `Resources` にある。
- **オーディオフィルター**（`Sfx.Dopa.cs`）：大発光の曲に AudioLowPassFilter（始まりでフィルターが開く）、ファンファーレに AudioReverbFilter（Cave）と AudioEchoFilter。
- **UI の動き**：遺物カードの easeOutBack での登場とホバーの拡大、数字の弾み、見出しのアニメーション、スマホでは振動。
- 設定タブで「光のにじみ（ブルーム）」と「画面のゆれと色のずれ」を切れる（`PlayerPrefs` に保存）。

## 動かし方

**このリポジトリをそのまま開く場合**：Unity 6000.5 で開くと URP と Cinemachine のパッケージが入り、セットアップするか聞かれます。「セットアップする」を選ぶと `Scenes/DeepSea.unity` が開くので、再生してください。

**フォルダだけを別のプロジェクトへ持っていく場合**：

1. Unity Hub で新しいプロジェクトを作る（Unity 2022.3 LTS か Unity 6、テンプレートは「2D」か「3D」のどちらでも可）
2. この `DeepSeaLantern` フォルダを、プロジェクトの `Assets` フォルダの中へコピーする
3. どのシーンでもよいので開いて、再生ボタンを押す

シーンに何も置く必要はありません。再生すると画面・カメラ・EventSystem・音がすべてコードで作られます。

## 必要なもの

- Unity 2022.3 LTS 以降（2021.2 以降なら動くはず）
- パッケージ：URP（`com.unity.render-pipelines.universal`）・Cinemachine 3（`com.unity.cinemachine`）・Timeline・uGUI（TextMeshPro は使っていません）。このリポジトリの `Packages/manifest.json` に入っています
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
- `Scripts/Core/Rogue.cs` … コンボ・会心・大発光・レア個体・遺物ドラフト・臨時イベントの計算
- `Scripts/Unity/GameController.cs` … 起動・画面・ゲームの流れ（`GameController.Dopa.cs` にドパ要素の画面）
- `Scripts/Unity/SeaScene.cs` … 海の場面（生き物・ランタン・光魚・粒。`SeaScene.Rare.cs` にレア個体）
- `Scripts/Unity/SceneRig.cs` … シーンの仕掛け（Volume・Cinemachine のカメラと Impulse・Timeline をまとめて GameController に渡す）
- `Scripts/Unity/WorldCanvasFit.cs` … 場面の Canvas を世界に置いてカメラに合わせる
- `Scripts/Unity/DslFxTrack.cs` / `DslFxClip.cs` … Timeline の自作トラック「深海の演出」
- `Scripts/Unity/RelicCardView.cs` / `HoverPop.cs` … 遺物カードのプレハブの部品
- `Scripts/Unity/PostFx.cs` / `FxParticles.cs` … Built-in 用のポストプロセスと ParticleSystem の演出
- `Editor/DeepSeaLanternSetup.cs` … URP・Volume・Animator・プレハブ・Timeline・シーンを作るメニュー
- `Scripts/Unity/ProcArt.cs` … 絵をコードで描く
- `Scripts/Unity/Sfx.cs` … 効果音と環境音をコードで作る（`Sfx.Dopa.cs` に大発光の曲など）
- `Scripts/Unity/UIKit.cs` … UI 部品
- `Resources/DeepSeaLanternUIAdditive.shader` … 光を足し算で重ねる UI シェーダー
- `Resources/DeepSeaLanternPostFx.shader` / `DeepSeaLanternParticleAdd.shader` … ポストプロセスとパーティクル用
- `Tests/Editor/` … 計算部分のテスト（Window > General > Test Runner の EditMode で実行）
- セットアップで作られるもの：`Settings/`（URP・Volume）、`Animation/`（カードとカメラの動き）、`Timeline/`、`Scenes/DeepSea.unity`、`Resources/DeepSeaLanternRelicCard.prefab`

## 確かめたこと・まだのこと

- 計算部分は .NET で動かし、ブラウザ版と同じ数（強化141・実績105・記憶22）、セーブの往復、数の表記を確認済み
- Unity 6000.5.5f1 でコンパイル（警告なし）、EditMode テスト 14 件、再生しての動作確認（クリック・購入・全タブ・潜航・光魚・保存）まで確認済み
- 光の重ね合わせ（加算合成）は `Resources` のシェーダーで行う。使えない環境では自動でふつうの半透明に戻ります
- ドパ要素・URP・Cinemachine・Timeline・Animator の追加分は、計算部分のテスト（26件）と、Unity の型を真似たスタブに対するコンパイルまで確認。Unity エディタでのコンパイル・セットアップの実行・見た目はまだ確かめていません
