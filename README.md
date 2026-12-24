# Kaboo8-bitMusicMaker for AI

本ソフトは、AIに「少し不安なフィールド探索曲」のようなふわふわした指示から8-bit風の曲を作らせ、人が聴いてフィードバックしながら仕上げるための作曲ツールです。
AIは付属ガイドを読み、作曲データを作成・編集して本ソフトで再生・書き出しします。
人はMP3やWAVを聴き、時間や小節を指定して修正を頼めます。完成データとして音声と再編集用プロジェクトを扱います。

Windows x64向けのローカルCLIで、2A03＋VRC6とYM2608を使った音楽を作成できます。各音源方式は最大4セットまで使用できます。AIモデルとの接続機能は含まず、AIがCLIを操作する形です。実機ROMは不要です。

** Codexはモデル側の制約で非対応です。(Geminiのみ確認済み) **

## ライセンスと制作した楽曲の利用

本プロジェクトの自作部分には、音源ブリッジを除き[MITライセンス](LICENSE.md)を適用します。改変、再配布、有料販売が可能です。MIT対象部分の変更内容やソースコードを公開する義務はありません。ソフトウェアのコピーまたはその重要な部分を配布するときは、著作権表示と許諾文を残してください。音源ブリッジや外部ライブラリ、素材には[個別の条件](license/README.md)が適用されます。

本ツールの開発者は、ツールを使用したことを理由に、制作した楽曲や出力データの権利を主張しません。商用・非商用を問わず、楽曲の利用時にツール名や開発者のクレジットを記載する必要はありません。利用したAIサービスの規約や、既存楽曲・外部素材の権利と利用条件は別途ご確認ください。

## AIに操作を依頼する

> AI_GUIDE.mdを読んで、Kaboo8-bitMusicMaker for AI を使ってください。

この後に対象の曲と依頼内容を続ける。例として「前回の曲の1:20～1:25を2 dB上げて、変更前後の比較と全曲のMP3を出して」のように指定できる。

- [AI共通の操作ガイド](AI_GUIDE.md)
- [受け入れ試験と実用性評価](specification/acceptance_test.md)

新しい曲のプロジェクトを初期化するときは、例えば `KabooMusic.exe init .\output\music\MySong\project.json --bpm 136 --bars 32` と実行する。出力先とassetsフォルダが自動作成される。既存ファイルは上書きしない。

## 編集と入力

通常の楽曲は `output/music/<曲名>/`、テストと評価結果は `output/tests/<試験名>/` にまとめる。CLIは指定したproject.jsonの隣にexports、previews、historyを作成する。output全体はGit管理対象外のため、大切な曲は素材と一緒に別途バックアップする。

- [CLIリファレンス](specification/cli_spec.md) ／ [入力仕様](specification/project_format.md) ／ [JSON Schema](specification/schemas/project.schema.json)
- [楽器と素材](specification/instrument_spec.md) ／ [時間の扱い](specification/timeline_spec.md) ／ [編集の境界](specification/editing_spec.md)
- [機能一覧](specification/requirements.md) ／ [第三者ライセンス](license/README.md) ／ [Geminiでの確認](GEMINI.md)

MP3のみから楽器別に修正する機能はない。YM2608リズムは内蔵ROMを使わず6音の代替キットで演奏する。機種固有の範囲外の音程、同一枠の重複、クリッピングは修正してから再実行する。長い曲は出力用の空き容量に注意。WAVは通常のRIFF上限まで。

## 開発環境での再ビルド

### 必須のインストール

|必要なもの|インストール内容|使う場面|
|---|---|---|
|Windows x64|Windows 10以降を推奨|ビルドと実行環境|
|[.NET 10 SDK x64](https://dotnet.microsoft.com/download/dotnet/10.0)|SDK 10系。Runtimeだけではビルドできない|C# CLIとテストプロジェクトの復元・ビルド|
|[Visual Studio 2026 Community](https://visualstudio.microsoft.com/vs/community/)|インストーラーで「C++によるデスクトップ開発」を選び、MSVC x64/x86ビルドツールとWindows SDKを含める|src/native/build.cmdでC++音源DLLを作る|

build.cmdはVisual Studio 2026 Communityのvcvars64.batを直接呼び出し、cl.exeでx64 DLLを生成する。Visual Studio CodeだけではC++コンパイラーは入りません。Visual Studioを別エディションまたは別の場所に入れた場合は、このスクリプトの検出先も合わせて変更する必要があります。

### 結合試験で使うもの

|必要なもの|条件|使う場面|
|---|---|---|
|Python|3.10以上。pythonコマンドが使えること|tests/integration.py|
|FFmpeg|ffmpegコマンドがPATH上で使えること|結合試験で書き出し音声を確認する処理|

CLI本体のビルドだけならPythonとFFmpegは不要です。Pythonの標準ライブラリ以外に、pipで追加するPythonパッケージはありません。CMakeも現在のbuild.cmdでは使いません。NuGetパッケージはdotnet restoreが取得します。復元時にはNuGetへのネットワーク接続が必要です。実行時に別途.NET Runtimeを入れる必要はありません。CLIはSelfContainedで発行されます。

### ソースの準備

音源ブリッジのソースはsrc/native/nesとsrc/native/ymfmに必要です。リポジトリに含まれている配置を使い、DLLを作り直す場合はlicense/README.mdにある各ライセンスとソースの由来を確認します。ディレクトリや対象ソースが欠けている場合は、同ファイルの取得元から用意してください。実機ROMは不要です。

### インストール確認

PowerShellで次のコマンドを実行します。

```powershell
dotnet --list-sdks
where.exe cl
where.exe python
where.exe ffmpeg
```

一覧に10.xの.NET SDKと、Visual Studio 2026のx64開発環境から呼び出したcl.exeがあることを確認します。where.exe clに出ない場合は、Visual Studio Installerで「C++によるデスクトップ開発」を追加するか、Visual Studioのx64 Native Tools Command PromptからPowerShellを起動します。PythonとFFmpegは結合試験を行う場合に確認します。

### ビルドと確認

リポジトリのルートでPowerShellを開き、次を実行します。

```powershell
dotnet restore src/Kaboo.Cli
.\src\native\build.cmd
dotnet run --project tests
dotnet publish src/Kaboo.Cli --no-restore -o output/tests/build-check
python tests/integration.py output/tests/build-check/KabooMusic.exe
dotnet build src/Kaboo.Cli -c Release
```

build.cmdが失敗した場合はVisual StudioのC++ツールとsrc/native内のソースを確認します。dotnet restoreが失敗した場合はNuGetへの接続を確認します。結合試験だけが失敗した場合はPython、FFmpeg、出力先を確認します。

同じPCではRelease版を直接使う。現在、配布パッケージは用意していない。必要になった時点で、その時の構成と配布条件に合わせて作成する。
