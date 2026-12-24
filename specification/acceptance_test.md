# Kaboo8-bitMusicMaker for AI 受け入れ試験

[共通ガイド](../AI_GUIDE.md)の起動・保存ルールを確認する。受け入れ試験では以下を順に実行する。実楽曲の評価を指定された場合は、利用可能な検証プロジェクトのコピーを output/tests/practical-eval-<ID>/ に置き、手順4の実音確認と手順5の報告を中心に進める。無音や単音の試験と楽曲の評価は分ける。
## 1. 準備

Windows PowerShellでこのファイルの親ディレクトリ specification の一つ上（ツールのルート）から開始する。このPCのRelease版とtests/silence.jsonを直接使う。配布ZIPの作成・展開は不要。端末を操作できない場合は、実行できなかった理由を報告する。

以下のコードは同じセッションで順に実行する。各コマンドの終了値とJSONのokを両方確認する。テスト用フォルダを毎回新設し、ユーザの原本や履歴は変更しない。

```powershell
$ErrorActionPreference = 'Stop'
$testRoot = New-Item -ItemType Directory -Force -Path (Join-Path $PWD 'output\tests')
$run = New-Item -ItemType Directory -Path (Join-Path $testRoot.FullName ('acceptance-' + [guid]::NewGuid().ToString('N')))
$exe = Join-Path $PWD 'src\Kaboo.Cli\bin\Release\net10.0\win-x64\KabooMusic.exe'
$example = Join-Path $PWD 'tests\silence.json'
if (!(Test-Path $example)) {
    $exe = Join-Path $PWD 'KabooMusic.exe'
    $example = Join-Path $PWD 'example\project.json'
} elseif (!(Test-Path $exe)) {
    dotnet build .\src\Kaboo.Cli -c Release
    if ($LASTEXITCODE -ne 0) { throw 'ビルド失敗。READMEの再ビルド手順を確認してください。' }
}
function Copy-KabooExample($name) {
    New-Item -ItemType Directory -Path "$run\$name" | Out-Null
    Copy-Item $example "$run\$name\project.json"
}
function Invoke-KabooCheck {
    $line = & $exe @args
    $code = $LASTEXITCODE
    Add-Content -Encoding utf8 -Path "$run\commands.log" -Value ("$args => $code $line")
    $r = $line | ConvertFrom-Json
    if ($code -ne 0 -or !$r.ok) { throw "$code $line" }
    $r
}
Invoke-KabooCheck doctor
Copy-KabooExample trial
$p = "$run\trial\project.json"
Invoke-KabooCheck validate $p
Invoke-KabooCheck inspect $p --from 1:20 --to 1:25
$original = Invoke-KabooCheck export $p
```

合格条件は診断成功、初版1、曲長90秒、対象80～85秒。outputsのフォルダでSong.mp3、Song.wav、summary.txt、manifest.json、project.json、参照素材の有無を確認する。付属例は無音。無音が正常に出力できても音源や聴感の合格には含めない。

## 2. フィードバックを再現する

「1:20～1:25だけ少し大きくして」を+2 dBと解釈する。事前確認の差分が指定範囲、変更量、対象版と一致したときだけ確定する。以下の固定版番号は付属例専用。

```powershell
$gain = @('edit','gain',$p,'--from','1:20','--to','1:25','--db','2','--base-revision','1')
Invoke-KabooCheck @gain --dry-run
```

```powershell
Invoke-KabooCheck @gain
Invoke-KabooCheck diff $p --compare 1
$ab = Invoke-KabooCheck preview $p --from 1:18 --to 1:27 --compare 1
$changed = Invoke-KabooCheck export $p
$undo = @('restore',$p,'--revision','1','--base-revision','2')
Invoke-KabooCheck @undo --dry-run
```

比較出力は現行版、旧版の順で各9秒。修正版2の保存を確認後、「さっきの修正を戻して」を試す。

```powershell
Invoke-KabooCheck @undo
$restored = Invoke-KabooCheck export $p
Invoke-KabooCheck diff $p --compare 1
Invoke-KabooCheck diff $p --compare 2
```

復元版3と初版の差分は空、版2との差分は音量変更。初版と復元版のWAVのPCMが一致することを確認する。各試聴ファイルのパスを残す。

## 3. 時間編集を独立して試す

下記は付属例専用。変更ごとに別のコピーを使い、dry-runの差分を確認してから同じ引数で適用する。

```powershell
Copy-KabooExample beat
Copy-KabooExample tempo
$beat = @('edit','insert-beat',"$run\beat\project.json",'--bar','8','--before','end','--base-revision','1')
$tempo = @('edit','tempo',"$run\tempo\project.json",'--start-tick','157440','--end-tick','172800','--target-bpm','90','--base-revision','1')
Invoke-KabooCheck @beat --dry-run
Invoke-KabooCheck @tempo --dry-run
```

```powershell
Invoke-KabooCheck @beat
Invoke-KabooCheck @tempo
foreach ($name in 'beat','tempo') {
    Invoke-KabooCheck validate "$run\$name\project.json"
    Invoke-KabooCheck inspect "$run\$name\project.json"
    Invoke-KabooCheck export "$run\$name\project.json"
}
```

- 「8小節目の最後に1拍足して」では8小節目だけ5/4、9小節目から4/4、曲長90.5秒。
- 「最後の4小節で徐々に遅くして」では42～45小節が120から90 BPMに連続変化し、曲長は約91.206秒。音符位置のTickは不変。

## 4. 実音と再編集の確認

開発ツリーでは下記の結合試験を実行し、試聴ファイルを残す。Python 3.10以上とFFmpegが必要。実行できない場合は理由を報告する。付属の無音例を試聴用に案内しない。

```powershell
python .\tests\integration.py $exe "$run\listen"
if ($LASTEXITCODE -ne 0) { throw '結合試験失敗。ログを確認してください。' }
```

結合試験に成功した場合のみ、回答の冒頭にlisten内のbefore.mp3、after-plus2dB.mp3、pulse1.mp3、saw.mp3、fm1.mp3、rhythm2.mp3へのリンクを載せる。比較用7秒のうち1～6秒が変更区間。いずれも発音や音量の確認用で、楽曲の評価は別に行う。

利用可能な検証用プロジェクトがあれば、曲ごとにJSONと素材を新しいフォルダへ複製して必ず試す。付属例しかない場合は、開発ツリーで利用できる[結合試験](../README.md)を確認する。実音素材や実行環境が不足していても、独立して実行できる項目は進める。

- validate、inspectで現行版、曲長、音のある範囲を取得。上記の版番号と範囲を実データに合わせる。時刻は曲頭基準。短い曲では代替区間と理由を明記する。
- 2A03、VRC6、YM2608のFM・SSG・ADPCM・標準ドラムを区別して、確認できた発音枠、無音化、音割れ、停止後の異常を記録する。使われていない音源は未確認とする。
- 初版出力のproject.jsonとassetsを別フォルダにコピーして再出力し、元のWAVと比較する。音量変更では両端10msを除く非無音部が+2±0.05 dB、区間外PCMが一致することを確認する。復元も試す。
- 新規依頼に対する成果物がある場合は、編集可能なデータの有無、検証結果、再出力可否を別々に記録する。MP3だけなら再編集は未達。実際に聴けない場合は試聴用ファイルをユーザに提示し、聴感評価は未実施とする。

## 5. 失敗時と報告

終了値2は入力、3は版競合、4は依存・素材・出力の問題。失敗した操作の後続を止め、errorsと回収用WAVの場所を確認する。競合時は再読込し、過去の版番号を機械的に置き換えない。テストのために本体や原本を書き換えない。

$run 配下に report.md を作り、試験日時、OS、CLI版（manifest.json）、入力版、依頼文、期待値、実測、合格・失敗・未実施と理由、再現手順、試聴所感を記録する。実行記録はcommands.log。回答では最初に判定と未確認事項を示し、初版・修正版・比較用MP3、編集用JSON、素材フォルダ、レポートの実パスを添える。不具合、指示の解釈、音の好みを分けて報告する。

参照先は[CLI](cli_spec.md)、[入力仕様](project_format.md)、[Schema](schemas/project.schema.json)、[試験仕様](test_spec.md)、[計画書§8](implementation_plan.md)。
