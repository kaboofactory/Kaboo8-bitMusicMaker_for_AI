# Kaboo8-bitMusicMaker for AI CLI v1.2

実行形式は KabooMusic.exe コマンド [project.json] [オプション]。doctorとpresets以外はプロジェクト必須。全コマンドで --json を受理し、指定なしでも標準出力はUTF-8 JSON一件。進捗は標準エラー。未知の引数、同一引数の重複は禁止。

| コマンド | 引数と結果 |
|---|---|
| doctor | DLL版、MP3利用可否、OS、必要な依存を報告 |
| init | project.jsonの出力先を指定。親フォルダとassetsを作成して空の編集可能プロジェクトを初期化。任意で --bpm（既定120）、--bars（既定32）、--engines fc / opna / fc,opna（既定両方）を指定。既存project.jsonは上書きしない |
| validate | 構造・意味・素材の検証結果 |
| inspect | 任意の --from と --to の組。曲長、該当区間、トラック、マーカー、版を返す |
| edit gain | --from 時刻 --to 時刻 --db 相対値。秒固定。代わりに --from-pos 8:1 --to-pos 9:1 で位置固定（小節:拍 または 小節:拍:拍内Tick） |
| edit insert-beat | --bar 小節番号 --before 拍番号またはend。--silence で挿入区間を無音化 |
| edit tempo | --start-tick 整数 --end-tick 整数 --target-bpm 実数。既定は直線補間。--step で開始時に即時変更 |
| diff | --compare 旧版番号。ID単位の追加・削除・変更を返す |
| restore | --revision 復元元の版番号 |
| preview | --from 時刻 --to 時刻、任意の --compare 旧版番号。両版の同じ絶対範囲を出力 |
| export | --formats wav,mp3,summary の部分集合。省略時は全部。MP3設定は --mp3-bitrate でCBR、または --mp3-vbr でVBR品質を指定 |
| loop / preview | --mp3-bitrate または --mp3-vbr を指定するとMP3設定を適用 |

時刻は分:秒または分:秒.ミリ秒、分は上限なし、秒は00～59、小数は1～3桁。数値の小数点はピリオド。editとrestoreには --base-revision 現行版番号が必須。--dry-run はこの2系統で使用できる。

応答はok（真偽値）、revision（整数またはnull）、data（コマンド別の結果）、warnings、errors、outputs（各配列）。問題ごとにcode、message、任意のpath、trackId、tickを含める。終了値0は成功、2は入力不正、3は版競合、4は依存・素材・出力エラー。例として版競合時は現在版を返し、変更を適用しない。

## MP3ビットレート

export、preview、loopに共通。何も指定しない場合はproject.jsonのexportSettings.mp3Kbps（既定192）をCBRで使用する。出力時の指定はその回だけ適用する。

| 方式 | 例 | 説明 |
|---|---|---|
| CBR | `export file --mp3-bitrate 128` | 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320 kbps |
| VBR | `export file --mp3-vbr 2` | LAME V0～V9の品質指定。0が高音質・大容量、9が低音質・小容量 |

CBR指定とVBR指定は同時に使えない。manifest.jsonに方式・指定値を記録する。短い音源や無音では実際の平均レートが指定値と一致しない場合がある。

## 表現とループ

edit系はプロジェクトパスと --base-revision が必要。変更前に --dry-run で確認する。IDはinspectで確認する。

| コマンド | 引数 |
|---|---|
| presets | プロジェクト不要。28種類の音色ID、kindと設定を返す |
| edit track | --track ID と変更する項目。--db 固定ゲイン、--pan 定位、--preset プリセットIDまたは --instrument 既存音色ID。音色は同じ種類に限る |
| edit note | --track ID --id イベントID。--action set（既定）、add、delete。設定項目は --pitch、--start-tick、--duration-ticks、--velocity、--bend-cents、--vibrato-cents、--vibrato-hz。addは新規IDと必須項目、deleteはIDのみ |
| edit fade | --direction in または out、範囲はedit gainと同じ。両コマンドとも --track ID で対象を限定できる |
| loop | --from 時刻 --to 時刻 --repeat 総再生回数（1～100）。版は変化しない |

音色を適用すると設定をプロジェクトに複製する。DPCMとADPCMは素材依存のため既存音色IDで切り替える。ループの出力内容は[出力仕様](export_spec.md)参照。
