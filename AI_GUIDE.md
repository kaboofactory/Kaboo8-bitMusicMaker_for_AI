# Kaboo8-bitMusicMaker for AI 共通操作ガイド

Kaboo8-bitMusicMaker for AI は編集可能なプロジェクトを再生・編集・出力するWindows用CLI。ユーザの依頼を読み、必要な操作だけを行う。「このツールを使って」は通常利用として扱う。受け入れ試験や実用性評価を明示された場合は[試験手順](specification/acceptance_test.md)を使う。

## 作業場所
通常の楽曲は `output/music/<曲名>/`、受け入れ試験は `output/tests/acceptance-<ID>/`、実用性評価は `output/tests/practical-eval-<ID>/` に保存する。各曲の project.json と assets を同じ作業フォルダに置き、試験のログとレポートは各試験フォルダにまとめる。output 全体はGit管理対象外。
CLIは指定したproject.jsonと同じ階層にexports、previews、historyを作成する。新しい作業用に受け取ったプロジェクトは参照素材ごと複製する。継続編集では履歴のある正本を使う。MP3だけでは楽器別の編集ができないため、必要なJSONや素材が不足している場合は具体的に伝える。無音例やテスト信号を依頼された曲として渡さない。

## 起動

このファイルのあるフォルダをPowerShellで開く。同じPCの開発環境ではRelease版を直接使い、配布ZIPは作成しない。

```powershell
$exe = Join-Path $PWD 'src\Kaboo.Cli\bin\Release\net10.0\win-x64\KabooMusic.exe'
if (!(Test-Path -LiteralPath $exe)) { $exe = Join-Path $PWD 'KabooMusic.exe' }
if (!(Test-Path -LiteralPath $exe)) { throw 'READMEの再ビルド手順を確認してください。' }
function Invoke-Kaboo {
    $line = & $exe @args
    $code = $LASTEXITCODE
    $result = $line | ConvertFrom-Json
    if ($code -ne 0 -or !$result.ok) { throw "$code $line" }
    $result
}
Invoke-Kaboo doctor
```

実行できない場合は[README](README.md)とエラーを確認する。成功判定には終了値0とJSONのok=trueの両方が必要。実行できていない操作を成功と報告しない。

## 依頼に応じた操作

新しい曲では `output/music/<曲名>/project.json` を指定して `init` を実行する。親フォルダとassetsはツールが作成する。initは空プロジェクトを用意するので、依頼に沿う音符、トラック、音色は作曲データに追加する。既存プロジェクトではinitせず正本を使う。

1. 対象のproject.jsonのパスを $p に設定する。Invoke-Kaboo validate $p と Invoke-Kaboo inspect $p で現行版、曲長、区間、トラックID、イベントIDを確認する。曲の候補が複数あり対象を特定できない場合だけ確認する。
2. 試聴や全体の書き出しだけなら Invoke-Kaboo export $p を実行する。既存データの変更には下記の操作を使う。時間は曲頭基準で開始を含み終了を含まない。1:20～1:25は80秒から85秒の直前まで。小節・拍は1始まり。
3. editとrestoreは毎回、現在の版を --base-revision に指定し、--dry-run で差分を確認してから同じ引数で確定する。曖昧な強弱を数値化した場合は採用値を報告する。競合時は再読込し、意図を再確認する。履歴と素材を消さない。
## v1.1の編集操作

inspectで対象トラックとイベントのIDを取得する。音符の追加・変更・削除、ベロシティ、ベンド、ビブラートはedit note、音量・パン・音色はedit trackを使う。presetsで音色候補を確認する。区間ゲインとフェードはedit gain、edit fade。個別指定には --track を付ける。各編集は版を指定してdry-runで確認後に確定する。詳細は[CLIリファレンス](specification/cli_spec.md)を参照。

繰り返しの確認には loop project.json --from 0:02 --to 0:06 --repeat 3 のように指定する。出力先のplay.htmlで反復試聴できる。ゲーム向けにはLoop.wavとloop.jsonを渡す。
## 変更後の確認と報告

- validateとinspectを再実行し、diff --compare 旧版番号で差分を確認する。preview --from 開始 --to 終了 --compare 旧版番号には両版の曲長に収まる範囲を指定する。比較結果は現行版、旧版の順。最後にexportで全曲を保存する。
- 保存先は実行結果のoutputsで確認する。MP3、WAV、編集用project.json、参照するassets、比較用クリップへの実在するリンクを提示する。版番号、曲長、変更箇所と変更量をユーザの言語で簡潔に伝える。聴感と数値検査を区別する。
- エラー時は入力不正（2）、版競合（3）、素材・依存・出力エラー（4）を区別し、原因、未完の処理、回収可能なWAVの場所を伝える。

[プロジェクト形式](specification/project_format.md) ／ [JSON Schema](specification/schemas/project.schema.json) ／ [出力仕様](specification/export_spec.md)

## 作曲の品質

作曲や音楽的な修正では[AI作曲ガイド](specification/composition_guide.md)から該当分野と[品質評価](specification/composition/quality_check.md)を参照する。試聴できない場合はデータで確認した内容と未試聴の項目を区別する。
