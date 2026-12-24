# project.json v1

UTF-8。下記の項目は任意と記したもの以外必須。未知の項目、重複キー、非有限数は禁止。IDは英数字、ハイフン、アンダースコアの1～64文字。大文字小文字を区別し、同一種類内で一意。イベントIDはトラックをまたいで一意。[機械検証用Schema](schemas/project.schema.json)をCoreに埋め込む。

| キー | 型と制約 |
|---|---|
| schemaVersion / projectId / revision | 整数1、ID、1以上の整数 |
| lengthTicks | 正の整数。曲末の無音も含む |
| chips | 1個以上の配列。各要素はid、type（fcまたはopna）、任意のrhythmAssetId。種類ごと最大4 |
| tempoMap | startTick、endTick、startBpm、endBpmの配列。BPMは1～999の実数、全曲を隙間なく昇順に分割 |
| meterMap | tick、numerator（1～64）、denominator（1,2,4,8,16,32）の配列。先頭0、以降は小節頭で単調増加 |
| tracks | id、chipId、channel、instrumentId、eventsを持つ配列 |
| events | id、startTick、durationTicks（正整数）。pulse、triangle、vrcPulse、saw、fm、ssgはpitch（整数0～127、69を440Hzとする平均律）も必須。他はpitch禁止 |
| instruments / assets | [音色仕様](instrument_spec.md)の配列 |
| markers / sections | id、nameと、目印はtick、区間はstartTickとendTickを持つ配列 |
| automation | id、unit（secondsまたはticks）、start、end、dbの配列。任意のmuteがtrueの場合は区間全体を消音する。秒は実数、Tickは整数 |
| exportSettings | sampleRateは48000、mp3Kbpsは対応するCBRレート（既定192）、tailMsは0～30000の整数 |

時刻とTickは非負、全区間は正の長さで曲内に収める。配列はchipsと両マップ以外は空でもよい。参照先の存在、素材、区間の重複、音源制約はSchema通過後にCoreで検証する。未来の版は読み替えず拒否する。

## CLI 1.1の任意項目

schemaVersionは1のまま。旧版のCLIは以下の拡張項目を読み込めない。

- tracksのgainDbは−60～12（既定0）、panは−1（左）～0（中央、既定）～1（右）。
- eventsのvelocityは整数0～127（既定127）。bendCentsは−2400～2400、vibratoCentsは0～200、vibratoHzは0.1～20（既定5）。変調量の既定値は0。pitchのない音源には変調指定不可。変調範囲を含めて音域を検証する。
- automationのtrackId省略時は全体。fadeはinまたはout。この場合dbは0、muteは指定不可。
