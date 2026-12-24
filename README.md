# Kaboo8-bitMusicMaker for AI

Windows x64向けのローカルCLI。2A03＋VRC6とYM2608をそれぞれ最大4セット使用できる。入力は編集用のJSONと素材。出力はMP3、WAV、区間一覧、再編集用データ。モデル接続、実機ROM、追加ランタイムは不要。

## ライセンスと制作した楽曲の利用

本プロジェクトの自作部分には、音源ブリッジを除き[MITライセンス](LICENSE.md)を適用します。改変、再配布、有料販売が可能です。MIT対象部分の変更内容やソースコードを公開する義務はありません。ソフトウェアのコピーまたはその重要な部分を配布するときは、著作権表示と許諾文を残してください。音源ブリッジや外部ライブラリ、素材には[個別の条件](license/README.md)が適用されます。

本ツールの開発者は、ツールを使用したことを理由に、制作した楽曲や出力データの権利を主張しません。商用・非商用を問わず、楽曲の利用時にツール名や開発者のクレジットを記載する必要はありません。利用したAIサービスの規約や、既存楽曲・外部素材の権利と利用条件は別途ご確認ください。

## AIに操作を依頼する

> AI_GUIDE.mdを読んで、Kaboo8-bitMusicMaker for AI を使ってください。

この後に対象の曲と依頼内容を続ける。例として「前回の曲の1:20～1:25を2 dB上げて、変更前後の比較と全曲のMP3を出して」のように指定できる。

- [AI共通の操作ガイド](AI_GUIDE.md)
- [受け入れ試験と実用性評価](specification/acceptance_test.md)

新しい曲のプロジェクトを初期化するときは、例えば `KabooMusic.exe init .\output\music\MySong\project.json --bpm 136 --bars 32` と実行する。出力先とassetsフォルダが自動作成される。既存ファイルは上書きしない。

## ローカルで動作確認

ZIPを丸ごと書き込めるフォルダに展開し、展開先でPowerShellを開く。exeを単独で移動しない。付属のexampleは操作確認用の90秒の無音データ。曲ごとに別フォルダへコピーして使う。

```powershell
.\KabooMusic.exe doctor
$trial = New-Item -ItemType Directory -Force -Path ".\output\tests\trial-$([guid]::NewGuid().ToString('N'))"
$p = Join-Path $trial.FullName 'project.json'
Copy-Item .\example\project.json $p
.\KabooMusic.exe validate $p
.\KabooMusic.exe inspect $p --from 1:20 --to 1:25
.\KabooMusic.exe export $p
.\KabooMusic.exe export $p --mp3-bitrate 128
.\KabooMusic.exe export $p --mp3-vbr 2
.\KabooMusic.exe edit gain $p --from 1:20 --to 1:25 --db 2 --base-revision 1 --dry-run
.\KabooMusic.exe edit gain $p --from 1:20 --to 1:25 --db 2 --base-revision 1
.\KabooMusic.exe preview $p --from 1:18 --to 1:27 --compare 1
.\KabooMusic.exe export $p
.\KabooMusic.exe restore $p --revision 1 --base-revision 2 --dry-run
.\KabooMusic.exe restore $p --revision 1 --base-revision 2
```

出力JSONのoutputsに保存先が入る。試聴はexports/v002/Song.mp3、正確な時間比較はSong.wavを使用する。共有時はproject.jsonとassetsを同じ配置で渡す。履歴は元の作業フォルダのhistoryに残る。比較用の出力はpreviewsに現行、旧版の順で保存する。復元は新しい版になる。

## 編集と入力

通常の楽曲は `output/music/<曲名>/`、テストと評価結果は `output/tests/<試験名>/` にまとめる。CLIは指定したproject.jsonの隣にexports、previews、historyを作成する。output全体はGit管理対象外のため、大切な曲は素材と一緒に別途バックアップする。

- [CLIリファレンス](specification/cli_spec.md) ／ [入力仕様](specification/project_format.md) ／ [JSON Schema](specification/schemas/project.schema.json)
- [楽器と素材](specification/instrument_spec.md) ／ [時間の扱い](specification/timeline_spec.md) ／ [編集の境界](specification/editing_spec.md)
- [機能一覧](specification/requirements.md) ／ [第三者ライセンス](license/README.md) ／ [Geminiでの確認](GEMINI.md)

MP3のみから楽器別に修正する機能はない。YM2608リズムは内蔵ROMを使わず6音の代替キットで演奏する。機種固有の範囲外の音程、同一枠の重複、クリッピングは修正してから再実行する。長い曲は出力用の空き容量に注意。WAVは通常のRIFF上限まで。

## 開発環境での再ビルド

リポジトリ側で.NET 10を対象にできるSDKとVisual Studio 2026 CommunityのC++ x64ツールを使用。src/native/nesとsrc/native/ymfmにはlicense/README.md記載のソースを配置する。開発用のPython 3.10以上とffmpegは結合試験で使用する。

```powershell
dotnet restore src/Kaboo.Cli
.\src\native\build.cmd
dotnet run --project tests
dotnet publish src/Kaboo.Cli --no-restore -o output/tests/build-check
python tests/integration.py output/tests/build-check/KabooMusic.exe
dotnet build src/Kaboo.Cli -c Release
```

同じPCではRelease版を直接使う。現在、配布パッケージは用意していない。必要になった時点で、その時の構成と配布条件に合わせて作成する。
